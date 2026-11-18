import json
import os
from contextlib import contextmanager
from pathlib import Path
import shutil
import stat
import subprocess
import sys
import tempfile
import time
import unittest
import uuid
from unittest import mock

from held_process_candidate import HeldProcess, Registration, matches_registration
import lease_laboratory


LAB = Path(__file__).with_name('lease_laboratory.py')
LAB_BASE = LAB.resolve().parent / 'lab-runs'
FLAGS = getattr(subprocess, 'CREATE_NO_WINDOW', 0)
CREATED_ROOTS = {}
PRESERVE_ROOTS = set()


def wait_for(path, seconds=8):
    deadline = time.monotonic() + seconds
    while time.monotonic() < deadline:
        if path.exists():
            return json.loads(path.read_text(encoding='utf-8'))
        time.sleep(0.04)
    raise TimeoutError('laboratory marker not produced')


def launch_owner(root, bad=False, fault=''):
    if root not in CREATED_ROOTS or root in PRESERVE_ROOTS:
        raise ValueError('root was not created by this test process')
    for path in (root, LAB_BASE, *LAB_BASE.parents):
        info = path.lstat()
        if stat.S_ISLNK(info.st_mode) or getattr(info, 'st_file_attributes', 0) & 0x400:
            raise ValueError('reparse point in laboratory path')
    info = root.lstat()
    if root.parent != LAB_BASE or (info.st_dev, info.st_ino) != CREATED_ROOTS[root]:
        raise ValueError('laboratory root changed after creation')
    # This pre-write check prevents accidental reuse, not a concurrent attacker.
    nonce = uuid.uuid4().hex
    with (root / '.fake-lease-lab').open('x', encoding='ascii') as marker:
        marker.write(nonce)
    args = [sys.executable, '-B', str(LAB), 'owner', str(root)]
    if bad or fault:
        args.append('bad' if bad else fault)
    return subprocess.Popen(args, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL,
                            stderr=subprocess.DEVNULL, creationflags=FLAGS, close_fds=True,
                            env={**os.environ, 'QA_LEASE_LAB_NONCE': nonce})


@contextmanager
def fake_temp_directory():
    # Only newly-created children of this research directory are used by tests.
    for path in (LAB_BASE.parent, *LAB_BASE.parent.parents):
        info = path.lstat()
        if stat.S_ISLNK(info.st_mode) or getattr(info, 'st_file_attributes', 0) & 0x400:
            raise RuntimeError('reparse point in laboratory parent')
    LAB_BASE.mkdir(exist_ok=True)
    info = LAB_BASE.lstat()
    if not stat.S_ISDIR(info.st_mode) or getattr(info, 'st_file_attributes', 0) & 0x400:
        raise RuntimeError('invalid laboratory base')
    root = Path(tempfile.mkdtemp(prefix='qa-lease-lab-', dir=LAB_BASE))
    identity = root.lstat()
    CREATED_ROOTS[root] = (identity.st_dev, identity.st_ino)
    try:
        yield str(root)
    except BaseException:
        PRESERVE_ROOTS.add(root)
        raise
    finally:
        CREATED_ROOTS.pop(root, None)
        if root in PRESERVE_ROOTS:
            print('Preserved unconfirmed fake test directory:', root, file=sys.stderr)
        else:
            current = root.lstat()
            if (root.parent != LAB_BASE or (current.st_dev, current.st_ino) != (identity.st_dev, identity.st_ino)
                    or getattr(current, 'st_file_attributes', 0) & 0x400):
                raise RuntimeError('refusing to clean changed test directory')
            for current_dir, dirs, files in os.walk(root, followlinks=False):
                for name in dirs + files:
                    entry = (Path(current_dir) / name).lstat()
                    if stat.S_ISLNK(entry.st_mode) or getattr(entry, 'st_file_attributes', 0) & 0x400:
                        raise RuntimeError('refusing to clean reparse point in test directory')
            shutil.rmtree(root)


def wait_held_exit(process, timeout=12):
    deadline = time.monotonic() + timeout
    while process.is_running() and time.monotonic() < deadline:
        time.sleep(0.04)
    if process.is_running():
        raise TimeoutError('test-owned process did not finish')
    return process.exit_code()


def acquire_owned_handles(root, ready, observer=None):
    observer = observer if observer is not None else HeldProcess(ready['observerPid'])
    worker = None
    try:
        info = wait_for(root / 'worker-info.json')
        worker = HeldProcess(info['pid'])
        if not matches_registration(worker, Registration(**info)):
            raise RuntimeError('fake worker identity changed')
        return observer, worker
    except BaseException as original:
        for process in (worker, observer):
            if process is not None:
                try:
                    process.close()
                except BaseException as cleanup:
                    original.add_note('test handle cleanup also failed: ' + type(cleanup).__name__)
        raise


@contextmanager
def controlled_lab(root, fault='', before_worker=None):
    """Own and await fake processes before the temporary directory is removed."""
    owner = launch_owner(root, fault=fault)
    observer = worker = None
    try:
        ready = wait_for(root / 'ready.json')
        if before_worker is not None:
            observer = before_worker(root, ready)
        observer, worker = acquire_owned_handles(root, ready, observer)
        yield owner, observer, worker
    finally:
        original = sys.exc_info()[1]
        failures = []
        for marker in ('allow-bind', 'allow-trigger', 'allow-publish', 'allow-worker', 'fake-natural', 'observer-ack'):
            try:
                (root / marker).touch(exist_ok=True)
            except Exception as error:
                failures.append('marker ' + marker + ': ' + type(error).__name__)
        try:
            try:
                owner_running = owner.poll() is None
            except Exception as error:
                failures.append('fake owner poll: ' + type(error).__name__)
                owner_running = True
            if owner_running:
                owner.wait(timeout=18)
        except subprocess.TimeoutExpired:
            # Only the Popen-created fake owner, never a game or user process.
            failures.append('fake owner timed out')
            try:
                owner.terminate()
                owner.wait(timeout=5)
            except Exception as error:
                failures.append('fake owner termination: ' + type(error).__name__)
        except Exception as error:
            failures.append('fake owner wait: ' + type(error).__name__)
        for process in (worker, observer):
            if process is not None:
                try:
                    wait_held_exit(process, timeout=18)
                except Exception as error:
                    failures.append(type(error).__name__)
                finally:
                    try:
                        process.close()
                    except Exception as error:
                        failures.append('handle close: ' + type(error).__name__)
        if observer is None or worker is None:
            # Registration may have failed between fake-process creation and
            # publication; allow the lab-only bounded fallbacks before cleanup.
            time.sleep(16)
            failures.append('test could not hold every fake process')
        if failures:
            PRESERVE_ROOTS.add(root)
            message = 'laboratory cleanup not confirmed: ' + ', '.join(failures)
            if original is not None:
                original.add_note(message)
            else:
                raise RuntimeError(message)


def cleanup_unregistered(root, owner, observer, original=None):
    failures = []
    try:
        (root / 'observer-ack').touch(exist_ok=True)
    except Exception as error:
        failures.append('observer marker: ' + type(error).__name__)
    try:
        try:
            running = owner.poll() is None
        except Exception as error:
            failures.append('owner poll: ' + type(error).__name__)
            running = True
        if running:
            owner.wait(timeout=10)
    except Exception as error:
        failures.append('owner wait: ' + type(error).__name__)
    if observer is not None:
        try:
            wait_held_exit(observer, timeout=15)
        except Exception as error:
            failures.append('observer wait: ' + type(error).__name__)
        try:
            observer.close()
        except Exception as error:
            failures.append('observer close: ' + type(error).__name__)
    else:
        time.sleep(14)  # Bounded fake observer fallback; no identity confirmation.
        failures.append('observer identity unknown')
    if failures:
        PRESERVE_ROOTS.add(root)
        message = 'unregistered fake cleanup unconfirmed: ' + ', '.join(failures)
        if original is not None:
            original.add_note(message)
        else:
            raise RuntimeError(message)


class LeaseLaboratoryTests(unittest.TestCase):
    def test_unregistered_marker_failure_does_not_skip_waits(self):
        owner, observer = mock.Mock(), mock.Mock()
        owner.poll.return_value = None
        with fake_temp_directory() as directory:
            root = Path(directory)
            with mock.patch.object(Path, 'touch', side_effect=OSError('injected')), \
                 mock.patch('test_lease_laboratory.wait_held_exit') as wait_exit:
                with self.assertRaisesRegex(RuntimeError, 'observer marker: OSError'):
                    cleanup_unregistered(root, owner, observer)
            owner.wait.assert_called_once()
            wait_exit.assert_called_once()
            observer.close.assert_called_once()
        self.assertTrue(root.is_dir())

    def test_controlled_owner_poll_error_does_not_skip_wait(self):
        owner, observer, worker = mock.Mock(), mock.Mock(), mock.Mock()
        owner.poll.side_effect = OSError('injected')
        with fake_temp_directory() as directory:
            root = Path(directory)
            with mock.patch('test_lease_laboratory.launch_owner', return_value=owner), \
                 mock.patch('test_lease_laboratory.wait_for', return_value={}), \
                 mock.patch('test_lease_laboratory.acquire_owned_handles', return_value=(observer, worker)), \
                 mock.patch('test_lease_laboratory.wait_held_exit') as wait_exit:
                with self.assertRaisesRegex(RuntimeError, 'fake owner poll: OSError'):
                    with controlled_lab(root):
                        pass
            owner.wait.assert_called_once()
            self.assertEqual(wait_exit.call_count, 2)
            observer.close.assert_called_once()
            worker.close.assert_called_once()
        self.assertTrue(root.is_dir())

    def test_launch_helper_rejects_changed_directory_identity(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            original_identity = CREATED_ROOTS[root]
            try:
                CREATED_ROOTS[root] = (original_identity[0], original_identity[1] + 1)
                with self.assertRaisesRegex(ValueError, 'changed after creation'):
                    launch_owner(root)
                self.assertEqual(list(root.iterdir()), [])
            finally:
                CREATED_ROOTS[root] = original_identity

    def test_owner_poll_error_still_waits_for_fake_child(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            (root / 'ready.json').write_text('{}', encoding='utf-8')
            observer, child = mock.Mock(), mock.Mock()
            observer.poll.return_value = None
            child.poll.side_effect = OSError('injected poll failure')
            child.wait.return_value = 0
            with mock.patch.object(lease_laboratory, 'launch', side_effect=[observer, child]), \
                 mock.patch.object(lease_laboratory, 'capture_child', return_value={'pid': 123}):
                with self.assertRaisesRegex(RuntimeError, 'poll: OSError'):
                    lease_laboratory.owner(root, '')
            self.assertEqual(child.wait.call_count, 2)

    def test_launch_helper_rejects_unowned_root_before_writing(self):
        with tempfile.TemporaryDirectory(prefix='qa-lease-outside-') as directory:
            root = Path(directory)
            with self.assertRaisesRegex(ValueError, 'not created'):
                launch_owner(root)
            self.assertEqual(list(root.iterdir()), [])

    def test_owner_marker_error_still_waits_for_fake_child(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            (root / 'ready.json').write_text('{}', encoding='utf-8')
            observer, child = mock.Mock(), mock.Mock()
            observer.poll.return_value = None
            child.poll.return_value = None
            child.wait.return_value = 0
            real_touch = Path.touch
            def touch(path, *args, **kwargs):
                if path.name == 'fake-natural':
                    raise OSError('injected marker failure')
                return real_touch(path, *args, **kwargs)
            with mock.patch.object(lease_laboratory, 'launch', side_effect=[observer, child]), \
                 mock.patch.object(lease_laboratory, 'capture_child', return_value={'pid': 123}), \
                 mock.patch.object(Path, 'touch', touch):
                with self.assertRaisesRegex(RuntimeError, 'marker: OSError'):
                    lease_laboratory.owner(root, '')
            self.assertEqual(child.wait.call_count, 2)

    def test_bad_json_fault_does_not_overwrite_existing_registration(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            (root / 'ready.json').write_text('{}', encoding='utf-8')
            registration = root / 'registration.json'
            registration.write_text('original', encoding='utf-8')
            observer, child = mock.Mock(), mock.Mock()
            observer.poll.return_value = None
            child.poll.return_value = 0
            with mock.patch.object(lease_laboratory, 'launch', side_effect=[observer, child]), \
                 mock.patch.object(lease_laboratory, 'capture_child', return_value={'pid': 123}):
                with self.assertRaises(FileExistsError):
                    lease_laboratory.owner(root, 'bad-json')
            self.assertEqual(registration.read_text(encoding='utf-8'), 'original')

    def test_cli_rejects_directory_outside_lab_without_writing(self):
        with tempfile.TemporaryDirectory(prefix='qa-lease-outside-') as directory:
            root = Path(directory)
            sentinel = root / 'registration.json'
            sentinel.write_text('preserve me', encoding='utf-8')
            run = subprocess.run([sys.executable, '-B', str(LAB), 'owner', str(root), 'bad-json'],
                env={**os.environ, 'QA_LEASE_LAB_NONCE': uuid.uuid4().hex},
                stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                creationflags=FLAGS, timeout=5)
            self.assertEqual(run.returncode, 2)
            self.assertEqual(sentinel.read_text(encoding='utf-8'), 'preserve me')
            self.assertEqual(sorted(p.name for p in root.iterdir()), ['registration.json'])

    def test_failed_cleanup_marker_does_not_skip_process_waits_or_handle_closes(self):
        owner = mock.Mock()
        owner.poll.return_value = None
        observer, worker = mock.Mock(), mock.Mock()
        real_touch = Path.touch
        def touch(path, *args, **kwargs):
            if path.name == 'allow-bind':
                raise OSError('injected marker failure')
            return real_touch(path, *args, **kwargs)
        with fake_temp_directory() as directory:
            with mock.patch('test_lease_laboratory.launch_owner', return_value=owner), \
                 mock.patch('test_lease_laboratory.wait_for', return_value={}), \
                 mock.patch('test_lease_laboratory.acquire_owned_handles', return_value=(observer, worker)), \
                 mock.patch('test_lease_laboratory.wait_held_exit') as wait_exit, \
                 mock.patch.object(Path, 'touch', touch):
                with self.assertRaisesRegex(RuntimeError, 'marker allow-bind'):
                    with controlled_lab(Path(directory)):
                        pass
            owner.wait.assert_called_once()
            self.assertEqual(wait_exit.call_count, 2)
            observer.close.assert_called_once()
            worker.close.assert_called_once()
        self.assertTrue(Path(directory).is_dir())

    def test_cleanup_failure_preserves_original_test_error(self):
        owner, observer, worker = mock.Mock(), mock.Mock(), mock.Mock()
        owner.poll.return_value = None
        real_touch = Path.touch
        def touch(path, *args, **kwargs):
            if path.name == 'allow-bind':
                raise OSError('injected marker failure')
            return real_touch(path, *args, **kwargs)
        with fake_temp_directory() as directory:
            with mock.patch('test_lease_laboratory.launch_owner', return_value=owner), \
                 mock.patch('test_lease_laboratory.wait_for', return_value={}), \
                 mock.patch('test_lease_laboratory.acquire_owned_handles', return_value=(observer, worker)), \
                 mock.patch('test_lease_laboratory.wait_held_exit'), \
                 mock.patch.object(Path, 'touch', touch):
                with self.assertRaisesRegex(ValueError, 'original test failure') as raised:
                    with controlled_lab(Path(directory)):
                        raise ValueError('original test failure')
            self.assertTrue(any('marker allow-bind' in note for note in raised.exception.__notes__))
            observer.close.assert_called_once()
            worker.close.assert_called_once()

    def test_handle_acquisition_error_closes_both_owned_test_handles(self):
        with HeldProcess(os.getpid()) as current:
            info = {'pid': current.pid, 'creation_filetime': current.creation_filetime, 'image': current.image}
        opened = []
        real_held_process = HeldProcess
        def tracked(pid):
            process = real_held_process(pid)
            opened.append(process)
            return process
        try:
            with mock.patch('test_lease_laboratory.HeldProcess', side_effect=tracked), \
                 mock.patch('test_lease_laboratory.wait_for', return_value=info), \
                 mock.patch('test_lease_laboratory.matches_registration', side_effect=RuntimeError('fake mismatch')):
                with self.assertRaisesRegex(RuntimeError, 'fake mismatch'):
                    acquire_owned_handles(Path('unused'), {'observerPid': os.getpid()})
            self.assertEqual(len(opened), 2)
            self.assertTrue(all(process._close_state == 'closed' for process in opened))
        finally:
            for process in opened:
                if process._close_state == 'open':
                    process.close()

    def test_owner_interruption_requests_only_fake_worker_stop(self):
        spectator = subprocess.Popen([sys.executable, '-B', '-c', 'input()'], stdin=subprocess.PIPE,
                                     stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                                     text=True, creationflags=FLAGS)
        try:
            with fake_temp_directory() as directory:
                root = Path(directory)
                with controlled_lab(root) as (owner, observer, worker):
                    wait_for(root / 'bound.json')
                    owner.terminate()  # Only this test's deliberately created fake owner.
                    owner.wait(timeout=5)
                    result = wait_for(root / 'result.json')
                    self.assertEqual(result, {'result': 'fake-exit-observed', 'exitCode': 0, 'requestConsumed': True,
                        'sampledOwnerExitedBeforePublish': True, 'sampledLeaseExpiredBeforePublish': False})
                    self.assertTrue((root / 'fake-saved.json').exists())
                    self.assertIsNone(spectator.poll())
                    self.assertEqual(wait_held_exit(worker), 0)
                    (root / 'observer-ack').touch(exist_ok=False)
                    self.assertEqual(wait_held_exit(observer), 0)
        finally:
            if spectator.poll() is None:
                try:
                    spectator.communicate(input='\n', timeout=5)
                except subprocess.TimeoutExpired:
                    spectator.terminate()  # Only the test-owned fake spectator.
                    spectator.wait(timeout=5)
                    raise RuntimeError('fake spectator did not exit normally')
            self.assertEqual(spectator.returncode, 0)

    def test_bad_registration_is_refused_without_signaling(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            with controlled_lab(root, fault='bad') as (owner, observer, worker):
                result = wait_for(root / 'result.json')
                self.assertEqual(result, {'result': 'identity-refused'})
                self.assertFalse((root / 'fake-stop').exists())
                self.assertIsNone(owner.poll())
                self.assertTrue(worker.is_running())
                (root / 'observer-ack').touch(exist_ok=False)
                self.assertEqual(wait_held_exit(observer), 0)

    def test_malformed_or_unopenable_registration_is_unknown(self):
        for fault in ('bad-json', 'bad-pid'):
            with self.subTest(fault=fault), fake_temp_directory() as directory:
                root = Path(directory)
                with controlled_lab(root, fault=fault) as (owner, observer, worker):
                    self.assertEqual(wait_for(root / 'result.json'), {'result': 'unknown-observer-error'})
                    self.assertTrue(worker.is_running())
                    self.assertFalse((root / 'fake-stop').exists())
                    (root / 'observer-ack').touch(exist_ok=False)
                    self.assertEqual(wait_held_exit(observer), 0)

    def test_fake_stop_write_failure_reports_unknown(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            with controlled_lab(root) as (owner, observer, worker):
                wait_for(root / 'bound.json')
                (root / 'fake-stop').mkdir()
                owner.terminate()
                owner.wait(timeout=5)
                self.assertEqual(wait_for(root / 'result.json'), {'result': 'unknown-observer-error'})
                self.assertTrue(worker.is_running())
                (root / 'observer-ack').touch(exist_ok=False)
                self.assertEqual(wait_held_exit(observer), 0)

    def test_owner_exit_before_registration_is_reported_unknown(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            owner = launch_owner(root, fault='no-registration')
            observer = None
            try:
                ready = wait_for(root / 'ready.json')
                observer = HeldProcess(ready['observerPid'])
                owner.terminate()
                owner.wait(timeout=5)
                self.assertEqual(wait_for(root / 'result.json'), {'result': 'unknown-before-registration'})
                self.assertFalse((root / 'worker-info.json').exists())
                self.assertFalse((root / 'fake-stop').exists())
                (root / 'observer-ack').touch(exist_ok=False)
                self.assertEqual(wait_held_exit(observer), 0)
            finally:
                cleanup_unregistered(root, owner, observer, sys.exc_info()[1])

    def test_observer_known_dead_before_launch_refuses_fake_worker(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            owner = launch_owner(root, fault='observer-exit')
            try:
                self.assertEqual(owner.wait(timeout=8), 3)
                self.assertFalse((root / 'worker-info.json').exists())
                self.assertFalse((root / 'fake-stop').exists())
            finally:
                if owner.poll() is None:
                    owner.terminate()  # Only this test-owned fake owner.
                    owner.wait(timeout=5)

    def test_observer_can_die_after_last_check_before_fake_worker_launch(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            observer_probe = None
            def lose_observer_after_check(root, ready):
                nonlocal observer_probe
                observer_probe = HeldProcess(ready['observerPid'])
                wait_for(root / 'waiting-after-observer-check.json')
                (root / 'test-observer-exit-before-registration').touch(exist_ok=False)
                self.assertEqual(wait_held_exit(observer_probe, timeout=4), 17)
                self.assertFalse((root / 'worker-info.json').exists())
                (root / 'allow-worker').touch(exist_ok=False)
                return observer_probe
            try:
                with controlled_lab(root, fault='observer-loss-after-check',
                                    before_worker=lose_observer_after_check) as (owner, observer, worker):
                    self.assertEqual(wait_held_exit(observer), 17)
                    self.assertTrue(worker.is_running())
                    self.assertFalse((root / 'fake-stop').exists())
                    self.assertFalse((root / 'result.json').exists())
                    # No observer result exists: cleanup outcome is unknown until
                    # the test explicitly releases its own fake worker.
                    (root / 'fake-natural').touch(exist_ok=False)
                    self.assertEqual(wait_held_exit(worker), 0)
                    self.assertEqual(owner.wait(timeout=5), 0)
            finally:
                if observer_probe is not None:
                    observer_probe.close()

    def test_observer_loss_after_binding_leaves_cleanup_unconfirmed(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            with controlled_lab(root) as (owner, observer, worker):
                wait_for(root / 'bound.json')
                (root / 'test-observer-exit').touch(exist_ok=False)
                self.assertEqual(wait_held_exit(observer), 17)
                self.assertTrue(worker.is_running())
                self.assertIsNone(owner.poll())
                self.assertFalse((root / 'fake-stop').exists())
                self.assertFalse((root / 'result.json').exists())

    def test_unresponsive_fake_worker_is_reported_still_running(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            with controlled_lab(root, fault='ignore-stop') as (owner, observer, worker):
                wait_for(root / 'bound.json')
                owner.terminate()
                owner.wait(timeout=5)
                result = wait_for(root / 'result.json', seconds=8)
                self.assertEqual(result, {'result': 'unknown-still-running',
                    'sampledOwnerExitedBeforePublish': True, 'sampledLeaseExpiredBeforePublish': False})
                self.assertTrue(worker.is_running())
                self.assertFalse((root / 'fake-saved.json').exists())
                (root / 'observer-ack').touch(exist_ok=False)
                self.assertEqual(wait_held_exit(observer), 0)

    def test_natural_exit_before_request_is_not_credited_to_request(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            with controlled_lab(root, fault='trigger-barrier') as (owner, observer, worker):
                wait_for(root / 'bound.json')
                wait_for(root / 'waiting-to-trigger.json', seconds=12)
                (root / 'fake-natural').touch(exist_ok=False)
                self.assertEqual(wait_held_exit(worker), 0)
                (root / 'allow-trigger').touch(exist_ok=False)
                self.assertEqual(wait_for(root / 'result.json'), {'result': 'already-exited', 'exitCode': 0})
                self.assertFalse((root / 'fake-stop').exists())
                (root / 'observer-ack').touch(exist_ok=False)
                self.assertEqual(wait_held_exit(observer), 0)

    def test_exit_between_check_and_request_is_not_credited_to_request(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            with controlled_lab(root, fault='publish-barrier') as (owner, observer, worker):
                wait_for(root / 'bound.json')
                owner.terminate()
                owner.wait(timeout=5)
                wait_for(root / 'waiting-to-publish.json')
                (root / 'fake-natural').touch(exist_ok=False)
                self.assertEqual(wait_held_exit(worker), 0)
                (root / 'allow-publish').touch(exist_ok=False)
                result = wait_for(root / 'result.json')
                self.assertEqual(result, {'result': 'fake-exit-observed', 'exitCode': 0,
                    'requestConsumed': False, 'sampledOwnerExitedBeforePublish': True, 'sampledLeaseExpiredBeforePublish': False})
                self.assertEqual(json.loads((root / 'fake-saved.json').read_text(encoding='utf-8'))['cause'], 'natural')
                (root / 'observer-ack').touch(exist_ok=False)
                self.assertEqual(wait_held_exit(observer), 0)

    def test_owner_sample_is_not_relabelled_after_later_owner_exit(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            with controlled_lab(root, fault='publish-barrier') as (owner, observer, worker):
                wait_for(root / 'bound.json')
                wait_for(root / 'waiting-to-publish.json', seconds=12)
                owner.terminate()
                owner.wait(timeout=5)
                (root / 'allow-publish').touch(exist_ok=False)
                result = wait_for(root / 'result.json')
                self.assertEqual(result['result'], 'fake-exit-observed')
                self.assertFalse(result['sampledOwnerExitedBeforePublish'])
                self.assertTrue(result['sampledLeaseExpiredBeforePublish'])
                (root / 'observer-ack').touch(exist_ok=False)
                self.assertEqual(wait_held_exit(observer), 0)

    def test_worker_natural_exit_is_not_reported_as_forced(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            with controlled_lab(root) as (owner, observer, worker):
                wait_for(root / 'bound.json')
                (root / 'fake-natural').touch(exist_ok=False)
                result = wait_for(root / 'result.json')
                self.assertEqual(result, {'result': 'already-exited', 'exitCode': 0})
                self.assertFalse((root / 'fake-stop').exists())
                self.assertEqual(wait_held_exit(worker), 0)
                (root / 'observer-ack').touch(exist_ok=False)
                self.assertEqual(wait_held_exit(observer), 0)

    def test_deadline_stops_fake_worker_while_owner_alive(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            with controlled_lab(root) as (owner, observer, worker):
                wait_for(root / 'bound.json')
                result = wait_for(root / 'result.json', seconds=12)
                self.assertEqual(result, {'result': 'fake-exit-observed', 'exitCode': 0, 'requestConsumed': True,
                    'sampledOwnerExitedBeforePublish': False, 'sampledLeaseExpiredBeforePublish': True})
                self.assertTrue((root / 'fake-saved.json').exists())
                self.assertEqual(wait_held_exit(worker), 0)
                (root / 'observer-ack').touch(exist_ok=False)
                self.assertEqual(wait_held_exit(observer), 0)
                self.assertEqual(owner.wait(timeout=5), 0)

    def test_owner_exits_before_binding_does_not_claim_cleanup(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            with controlled_lab(root, fault='barrier') as (owner, observer, worker):
                wait_for(root / 'waiting-to-bind.json')
                owner.terminate()  # Deliberately created fake owner only.
                owner.wait(timeout=5)
                (root / 'allow-bind').touch(exist_ok=False)
                self.assertEqual(wait_for(root / 'result.json'), {'result': 'parent-exited-before-bind'})
                self.assertTrue(worker.is_running())
                self.assertFalse((root / 'fake-stop').exists())
                (root / 'fake-natural').touch(exist_ok=False)
                self.assertEqual(wait_held_exit(worker), 0)
                (root / 'observer-ack').touch(exist_ok=False)
                self.assertEqual(wait_held_exit(observer), 0)

    def test_owner_exit_and_deadline_can_both_be_observed(self):
        with fake_temp_directory() as directory:
            root = Path(directory)
            with controlled_lab(root, fault='trigger-barrier') as (owner, observer, worker):
                wait_for(root / 'bound.json')
                wait_for(root / 'waiting-to-trigger.json', seconds=12)
                owner.terminate()
                owner.wait(timeout=5)
                (root / 'allow-trigger').touch(exist_ok=False)
                result = wait_for(root / 'result.json')
                self.assertEqual(result, {'result': 'fake-exit-observed', 'exitCode': 0, 'requestConsumed': True,
                    'sampledOwnerExitedBeforePublish': True, 'sampledLeaseExpiredBeforePublish': True})
                self.assertEqual(wait_held_exit(worker), 0)
                (root / 'observer-ack').touch(exist_ok=False)
                self.assertEqual(wait_held_exit(observer), 0)


if __name__ == '__main__':
    unittest.main()
