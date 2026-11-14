import os
import ctypes
from ctypes import wintypes
import subprocess
import sys
import threading
import unittest
from unittest import mock

from held_process_candidate import (HeldProcess, Registration, confirm_live_parent_child,
                                    kernel, matches_registration, snapshot_parent_pid)


def registration_from_launch(child):
    """Capture identity from Popen's original creation handle, not the probe."""
    handle = child._handle
    created, exited, kernel_time, user_time = (wintypes.FILETIME() for _ in range(4))
    if not kernel.GetProcessTimes(handle, ctypes.byref(created), ctypes.byref(exited),
                                  ctypes.byref(kernel_time), ctypes.byref(user_time)):
        raise ctypes.WinError(ctypes.get_last_error())
    size = wintypes.DWORD(32768)
    image = ctypes.create_unicode_buffer(size.value)
    if not kernel.QueryFullProcessImageNameW(handle, 0, image, ctypes.byref(size)):
        raise ctypes.WinError(ctypes.get_last_error())
    return Registration(child.pid, (created.dwHighDateTime << 32) | created.dwLowDateTime, image.value)


class HeldProcessTests(unittest.TestCase):
    def test_current_process_identity_and_close(self):
        with HeldProcess(os.getpid()) as process:
            self.assertTrue(process.is_running())
            self.assertTrue(os.path.isabs(process.image))
            self.assertGreater(process.creation_filetime, 0)
            with self.assertRaises(AttributeError):
                process.pid = 1
            with self.assertRaises(AttributeError):
                process.image = 'another process'
        with self.assertRaises(RuntimeError):
            process.is_running()

    def test_owned_benign_child_exit_is_observed(self):
        child = subprocess.Popen([sys.executable, '-c', 'input()'], stdin=subprocess.PIPE,
                                 stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True)
        try:
            child_registration = registration_from_launch(child)
            with HeldProcess(child.pid) as process:
                self.assertTrue(process.is_running())
                self.assertIsNone(process.exit_code())
                self.assertEqual(os.path.normcase(os.path.realpath(process.image)),
                                 os.path.normcase(os.path.realpath(sys.executable)))
                self.assertEqual(snapshot_parent_pid(child.pid), os.getpid())
                with HeldProcess(os.getpid()) as parent:
                    p = Registration(parent.pid, parent.creation_filetime, parent.image)
                    c = child_registration
                    self.assertTrue(confirm_live_parent_child(parent, process, p, c))
                    self.assertFalse(confirm_live_parent_child(parent, process, p, Registration(c.pid, c.creation_filetime, r'C:\wrong.exe')))
                    self.assertFalse(confirm_live_parent_child(parent, process, p, Registration(c.pid, c.creation_filetime + 1, c.image)))
                    self.assertFalse(confirm_live_parent_child(parent, process, p, Registration(c.pid + 1, c.creation_filetime, c.image)))
                    self.assertFalse(confirm_live_parent_child(process, parent, c, p))
                child.communicate(input='\n', timeout=10)
                self.assertEqual(child.returncode, 0)
                self.assertFalse(process.is_running())
                self.assertEqual(process.exit_code(), 0)
                self.assertFalse(matches_registration(process, c))
        finally:
            if child.poll() is None:
                child.terminate()
                child.wait(timeout=10)

    def test_equal_creation_times_do_not_prove_parentage(self):
        class Fake:
            def __init__(self, pid):
                self.pid, self.creation_filetime, self.image = pid, 123, r'C:\test.exe'
            def is_running(self):
                return True
        parent, child = Fake(1), Fake(2)
        with mock.patch('held_process_candidate.snapshot_parent_pid') as snapshot:
            self.assertFalse(confirm_live_parent_child(parent, child,
                Registration(1, 123, parent.image), Registration(2, 123, child.image)))
            snapshot.assert_not_called()

    def test_sibling_process_is_not_a_parent_and_both_stay_running(self):
        children = []
        try:
            for _ in range(2):
                children.append(subprocess.Popen([sys.executable, '-c', 'input()'],
                    stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True))
            registrations = [registration_from_launch(child) for child in children]
            with HeldProcess(children[0].pid) as first, HeldProcess(children[1].pid) as second:
                self.assertFalse(confirm_live_parent_child(first, second, registrations[0], registrations[1]))
                self.assertTrue(first.is_running())
                self.assertTrue(second.is_running())
            for child in children:
                child.communicate(input='\n', timeout=10)
                self.assertEqual(child.returncode, 0)
        finally:
            for child in children:
                if child.poll() is None:
                    child.terminate()
                    child.wait(timeout=10)

    def test_another_thread_cannot_close_handle_during_wait(self):
        process = HeldProcess(os.getpid())
        entered, release, close_started, closed = (threading.Event() for _ in range(4))
        results, failures = [], []
        def fake_wait(_handle, _timeout):
            entered.set()
            if not release.wait(5):
                raise RuntimeError('test wait timed out')
            return 258
        def observe():
            try:
                results.append(process.is_running())
            except BaseException as error:
                failures.append(error)
        def close():
            try:
                close_started.set()
                process.close()
                closed.set()
            except BaseException as error:
                failures.append(error)
        observer = threading.Thread(target=observe)
        closer = threading.Thread(target=close)
        try:
            with mock.patch.object(kernel, 'WaitForSingleObject', side_effect=fake_wait):
                observer.start()
                self.assertTrue(entered.wait(5))
                closer.start()
                self.assertTrue(close_started.wait(5))
                self.assertFalse(closed.wait(0.1))
                release.set()
                observer.join(5)
                closer.join(5)
            self.assertFalse(observer.is_alive())
            self.assertFalse(closer.is_alive())
            self.assertEqual(failures, [])
            self.assertEqual(results, [True])
            self.assertTrue(closed.is_set())
        finally:
            release.set()
            if observer.ident is not None:
                observer.join(5)
            if closer.ident is not None:
                closer.join(5)
            if process._close_state == 'open':
                process.close()

    def test_invalid_ids_rejected_before_open(self):
        for value in [0, -1, True, 0x100000000, '123']:
            with self.subTest(value=value):
                with self.assertRaises(ValueError):
                    HeldProcess(value)

    def test_wait_failure_never_implies_process_exited(self):
        with HeldProcess(os.getpid()) as process:
            with mock.patch.object(kernel, 'WaitForSingleObject', return_value=0xffffffff):
                with self.assertRaises(OSError):
                    process.is_running()
                with self.assertRaises(OSError):
                    process.exit_code()

    def test_owned_nonzero_exit_code_is_preserved(self):
        child = subprocess.Popen([sys.executable, '-c', 'import sys; input(); sys.exit(7)'],
                                 stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True)
        try:
            with HeldProcess(child.pid) as process:
                child.communicate(input='\n', timeout=10)
                self.assertEqual(child.returncode, 7)
                self.assertEqual(process.exit_code(), 7)
        finally:
            if child.poll() is None:
                child.terminate()
                child.wait(timeout=10)

    def test_signaled_process_may_have_exit_code_259(self):
        child = subprocess.Popen([sys.executable, '-c', 'import sys; input(); sys.exit(259)'],
                                 stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True)
        try:
            with HeldProcess(child.pid) as process:
                child.communicate(input='\n', timeout=10)
                self.assertEqual(child.returncode, 259)
                self.assertFalse(process.is_running())
                self.assertEqual(process.exit_code(), 259)
        finally:
            if child.poll() is None:
                child.terminate()
                child.wait(timeout=10)

    def test_close_failure_marks_ownership_unknown_without_retry(self):
        process = HeldProcess(os.getpid())
        original_handle = process._handle
        try:
            with mock.patch.object(kernel, 'CloseHandle', return_value=False):
                with self.assertRaises(OSError):
                    process.close()
                self.assertIsNone(process._handle)
                self.assertEqual(process._close_state, 'unknown')
                with self.assertRaises(RuntimeError):
                    process.close()
        finally:
            # The test's fake CloseHandle did not call the OS; this cleanup
            # applies only to the known, still-owned test handle.
            self.assertTrue(kernel.CloseHandle(original_handle))

    def test_interruption_after_real_close_never_retries_stale_value(self):
        process = HeldProcess(os.getpid())
        actual_close = kernel.CloseHandle
        def close_then_interrupt(handle):
            self.assertTrue(actual_close(handle))
            raise KeyboardInterrupt()
        with mock.patch.object(kernel, 'CloseHandle', side_effect=close_then_interrupt):
            with self.assertRaises(KeyboardInterrupt):
                process.close()
        self.assertEqual(process._close_state, 'unknown')
        self.assertIsNone(process._handle)
        with self.assertRaises(RuntimeError):
            process.close()

    def test_close_failure_does_not_replace_body_error(self):
        process = HeldProcess(os.getpid())
        original_handle = process._handle
        try:
            with mock.patch.object(kernel, 'CloseHandle', return_value=False):
                with self.assertRaisesRegex(RuntimeError, 'body failure') as caught:
                    with process:
                        raise RuntimeError('body failure')
                self.assertTrue(any('cleanup also failed' in note for note in caught.exception.__notes__))
                self.assertIsNone(process._handle)
                self.assertEqual(process._close_state, 'unknown')
        finally:
            self.assertTrue(kernel.CloseHandle(original_handle))

    def test_failed_identity_and_failed_close_preserve_both_failures(self):
        handles = []
        def refuse_close(handle):
            handles.append(handle)
            return False
        try:
            with mock.patch.object(kernel, 'QueryFullProcessImageNameW', return_value=False), \
                 mock.patch.object(kernel, 'CloseHandle', side_effect=refuse_close):
                with self.assertRaises(OSError) as caught:
                    HeldProcess(os.getpid())
                self.assertTrue(any('cleanup also failed' in note for note in caught.exception.__notes__))
        finally:
            for handle in handles:
                self.assertTrue(kernel.CloseHandle(handle))

    def test_snapshot_failure_does_not_hide_cleanup_failure(self):
        handles = []
        def refuse_close(handle):
            handles.append(handle)
            return False
        try:
            with mock.patch.object(kernel, 'Process32FirstW', return_value=False), \
                 mock.patch.object(kernel, 'CloseHandle', side_effect=refuse_close):
                with self.assertRaises(OSError) as caught:
                    snapshot_parent_pid(os.getpid())
                self.assertTrue(any('cleanup also failed' in note for note in caught.exception.__notes__))
        finally:
            for handle in handles:
                self.assertTrue(kernel.CloseHandle(handle))


if __name__ == '__main__':
    unittest.main()
