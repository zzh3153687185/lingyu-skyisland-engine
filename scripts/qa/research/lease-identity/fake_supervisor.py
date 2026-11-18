"""Research-only fake supervisor; never use with a real game or session."""
import json
import os
from pathlib import Path
import subprocess
import sys
import time

RESEARCH = Path(__file__).resolve().parent
RUNS = RESEARCH / 'supervisor-runs'
from held_process_candidate import HeldProcess

FLAGS = getattr(subprocess, 'CREATE_NO_WINDOW', 0)


def publish(path, content, *, _halfway=None):
    # Windows os.rename refuses an existing destination. An interrupted write
    # retains the partial for inspection and does not publish incomplete JSON.
    temporary = path.with_name(path.name + '.partial')
    encoded = json.dumps(content)
    middle = len(encoded) // 2
    with temporary.open('x', encoding='utf-8') as out:
        out.write(encoded[:middle])
        out.flush()
        if _halfway is not None:
            _halfway()  # Test-only deterministic interruption barrier.
        out.write(encoded[middle:])
        out.flush()
        os.fsync(out.fileno())
    os.rename(temporary, path)


def validate(root):
    nonce = os.environ.get('FAKE_SUPERVISOR_NONCE', '')
    if (len(nonce) != 32 or any(c not in '0123456789abcdef' for c in nonce)
            or not root.is_absolute() or root.parent != RUNS
            or not root.name.startswith('fake-supervisor-')):
        raise ValueError('invalid test root')
    for part in (root, RUNS, *RUNS.parents):
        info = part.lstat()
        if part.is_symlink() or getattr(info, 'st_file_attributes', 0) & 0x400:
            raise ValueError('reparse point rejected')
    marker = root / 'capability.txt'
    info = marker.lstat()
    if marker.is_symlink() or getattr(info, 'st_file_attributes', 0) & 0x400:
        raise ValueError('invalid marker')
    if marker.read_text(encoding='ascii') != nonce:
        raise ValueError('invalid capability')


def fake_worker(root):
    publish(root / 'worker-ready.json', {'fake': True, 'pid': os.getpid()})
    deadline = time.monotonic() + 12
    while time.monotonic() < deadline:
        if (root / 'fake-stop').is_file():
            publish(root / 'fake-saved.json', {'fake': True, 'reason': 'requested'})
            return 0
        time.sleep(0.04)
    return 8  # Fake-only lifetime bound; not a real game guarantee.


def supervisor(root, fault):
    publish(root / 'supervisor-ready.json', {'fake': True, 'pid': os.getpid()})
    if fault == 'before-create':
        os._exit(17)  # Fault-injection at a known boundary, not inside CreateProcess.
    child = subprocess.Popen([sys.executable, '-B', __file__, 'worker', str(root)],
        stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
        creationflags=FLAGS, close_fds=True)
    with HeldProcess(child.pid) as held:
        publish(root / 'worker-registration.json', {'pid': held.pid,
            'creation_filetime': held.creation_filetime, 'image': held.image})
    if fault == 'after-registration':
        os._exit(19)  # Existing fake worker remains; no Job object is used here.
    try:
        code = child.wait(timeout=15)
    except subprocess.TimeoutExpired:
        publish(root / 'supervisor-result.json', {'fake': True, 'result': 'worker-exit-unknown'})
        return 5
    receipt = root / 'fake-saved.json'
    publish(root / 'supervisor-result.json', {'fake': True, 'exitCode': code,
        'fakeReceiptPresent': receipt.is_file()})
    return 0 if code == 0 else 6


if __name__ == '__main__':
    try:
        mode, root = sys.argv[1], Path(sys.argv[2])
        validate(root)
        if mode == 'worker':
            sys.exit(fake_worker(root))
        if mode == 'supervisor' and len(sys.argv) == 4 and sys.argv[3] in ('none', 'before-create', 'after-registration'):
            sys.exit(supervisor(root, sys.argv[3]))
    except (OSError, ValueError, IndexError):
        pass
    sys.exit(2)
