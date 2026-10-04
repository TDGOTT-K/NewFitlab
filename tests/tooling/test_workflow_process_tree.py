import ctypes
import os
import subprocess
import sys
import time
from pathlib import Path

from support import BoardCase, REPO
from workboard.model import read_json
from workboard.resources import ValidationSlot, alive, validation_activity


# The root exits immediately. Its child starts a continuously writing grandchild and then exits too.
# Readiness is published by the grandchild, so tests never guess whether the launch reached that point.
TREE = """
import os, subprocess, sys, time
from pathlib import Path
role, directory, mode = sys.argv[1:]
directory = Path(directory)
(directory / (role + '.pid')).write_text(str(os.getpid()))
if role != 'grandchild':
    next_role = 'child' if role == 'parent' else 'grandchild'
    subprocess.Popen([sys.executable, __file__, next_role, str(directory), mode])
else:
    with (directory / 'writes.txt').open('a') as stream:
        (directory / 'ready').write_text('ready')
        while not (directory / 'release').exists():
            stream.write('old work\\n'); stream.flush(); time.sleep(0.02)
    if mode == 'failure':
        raise SystemExit(7)
"""

MANAGER = """
import _thread, json, sys, threading, time
from pathlib import Path
sys.path.insert(0, sys.argv[1])
from workboard.processes import execute
from workboard.resources import ValidationSlot
root, fixture, directory, mode = map(str, sys.argv[2:])
directory = Path(directory)
if mode == 'cancel':
    def cancel():
        while not (directory / 'ready').exists():
            time.sleep(0.01)
        time.sleep(0.3)
        _thread.interrupt_main()
    threading.Thread(target=cancel, daemon=True).start()
try:
    with ValidationSlot(root, 'tree-manager', 'light' if mode == 'orphan' else 'heavy', 3) as slot:
        result = execute([sys.executable, fixture, 'parent', str(directory), mode],
                         root, directory / 'output.log', 1.5 if mode == 'timeout' else 20, slot=slot)
    (directory / 'result.json').write_text(json.dumps(result))
except KeyboardInterrupt:
    (directory / 'cancelled').write_text('KeyboardInterrupt')
"""


class WorkflowProcessTreeTests(BoardCase):
    def setUp(self):
        super().setUp()
        self.assertEqual('nt', os.name, 'Native Windows process-tree acceptance requires Windows')
        self.fixture = self.root / 'tree.py'
        self.fixture.write_text(TREE, encoding='utf-8')
        self.directory = self.root / 'tree-run'
        self.directory.mkdir()
        self.manager = None
        self.handles = []

    def tearDown(self):
        try:
            (self.directory / 'release').touch()
            if self.manager and self.manager.poll() is None:
                self.manager.kill()
                self.manager.wait(timeout=5)
            for handle in self.handles:
                self.kernel.CloseHandle(handle)
        finally:
            super().tearDown()

    def start(self, mode):
        self.manager = subprocess.Popen([sys.executable, '-c', MANAGER, str(REPO / 'scripts'),
                                         str(self.root), str(self.fixture), str(self.directory), mode])
        self.wait_for(lambda: (self.directory / 'ready').is_file())
        self.kernel = ctypes.WinDLL('kernel32', use_last_error=True)
        self.kernel.OpenProcess.argtypes = [ctypes.c_ulong, ctypes.c_int, ctypes.c_ulong]
        self.kernel.OpenProcess.restype = ctypes.c_void_p
        self.kernel.WaitForSingleObject.argtypes = [ctypes.c_void_p, ctypes.c_ulong]
        self.kernel.CloseHandle.argtypes = [ctypes.c_void_p]
        pid = int((self.directory / 'grandchild.pid').read_text())
        handle = self.kernel.OpenProcess(0x100000, False, pid)
        self.assertTrue(handle, ctypes.get_last_error())
        self.handles.append(handle)
        return handle

    def wait_for(self, predicate):
        deadline = time.monotonic() + 8
        while not predicate():
            self.assertLess(time.monotonic(), deadline, 'Fixture did not publish expected state')
            time.sleep(0.02)

    def assert_drained(self, handle):
        self.assertEqual(0, self.kernel.WaitForSingleObject(handle, 5000), 'Grandchild survived cleanup')
        writes = (self.directory / 'writes.txt').read_bytes()
        with ValidationSlot(self.root, 'successor', 'heavy', 2):
            self.assertEqual(writes, (self.directory / 'writes.txt').read_bytes())
            with (self.directory / 'writes.txt').open('a') as stream:
                stream.write('successor\n')
        self.assertEqual(writes + b'successor\r\n', (self.directory / 'writes.txt').read_bytes())

    def test_parent_and_child_early_exit_do_not_release_checkout_or_heavy_slot(self):
        handle = self.start('normal')
        parent = int((self.directory / 'parent.pid').read_text())
        child = int((self.directory / 'child.pid').read_text())
        self.wait_for(lambda: not alive(parent) and not alive(child))
        self.assertIsNone(self.manager.poll())
        rows = [r for r in validation_activity(self.root) if r['name'] == 'tree-manager']
        self.assertEqual(1, len(rows))
        self.assertEqual('running', rows[0]['state'])
        self.assertTrue(rows[0]['job_name'])
        linked = self.root / '.worktrees/other'
        self.git('worktree', 'add', '--detach', str(linked), 'HEAD')
        for root, lane in ((self.root, 'light'), (linked, 'heavy')):
            with self.assertRaises(TimeoutError):
                with ValidationSlot(root, 'too-early', lane, 0):
                    self.fail('Early root exit released resources while grandchild still writes')
        with ValidationSlot(linked, 'independent', 'light', 0):
            self.assertIsNone(self.manager.poll())
        (self.directory / 'release').touch()
        self.assertEqual(0, self.manager.wait(timeout=5))
        self.assertEqual(0, read_json(self.directory / 'result.json')['exit_code'])
        self.assert_drained(handle)

    def test_timeout_cleans_tree_after_direct_parent_exits(self):
        handle = self.start('timeout')
        self.assertEqual(0, self.manager.wait(timeout=8))
        result = read_json(self.directory / 'result.json')
        self.assertTrue(result['timed_out'])
        self.assertNotEqual(0, result['exit_code'])
        self.assert_drained(handle)

    def test_keyboard_cancel_propagates_and_cleans_tree(self):
        handle = self.start('cancel')
        self.assertEqual(0, self.manager.wait(timeout=8))
        self.assertEqual('KeyboardInterrupt', (self.directory / 'cancelled').read_text())
        self.assertFalse((self.directory / 'result.json').exists())
        self.assert_drained(handle)

    def test_killed_manager_cannot_leave_grandchild_writing_under_successor(self):
        handle = self.start('normal')
        self.manager.kill()
        self.assertNotEqual(0, self.manager.wait(timeout=5))
        self.assert_drained(handle)
        rows = validation_activity(self.root)
        self.assertFalse(any(r['state'] == 'orphan_running' for r in rows))
        self.assertTrue(any(r['name'] == 'tree-manager' and r['state'] == 'interrupted' for r in rows))

    def test_named_job_blocks_orphan_even_when_direct_child_has_exited(self):
        handle = self.start('orphan')
        self.wait_for(lambda: not alive(int((self.directory / 'parent.pid').read_text())))
        original = next(r for r in validation_activity(self.root) if r['name'] == 'tree-manager')
        orphan = ValidationSlot(self.root, 'orphan-copy', 'heavy', 0)
        orphan.data.update(pid=2147483647, child_pid=original['child_pid'],
                           job_name=original['job_name'], state='running')
        orphan.save()
        self.assertEqual('orphan_running', next(r for r in validation_activity(self.root)
                                               if r['name'] == 'orphan-copy')['state'])
        # Another checkout obtains its own lock but must refuse this actual live heavy job.
        linked = self.root / '.worktrees/other'
        self.git('worktree', 'add', '--detach', str(linked), 'HEAD')
        with self.assertRaisesRegex(ValueError, 'still runs'):
            with ValidationSlot(linked, 'successor', 'heavy', 0):
                self.fail('Named job was ignored because its root had exited')
        self.manager.kill()
        self.manager.wait(timeout=5)
        self.assert_drained(handle)
