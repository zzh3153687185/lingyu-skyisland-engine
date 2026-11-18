"""Isolated fake-process experiment. It cannot observe or command a game.

The marker files and worker are test-only. This does not provide a production
watchdog, an authenticated handoff, or a real game/save guarantee.
"""
import ctypes
from ctypes import wintypes
import json
import os
from pathlib import Path
import stat
import subprocess
import sys
import time
import uuid

from held_process_candidate import HeldProcess, Registration, confirm_live_parent_child, kernel


FLAGS = getattr(subprocess, 'CREATE_NO_WINDOW', 0)
LAB_BASE = Path(__file__).resolve().parent / 'lab-runs'


def validate_lab_root(root):
    """Accident guard for fake tests, not a malicious-user security boundary."""
    nonce = os.environ.get('QA_LEASE_LAB_NONCE', '')
    if len(nonce) != 32 or any(c not in '0123456789abcdef' for c in nonce):
        raise ValueError('missing laboratory capability')
    if not root.is_absolute() or root.parent != LAB_BASE or not root.name.startswith('qa-lease-lab-'):
        raise ValueError('outside laboratory base')
    # Reject existing reparse points, including junctions, on each component.
    for path in (root, LAB_BASE, *LAB_BASE.parents):
        info = path.lstat()
        if stat.S_ISLNK(info.st_mode) or getattr(info, 'st_file_attributes', 0) & 0x400:
            raise ValueError('reparse point in laboratory path')
    marker = root / '.fake-lease-lab'
    info = marker.lstat()
    if not stat.S_ISREG(info.st_mode) or getattr(info, 'st_file_attributes', 0) & 0x400:
        raise ValueError('invalid laboratory marker')
    if marker.read_text(encoding='ascii') != nonce:
        raise ValueError('laboratory capability mismatch')


def launch(*args):
    return subprocess.Popen([sys.executable, '-B', __file__, *map(str, args)],
        stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
        creationflags=FLAGS, close_fds=True)


def publish(path, payload):
    temporary = path.with_suffix('.tmp')
    with temporary.open('x', encoding='utf-8') as stream:
        json.dump(payload, stream)
        stream.flush()
        os.fsync(stream.fileno())
    os.rename(temporary, path)  # Windows fails if target exists; never overwrite.


def finish(root, payload):
    publish(root / 'result.json', payload)
    # Keep this fake observer available briefly for the test to acquire a handle
    # and verify real termination; bounded if the test itself disappears.
    deadline = time.monotonic() + 5
    while not (root / 'observer-ack').exists() and time.monotonic() < deadline:
        time.sleep(0.04)
    return 0


def capture_child(child):
    # Popen's original Windows creation handle is held independently of the
    # observer's later attachment. This private CPython handle is lab-only.
    h = child._handle
    created, exited, kt, ut = (wintypes.FILETIME() for _ in range(4))
    if not kernel.GetProcessTimes(h, ctypes.byref(created), ctypes.byref(exited), ctypes.byref(kt), ctypes.byref(ut)):
        raise ctypes.WinError(ctypes.get_last_error())
    size = wintypes.DWORD(32768)
    image = ctypes.create_unicode_buffer(size.value)
    if not kernel.QueryFullProcessImageNameW(h, 0, image, ctypes.byref(size)):
        raise ctypes.WinError(ctypes.get_last_error())
    return {'pid': child.pid, 'creation_filetime': (created.dwHighDateTime << 32) | created.dwLowDateTime,
            'image': image.value}


def worker(root):
    deadline = time.monotonic() + 15
    while time.monotonic() < deadline:
        if (root / 'fake-natural').is_file():
            publish(root / 'fake-saved.json', {'fake': True, 'cause': 'natural'})
            return 0
        if (root / 'fake-stop').is_file() and not (root / 'test-ignore-stop').is_file():
            request = json.loads((root / 'fake-stop').read_text(encoding='utf-8'))
            publish(root / 'fake-saved.json', {'fake': True, 'cause': 'request', 'requestId': request['id']})
            return 0
        time.sleep(0.04)
    return 8  # Bounded lab fallback, unrelated to real processes.


def owner(root, fault):
    if fault == 'barrier':
        (root / 'test-bind-barrier').touch(exist_ok=False)
    if fault == 'trigger-barrier':
        (root / 'test-trigger-barrier').touch(exist_ok=False)
    if fault == 'publish-barrier':
        (root / 'test-publish-barrier').touch(exist_ok=False)
    if fault == 'ignore-stop':
        (root / 'test-ignore-stop').touch(exist_ok=False)
    observer = launch('observer', root, 'exit-early' if fault == 'observer-exit' else '')
    deadline = time.monotonic() + 5
    while not (root / 'ready.json').exists() and time.monotonic() < deadline:
        if observer.poll() is not None:
            return 3
        time.sleep(0.04)
    if not (root / 'ready.json').exists():
        return 4
    if fault == 'observer-exit':
        observer.wait(timeout=3)  # Test-only barrier to reproduce a dead observer.
    if observer.poll() is not None:
        return 3
    if fault == 'observer-loss-after-check':
        # Fault-only rendezvous: expose the gap between the poll and launch.
        # No production process or real session is supported by this lab.
        publish(root / 'waiting-after-observer-check.json', {'waiting': True})
        launch_deadline = time.monotonic() + 5
        while not (root / 'allow-worker').exists() and time.monotonic() < launch_deadline:
            time.sleep(0.04)
        if not (root / 'allow-worker').exists():
            return 4
    if fault == 'no-registration':
        deadline = time.monotonic() + 9
        while time.monotonic() < deadline:
            time.sleep(0.04)
        return 6
    child = launch('worker', root)
    try:
        record = capture_child(child)
        publish(root / 'worker-info.json', record)
        if fault == 'bad':
            record['creation_filetime'] += 1
        if fault == 'bad-pid':
            record['pid'] = 0
        if fault == 'bad-json':
            with (root / 'registration.json').open('x', encoding='utf-8') as stream:
                stream.write('{')
        else:
            publish(root / 'registration.json', record)
        return child.wait(timeout=16)
    except subprocess.TimeoutExpired:
        # This is a test-owned bounded process, but don't force it from the lab.
        return 5
    finally:
        original = sys.exc_info()[1]
        cleanup_errors = []
        try:
            running = child.poll() is None
        except Exception as error:
            cleanup_errors.append('poll: ' + type(error).__name__)
            running = True  # Unknown is not proof of exit; still attempt wait.
        if running:
            try:
                (root / 'fake-natural').touch(exist_ok=True)
            except Exception as error:
                cleanup_errors.append('marker: ' + type(error).__name__)
            try:
                child.wait(timeout=3)
            except Exception as error:
                cleanup_errors.append('wait: ' + type(error).__name__)
        if cleanup_errors:
            message = 'fake worker cleanup unconfirmed: ' + ', '.join(cleanup_errors)
            if original is not None:
                original.add_note(message)
            else:
                raise RuntimeError(message)


def observer(root, exit_early=False):
    parent_pid = os.getppid()
    deadline = time.monotonic() + 8
    with HeldProcess(parent_pid) as parent:
        parent_record = Registration(parent.pid, parent.creation_filetime, parent.image)
        publish(root / 'ready.json', {'ready': True, 'observerPid': os.getpid(), 'ownerPid': parent_pid})
        if exit_early:
            return 7  # Test-only fault: observer dies after initial readiness.
        while not (root / 'registration.json').exists() and time.monotonic() < deadline:
            if (root / 'test-observer-exit-before-registration').is_file():
                return 17  # Fake observer fault, before a worker is registered.
            if not parent.is_running():
                return finish(root, {'result': 'unknown-before-registration'})
            time.sleep(0.04)
        if not (root / 'registration.json').exists():
            return finish(root, {'result': 'unknown-no-registration'})
        record = json.loads((root / 'registration.json').read_text(encoding='utf-8'))
        with HeldProcess(record['pid']) as child:
            expected = Registration(**record)
            if (root / 'test-bind-barrier').exists():
                publish(root / 'waiting-to-bind.json', {'waiting': True})
                while not (root / 'allow-bind').exists() and time.monotonic() < deadline:
                    time.sleep(0.04)
                if not (root / 'allow-bind').exists():
                    return finish(root, {'result': 'unknown-binding-timeout'})
                if not parent.is_running():
                    return finish(root, {'result': 'parent-exited-before-bind'})
            if not confirm_live_parent_child(parent, child, parent_record, expected):
                return finish(root, {'result': 'identity-refused'})
            publish(root / 'bound.json', {'bound': True})
            while child.is_running() and parent.is_running() and time.monotonic() < deadline:
                if (root / 'test-observer-exit').is_file():
                    return 17  # Test-only voluntary observer failure after binding.
                time.sleep(0.04)
            if not child.is_running():
                return finish(root, {'result': 'already-exited', 'exitCode': child.exit_code()})
            if (root / 'test-trigger-barrier').exists():
                publish(root / 'waiting-to-trigger.json', {'waiting': True})
                trigger_deadline = time.monotonic() + 3
                while not (root / 'allow-trigger').exists() and time.monotonic() < trigger_deadline:
                    time.sleep(0.04)
                if not (root / 'allow-trigger').exists():
                    return finish(root, {'result': 'unknown-trigger-timeout'})
            if not child.is_running():
                return finish(root, {'result': 'already-exited', 'exitCode': child.exit_code()})
            # These are samples before a later barrier and publication. They
            # do not describe the instant of delivery or establish causality.
            owner_exited = not parent.is_running()
            lease_expired = time.monotonic() >= deadline
            if (root / 'test-publish-barrier').exists():
                publish(root / 'waiting-to-publish.json', {'waiting': True})
                publish_deadline = time.monotonic() + 3
                while not (root / 'allow-publish').exists() and time.monotonic() < publish_deadline:
                    time.sleep(0.04)
                if not (root / 'allow-publish').exists():
                    return finish(root, {'result': 'unknown-publish-timeout'})
            # This marker is consumed only by this file's fake worker, not by
            # any game protocol. Real sessions are intentionally unsupported.
            request_id = uuid.uuid4().hex
            publish(root / 'fake-stop', {'id': request_id})
            wait_until = time.monotonic() + 3
            while child.is_running() and time.monotonic() < wait_until:
                time.sleep(0.04)
            if child.is_running():
                return finish(root, {'result': 'unknown-still-running',
                    'sampledOwnerExitedBeforePublish': owner_exited, 'sampledLeaseExpiredBeforePublish': lease_expired})
            else:
                ack_path = root / 'fake-saved.json'
                acknowledgement = json.loads(ack_path.read_text(encoding='utf-8')) if ack_path.is_file() else {}
                matched = (acknowledgement.get('cause') == 'request'
                           and acknowledgement.get('requestId') == request_id)
                return finish(root, {'result': 'fake-exit-observed', 'exitCode': child.exit_code(),
                    'requestConsumed': matched, 'sampledOwnerExitedBeforePublish': owner_exited,
                    'sampledLeaseExpiredBeforePublish': lease_expired})
    return 0


if __name__ == '__main__':
    mode, root = sys.argv[1], Path(sys.argv[2])
    try:
        validate_lab_root(root)
    except (OSError, ValueError):
        sys.exit(2)
    if mode == 'owner':
        sys.exit(owner(root, sys.argv[3] if len(sys.argv) > 3 else ''))
    if mode == 'observer':
        try:
            sys.exit(observer(root, len(sys.argv) > 3 and sys.argv[3] == 'exit-early'))
        except Exception:
            # Do not expose input, tokens, paths, or internal exception objects.
            try:
                sys.exit(finish(root, {'result': 'unknown-observer-error'}))
            except Exception:
                sys.exit(2)  # Result logging also failed; external status is unknown.
    if mode == 'worker':
        sys.exit(worker(root))
    sys.exit(2)
