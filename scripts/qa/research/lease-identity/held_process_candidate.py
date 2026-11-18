"""Read-only Windows process-handle research; no process control or commands.

An open handle prevents confusing a subsequently reused PID with this process.
It does not prove parentage, session identity, safe paths, or watchdog liveness.
"""
import ctypes
from ctypes import wintypes
from dataclasses import dataclass
import os
import threading

if os.name != 'nt':
    raise RuntimeError('This research probe requires Windows')

kernel = ctypes.WinDLL('kernel32', use_last_error=True)
kernel.OpenProcess.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
kernel.OpenProcess.restype = wintypes.HANDLE
kernel.GetProcessId.argtypes = [wintypes.HANDLE]
kernel.GetProcessId.restype = wintypes.DWORD
kernel.CloseHandle.argtypes = [wintypes.HANDLE]
kernel.CloseHandle.restype = wintypes.BOOL
kernel.GetProcessTimes.argtypes = [wintypes.HANDLE, ctypes.POINTER(wintypes.FILETIME),
    ctypes.POINTER(wintypes.FILETIME), ctypes.POINTER(wintypes.FILETIME), ctypes.POINTER(wintypes.FILETIME)]
kernel.GetProcessTimes.restype = wintypes.BOOL
kernel.QueryFullProcessImageNameW.argtypes = [wintypes.HANDLE, wintypes.DWORD,
    wintypes.LPWSTR, ctypes.POINTER(wintypes.DWORD)]
kernel.QueryFullProcessImageNameW.restype = wintypes.BOOL
kernel.WaitForSingleObject.argtypes = [wintypes.HANDLE, wintypes.DWORD]
kernel.WaitForSingleObject.restype = wintypes.DWORD
kernel.GetExitCodeProcess.argtypes = [wintypes.HANDLE, ctypes.POINTER(wintypes.DWORD)]
kernel.GetExitCodeProcess.restype = wintypes.BOOL
kernel.CreateToolhelp32Snapshot.argtypes = [wintypes.DWORD, wintypes.DWORD]
kernel.CreateToolhelp32Snapshot.restype = wintypes.HANDLE


class ProcessEntry(ctypes.Structure):
    _fields_ = [('dwSize', wintypes.DWORD), ('cntUsage', wintypes.DWORD),
                ('th32ProcessID', wintypes.DWORD), ('th32DefaultHeapID', ctypes.c_size_t),
                ('th32ModuleID', wintypes.DWORD), ('cntThreads', wintypes.DWORD),
                ('th32ParentProcessID', wintypes.DWORD), ('pcPriClassBase', wintypes.LONG),
                ('dwFlags', wintypes.DWORD), ('szExeFile', wintypes.WCHAR * 260)]


kernel.Process32FirstW.argtypes = [wintypes.HANDLE, ctypes.POINTER(ProcessEntry)]
kernel.Process32FirstW.restype = wintypes.BOOL
kernel.Process32NextW.argtypes = [wintypes.HANDLE, ctypes.POINTER(ProcessEntry)]
kernel.Process32NextW.restype = wintypes.BOOL

QUERY_LIMITED = 0x1000
SYNCHRONIZE = 0x00100000
WAIT_OBJECT_0 = 0
WAIT_TIMEOUT = 258
TH32CS_SNAPPROCESS = 0x2
ERROR_NO_MORE_FILES = 18
INVALID_HANDLE_VALUE = ctypes.c_void_p(-1).value


class HeldProcess:
    """Hold one OS process identity until close; all operations are read-only."""
    def __init__(self, pid: int):
        if type(pid) is not int or pid <= 0 or pid > 0xffffffff:
            raise ValueError('invalid PID')
        self._lock = threading.RLock()
        handle = kernel.OpenProcess(QUERY_LIMITED | SYNCHRONIZE, False, pid)
        if not handle:
            raise ctypes.WinError(ctypes.get_last_error())
        self._handle = handle
        self._close_state = 'open'
        try:
            if self.pid != pid or not self.image or not self.creation_filetime:
                raise RuntimeError('process identity unavailable')
        except BaseException as original:
            try:
                self.close()
            except Exception as cleanup:
                original.add_note('Process-handle cleanup also failed: ' + str(cleanup))
            raise

    @property
    def pid(self):
        with self._lock:
            if self._close_state != 'open' or not self._handle:
                raise RuntimeError('handle already closed')
            result = kernel.GetProcessId(self._handle)
            if not result:
                raise ctypes.WinError(ctypes.get_last_error())
            return result

    @property
    def image(self):
        with self._lock:
            if self._close_state != 'open' or not self._handle:
                raise RuntimeError('handle already closed')
            size = wintypes.DWORD(32768)
            path = ctypes.create_unicode_buffer(size.value)
            if not kernel.QueryFullProcessImageNameW(self._handle, 0, path, ctypes.byref(size)):
                raise ctypes.WinError(ctypes.get_last_error())
            return path.value

    @property
    def creation_filetime(self):
        with self._lock:
            if self._close_state != 'open' or not self._handle:
                raise RuntimeError('handle already closed')
            created, exited, kernel_time, user_time = (wintypes.FILETIME() for _ in range(4))
            if not kernel.GetProcessTimes(self._handle, ctypes.byref(created), ctypes.byref(exited),
                                          ctypes.byref(kernel_time), ctypes.byref(user_time)):
                raise ctypes.WinError(ctypes.get_last_error())
            return (created.dwHighDateTime << 32) | created.dwLowDateTime

    def is_running(self) -> bool:
        with self._lock:
            if self._close_state != 'open' or not self._handle:
                raise RuntimeError('handle already closed')
            result = kernel.WaitForSingleObject(self._handle, 0)
            if result == WAIT_TIMEOUT:
                return True
            if result == WAIT_OBJECT_0:
                return False
            raise ctypes.WinError(ctypes.get_last_error())

    def exit_code(self):
        """Return unsigned OS exit code only after this same handle is signaled."""
        with self._lock:
            if self.is_running():
                return None
            code = wintypes.DWORD()
            if not kernel.GetExitCodeProcess(self._handle, ctypes.byref(code)):
                raise ctypes.WinError(ctypes.get_last_error())
            return code.value

    def close(self):
        with self._lock:
            if self._close_state == 'closed':
                return
            if self._close_state != 'open' or not self._handle:
                raise RuntimeError('handle close state unknown; do not retry blindly')
            handle = self._handle
            # Mark unknown before entering the OS call: an asynchronous exception
            # after successful CloseHandle must never cause a second close on a
            # numeric handle value that the OS may already have reused.
            self._close_state = 'unknown'
            self._handle = None
            succeeded = kernel.CloseHandle(handle)
            error = ctypes.get_last_error()
            if not succeeded:
                # FALSE can mean INVALID_HANDLE; ownership can no longer be
                # established. Never retry the numeric value after failure.
                raise ctypes.WinError(error)
            self._close_state = 'closed'

    def __enter__(self):
        return self

    def __exit__(self, _kind, original, _traceback):
        try:
            self.close()
        except Exception as cleanup:
            if original is None:
                raise
            original.add_note('Process-handle cleanup also failed: ' + str(cleanup))
        return False


def snapshot_parent_pid(pid: int) -> int:
    """Read the parent PID from one snapshot; never returns other process details."""
    if type(pid) is not int or pid <= 0 or pid > 0xffffffff:
        raise ValueError('invalid PID')
    snapshot = kernel.CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0)
    if not snapshot or snapshot == INVALID_HANDLE_VALUE:
        raise ctypes.WinError(ctypes.get_last_error())
    try:
        entry = ProcessEntry()
        entry.dwSize = ctypes.sizeof(ProcessEntry)
        if not kernel.Process32FirstW(snapshot, ctypes.byref(entry)):
            raise ctypes.WinError(ctypes.get_last_error())
        while True:
            if entry.th32ProcessID == pid:
                parent_pid = entry.th32ParentProcessID
                break
            if not kernel.Process32NextW(snapshot, ctypes.byref(entry)):
                error = ctypes.get_last_error()
                if error == ERROR_NO_MORE_FILES:
                    raise LookupError('process missing from snapshot')
                raise ctypes.WinError(error)
    except BaseException as original:
        if not kernel.CloseHandle(snapshot):
            original.add_note('Snapshot-handle cleanup also failed: ' + str(ctypes.WinError(ctypes.get_last_error())))
        raise
    if not kernel.CloseHandle(snapshot):
        raise ctypes.WinError(ctypes.get_last_error())
    return parent_pid


@dataclass(frozen=True)
class Registration:
    """Identity supplied by the trusted launcher at process creation time."""
    pid: int
    creation_filetime: int
    image: str


def matches_registration(process: HeldProcess, expected: Registration) -> bool:
    """Compare with launcher-supplied identity, never accepting missing fields."""
    if (not isinstance(expected, Registration) or type(expected.pid) is not int or expected.pid <= 0
            or type(expected.creation_filetime) is not int or expected.creation_filetime <= 0
            or not isinstance(expected.image, str) or not os.path.isabs(expected.image)):
        return False
    return (process.is_running() and process.pid == expected.pid
            and process.creation_filetime == expected.creation_filetime
            and os.path.normcase(os.path.normpath(process.image)) == os.path.normcase(os.path.normpath(expected.image))
            and process.is_running())


def confirm_live_parent_child(parent: HeldProcess, child: HeldProcess,
                              expected_parent: Registration, expected_child: Registration) -> bool:
    """Compare held live identities; no signaling and no filesystem trust proof.

    The caller must keep both handles open and recheck immediately before any
    separately reviewed action. This snapshot is not protection against a
    malicious local actor, reparse points, or observer failure.
    """
    if parent.pid == child.pid or not matches_registration(parent, expected_parent) or not matches_registration(child, expected_child):
        return False
    if child.creation_filetime <= parent.creation_filetime:
        return False
    if snapshot_parent_pid(child.pid) != parent.pid:
        return False
    return parent.is_running() and child.is_running()
