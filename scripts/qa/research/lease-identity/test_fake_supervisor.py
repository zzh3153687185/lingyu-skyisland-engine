"""Tests only newly-created benign fake children; never operate a game."""
import json
import os
from pathlib import Path
import stat
import subprocess
import sys
import threading
import time
import unittest
import uuid

from fake_supervisor import FLAGS, RESEARCH, RUNS, publish
from held_process_candidate import HeldProcess, Registration, matches_registration

SCRIPT = RESEARCH / 'fake_supervisor.py'


def setup_root():
    for path in (RESEARCH, *RESEARCH.parents):
        item = path.lstat()
        if stat.S_ISLNK(item.st_mode) or getattr(item, 'st_file_attributes', 0) & 0x400:
            raise RuntimeError('unsafe experiment parent')
    RUNS.mkdir(exist_ok=True)
    item = RUNS.lstat()
    if not stat.S_ISDIR(item.st_mode) or getattr(item, 'st_file_attributes', 0) & 0x400:
        raise RuntimeError('unsafe runs directory')
    root = RUNS / ('fake-supervisor-' + uuid.uuid4().hex)
    root.mkdir()  # Exclusive directory creation; never reuse a prior run.
    nonce = uuid.uuid4().hex
    with (root / 'capability.txt').open('x', encoding='ascii') as out:
        out.write(nonce)
    return root, nonce


def wait_file(path, timeout=6):
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        if path.exists():
            return json.loads(path.read_text(encoding='utf-8'))
        time.sleep(0.04)
    raise TimeoutError('fake event not recorded')


def wait_exit(process, timeout=14):
    deadline = time.monotonic() + timeout
    while process.is_running() and time.monotonic() < deadline:
        time.sleep(0.04)
    if process.is_running():
        raise TimeoutError('fake worker still running')
    return process.exit_code()


class SupervisorResearchTests(unittest.TestCase):
    def test_partial_json_is_not_visible_as_final_before_publish(self):
        root, _ = setup_root()
        final = root / 'test-event.json'
        arrived, release = threading.Event(), threading.Event()
        errors = []
        def halfway():
            arrived.set()
            if not release.wait(4):
                raise TimeoutError('test barrier timed out')
        def writer():
            try:
                publish(final, {'fake': True, 'message': 'complete'}, _halfway=halfway)
            except Exception as error:
                errors.append(error)
        thread = threading.Thread(target=writer)
        thread.start()
        try:
            self.assertTrue(arrived.wait(3))
            self.assertTrue((root / 'test-event.json.partial').exists())
            self.assertFalse(final.exists())
            with self.assertRaises(TimeoutError):
                wait_file(final, timeout=0.12)
        finally:
            release.set()
            thread.join(timeout=5)
        self.assertFalse(thread.is_alive())
        self.assertEqual(errors, [])
        self.assertEqual(wait_file(final), {'fake': True, 'message': 'complete'})

    def test_publication_refuses_to_replace_existing_final(self):
        root, _ = setup_root()
        final = root / 'test-event.json'
        final.write_text('preserved', encoding='utf-8')
        with self.assertRaises(FileExistsError):
            publish(final, {'fake': True})
        self.assertEqual(final.read_text(encoding='utf-8'), 'preserved')
        self.assertTrue((root / 'test-event.json.partial').exists())

    def exercise(self, fault):
        root, nonce = setup_root()
        spectator = subprocess.Popen([sys.executable, '-B', '-c',
            'import sys,threading; t=threading.Thread(target=sys.stdin.readline,daemon=True); t.start(); t.join(15)'],
            stdin=subprocess.PIPE, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
            text=True, creationflags=FLAGS)
        owner = None
        worker = None
        try:
            owner = subprocess.Popen([sys.executable, '-B', str(SCRIPT), 'supervisor', str(root), fault],
                stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                creationflags=FLAGS, close_fds=True, env={**os.environ, 'FAKE_SUPERVISOR_NONCE': nonce})
            wait_file(root / 'supervisor-ready.json')
            if fault == 'before-create':
                self.assertEqual(owner.wait(timeout=6), 17)
                self.assertFalse((root / 'worker-registration.json').exists())
                self.assertFalse((root / 'worker-ready.json').exists())
            else:
                record = wait_file(root / 'worker-registration.json')
                worker = HeldProcess(record['pid'])
                self.assertTrue(matches_registration(worker, Registration(**record)))
                self.assertEqual(wait_file(root / 'worker-ready.json')['pid'], record['pid'])
                if fault == 'after-registration':
                    self.assertEqual(owner.wait(timeout=6), 19)
                    self.assertTrue(worker.is_running())
                    self.assertFalse((root / 'supervisor-result.json').exists())
                (root / 'fake-stop').touch(exist_ok=False)
                self.assertEqual(wait_exit(worker), 0)
                self.assertEqual(wait_file(root / 'fake-saved.json'), {'fake': True, 'reason': 'requested'})
                if fault == 'none':
                    self.assertEqual(owner.wait(timeout=6), 0)
                    self.assertEqual(wait_file(root / 'supervisor-result.json'),
                        {'fake': True, 'exitCode': 0, 'fakeReceiptPresent': True})
            self.assertIsNone(spectator.poll())
        finally:
            original = sys.exc_info()[1]
            failures = []
            if worker is not None:
                try:
                    if worker.is_running():
                        (root / 'fake-stop').touch(exist_ok=True)
                except Exception as error:
                    failures.append('fake stop: ' + type(error).__name__)
                try:
                    wait_exit(worker)
                except Exception as error:
                    failures.append('worker exit: ' + type(error).__name__)
                finally:
                    try:
                        worker.close()
                    except Exception as error:
                        failures.append('worker close: ' + type(error).__name__)
            try:
                try:
                    owner_running = owner is not None and owner.poll() is None
                except Exception as error:
                    failures.append('supervisor poll: ' + type(error).__name__)
                    owner_running = owner is not None
                if owner_running:
                    # Only our fake supervisor; never terminate other processes.
                    owner.wait(timeout=16)
            except Exception as error:
                failures.append('supervisor exit: ' + type(error).__name__)
            if owner is not None and fault != 'before-create' and worker is None:
                # No worker handle means exit is not confirmed. Its fake-only
                # deadline is bounded; keep the run directory for investigation.
                time.sleep(13)
                print('Fake worker identity/exit unknown; evidence retained:', root, file=sys.stderr)
            try:
                if spectator.poll() is None:
                    spectator.communicate(input='\n', timeout=5)
                if spectator.returncode != 0:
                    failures.append('spectator exit not confirmed')
            except Exception as error:
                failures.append('spectator exit: ' + type(error).__name__)
            if failures:
                message = 'fake cleanup unconfirmed; evidence retained at ' + str(root) + ': ' + ', '.join(failures)
                if original is not None:
                    original.add_note(message)
                else:
                    raise RuntimeError(message)

    def test_normal_fake_supervisor(self):
        self.exercise('none')

    def test_supervisor_failure_before_create(self):
        self.exercise('before-create')

    def test_supervisor_failure_after_registration_leaves_fake_worker(self):
        self.exercise('after-registration')

    def test_non_run_directory_is_rejected_without_writes(self):
        root, nonce = setup_root()
        before = {p.name for p in RESEARCH.iterdir()}
        attempted = subprocess.run([sys.executable, '-B', str(SCRIPT), 'supervisor', str(RESEARCH), 'none'],
            stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
            creationflags=FLAGS, env={**os.environ, 'FAKE_SUPERVISOR_NONCE': nonce}, timeout=5)
        self.assertEqual(attempted.returncode, 2)
        self.assertEqual({p.name for p in RESEARCH.iterdir()}, before)


if __name__ == '__main__':
    unittest.main()
