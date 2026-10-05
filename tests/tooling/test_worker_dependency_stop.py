"""Protocol 2 uses real Python substitutes and durable Board holds, never a model or formal worker."""
import ctypes
import json
import os
import subprocess
import sys
import time

from support import BoardCase, REPO
from workboard.candidates import invalidate
from workboard.model import read_json, write_json
from workboard.resources import alive
from workboard.worker_control import run


FIXTURE = """
import os, subprocess, sys, time
from pathlib import Path
directory, role, mode = sys.argv[1:]
directory = Path(directory)
(directory / (role + '.pid')).write_text(str(os.getpid()))
if role == 'parent':
    data = sys.stdin.buffer.read()
    (directory / 'prompt-received.bin').write_bytes(data)
    print('PYTHON_SUBSTITUTE_READ_PROMPT', flush=True)
if mode == 'normal':
    (directory / 'preserved.txt').write_bytes(b'normal result kept')
elif mode == 'tree' and role != 'grandchild':
    next_role = 'child' if role == 'parent' else 'grandchild'
    subprocess.Popen([sys.executable, __file__, str(directory), next_role, mode])
else:
    (directory / 'preserved.txt').write_bytes(b'artifact saved before dependency hold')
    deadline = time.monotonic() + 9
    with (directory / 'writes.bin').open('ab') as stream:
        stream.write(b'first write\\n'); stream.flush()
        (directory / 'ready').write_text('ready')
        while not (directory / 'release').exists() and time.monotonic() < deadline:
            stream.write(b'writing\\n'); stream.flush(); time.sleep(0.02)
"""


class WorkerDependencyStopTests(BoardCase):
    def setUp(self):
        super().setUp()
        self.assertEqual("nt", os.name, "Real Windows Job process-tree assertions require Windows")
        self.tasks["T0"] = {**self.tasks["T1"], "id": "T0", "write": ["source.txt"]}
        self.tasks["T1"] = {**self.tasks["T1"], "write": ["affected/"], "depends": ["T0"],
                            "consumes": {"T0": {"paths": ["source.txt"], "allow_candidate": False}}}
        self.tasks["T2"] = {**self.tasks["T2"], "write": ["independent/"]}
        self.plan["tasks"] = list(self.tasks.values())
        self.finish("T0")
        self.tokens = {task: self.board.claim(self.plan, self.tasks, task, "python-substitute-" + task)
                       for task in ("T1", "T2")}
        self.fixture = self.root / "python-substitute.py"
        self.fixture.write_text(FIXTURE, encoding="utf-8")
        self.prompt_bytes = "仅测试替身，不启动模型。\nsecond prompt line\n".encode("utf-8")
        self.prompt = self.root / "prompt.txt"
        self.prompt.write_bytes(self.prompt_bytes)
        self.processes, self.streams, self.handles = [], [], []
        self.directories = []
        self.kernel = ctypes.WinDLL("kernel32", use_last_error=True)
        self.kernel.OpenProcess.argtypes = [ctypes.c_ulong, ctypes.c_int, ctypes.c_ulong]
        self.kernel.OpenProcess.restype = ctypes.c_void_p
        self.kernel.WaitForSingleObject.argtypes = [ctypes.c_void_p, ctypes.c_ulong]
        self.kernel.WaitForSingleObject.restype = ctypes.c_ulong
        self.kernel.CloseHandle.argtypes = [ctypes.c_void_p]

    def tearDown(self):
        try:
            for directory in self.directories:
                (directory / "release").touch()
            for process in self.processes:
                if process.poll() is None:
                    try:
                        process.wait(timeout=3)
                    except subprocess.TimeoutExpired:
                        process.kill()
                        process.wait(timeout=3)
            for handle in self.handles:
                self.kernel.CloseHandle(handle)
            for stream in self.streams:
                stream.close()
        finally:
            super().tearDown()

    def request(self, task="T1", mode="normal"):
        directory = self.root / ("affected" if task == "T1" else "independent")
        directory.mkdir(exist_ok=True)
        self.directories.append(directory)
        return {"workflow_protocol": 2, "board_path": str(self.board.path), "task": task,
                "claim": self.tokens[task], "worktree": str(directory), "base": self.git("rev-parse", "HEAD"),
                "command": [sys.executable, str(self.fixture), str(directory), "parent", mode],
                "prompt": str(self.prompt), "timeout_seconds": 10}

    def hold(self):
        result = invalidate(self.board, self.tasks, "T0", "coordinator", ["source.txt"],
                            "provider source requires scoped repair")
        self.assertEqual(["T1"], result["affected"])
        rows = self.board.db.execute("SELECT task,epoch,reason FROM work_holds").fetchall()
        self.assertEqual([("T1", self.tokens["T1"]["epoch"], "provider source requires scoped repair")],
                         [tuple(row) for row in rows])
        return rows[0]["reason"]

    def wrapper(self, request):
        receipt = self.root / ("receipt-" + request["task"])
        write_json(receipt / "request.json", request)
        stream = (receipt / "wrapper.log").open("wb")
        self.streams.append(stream)
        process = subprocess.Popen([sys.executable, str(REPO / "scripts/worker_process.py"), str(receipt)],
                                   cwd=self.root, stdout=stream, stderr=subprocess.STDOUT,
                                   creationflags=subprocess.CREATE_NO_WINDOW)
        self.processes.append(process)
        return process, receipt

    def wait_for(self, predicate, message):
        deadline = time.monotonic() + 4
        while not predicate():
            self.assertLess(time.monotonic(), deadline, message)
            time.sleep(0.01)

    def exit_receipt(self, process, directory):
        self.assertEqual(0, process.wait(timeout=4), (directory / "wrapper.log").read_bytes())
        self.assertFalse((directory / "exit.tmp").exists())
        result = read_json(directory / "exit.json")
        self.assertIsNone(result["error"])
        self.assertGreaterEqual(result["finished"], result["wrapper_started"])
        self.assertFalse(result["timed_out"])
        return result

    def process_handle(self, pid):
        handle = self.kernel.OpenProcess(0x100000, False, pid)
        self.assertTrue(handle, ctypes.get_last_error())
        self.handles.append(handle)
        return handle

    def assert_stopped_with_artifacts(self, directory, handle):
        self.assertEqual(0, self.kernel.WaitForSingleObject(handle, 1000), "Held process survived exit receipt")
        self.assertEqual(b"artifact saved before dependency hold", (directory / "preserved.txt").read_bytes())
        writes = (directory / "writes.bin").read_bytes()
        self.assertTrue(writes.startswith(b"first write\n"))
        time.sleep(0.05)
        self.assertEqual(writes, (directory / "writes.bin").read_bytes(), "Held tree still writes to retained tree")

    def test_direct_run_passes_stdin_to_real_subprocess_and_returns_success(self):
        request = self.request()
        log = self.root / "direct.log"
        with log.open("wb") as stream:
            result = run(request, stream)
        self.assertEqual(0, result["exit_code"])
        self.assertTrue(result["model_started"])
        self.assertIsNone(result["dependency_hold"])
        self.assertFalse(result["timed_out"])
        self.assertEqual(self.prompt_bytes, (self.root / "affected/prompt-received.bin").read_bytes())
        self.assertIn(b"PYTHON_SUBSTITUTE_READ_PROMPT", log.read_bytes())
        self.assertEqual(b"normal result kept", (self.root / "affected/preserved.txt").read_bytes())

    def test_direct_preexisting_hold_never_starts_substitute(self):
        reason = self.hold()
        request = self.request()
        with (self.root / "direct.log").open("wb") as stream:
            result = run(request, stream)
        self.assertFalse(result["model_started"])
        self.assertEqual(reason, result["dependency_hold"])
        self.assertNotEqual(0, result["exit_code"])
        self.assertFalse(result["timed_out"])
        self.assertFalse((self.root / "affected/parent.pid").exists())
        self.assertFalse((self.root / "affected/prompt-received.bin").exists())

    def test_wrapper_writes_successful_protocol_two_exit_receipt(self):
        request = self.request()
        process, receipt = self.wrapper(request)
        result = self.exit_receipt(process, receipt)
        self.assertEqual(0, result["exit_code"])
        self.assertTrue(result["model_started"])
        self.assertIsNone(result["dependency_hold"])
        self.assertEqual(request["worktree"], result["worktree"])
        self.assertEqual(request["base"], result["base"])
        self.assertEqual(self.prompt_bytes, (self.root / "affected/prompt-received.bin").read_bytes())
        self.assertIn(b"PYTHON_SUBSTITUTE_READ_PROMPT", (receipt / "events.jsonl").read_bytes())

    def test_wrapper_preexisting_hold_writes_nonstarted_exit_receipt(self):
        reason = self.hold()
        process, receipt = self.wrapper(self.request())
        result = self.exit_receipt(process, receipt)
        self.assertFalse(result["model_started"])
        self.assertEqual(reason, result["dependency_hold"])
        self.assertNotEqual(0, result["exit_code"])
        self.assertFalse((self.root / "affected/parent.pid").exists())
        self.assertEqual(b"", (receipt / "events.jsonl").read_bytes())

    def test_running_hold_stops_only_affected_tree_and_retains_artifacts_and_receipt(self):
        affected, receipt = self.wrapper(self.request(mode="wait"))
        independent, other_receipt = self.wrapper(self.request(task="T2", mode="wait"))
        self.wait_for(lambda: (self.root / "affected/ready").exists(), "Affected substitute did not start")
        self.wait_for(lambda: (self.root / "independent/ready").exists(), "Independent substitute did not start")
        affected_pid = int((self.root / "affected/parent.pid").read_text())
        handle = self.process_handle(affected_pid)
        reason = self.hold()
        result = self.exit_receipt(affected, receipt)
        self.assertTrue(result["model_started"])
        self.assertEqual(reason, result["dependency_hold"])
        self.assertNotEqual(0, result["exit_code"])
        self.assert_stopped_with_artifacts(self.root / "affected", handle)
        self.assertIsNone(independent.poll(), "Unrelated task was stopped by another task's hold")
        self.assertFalse((other_receipt / "exit.json").exists())
        previous = (self.root / "independent/writes.bin").stat().st_size
        self.wait_for(lambda: (self.root / "independent/writes.bin").stat().st_size > previous,
                      "Unheld independent substitute stopped writing")
        (self.root / "independent/release").touch()
        other = self.exit_receipt(independent, other_receipt)
        self.assertEqual(0, other["exit_code"])
        self.assertIsNone(other["dependency_hold"])
        self.assertTrue(other["model_started"])

    def test_windows_job_hold_drains_real_grandchild_after_parent_and_child_return(self):
        process, receipt = self.wrapper(self.request(mode="tree"))
        directory = self.root / "affected"
        self.wait_for(lambda: (directory / "ready").exists(), "Grandchild did not publish readiness")
        handle = self.process_handle(int((directory / "grandchild.pid").read_text()))
        self.wait_for(lambda: all(not alive(int((directory / (role + ".pid")).read_text()))
                                  for role in ("parent", "child")), "Parent/child did not return normally")
        self.assertIsNone(process.poll(), "Wrapper returned while its grandchild still writes")
        self.assertFalse((receipt / "exit.json").exists())
        reason = self.hold()
        result = self.exit_receipt(process, receipt)
        self.assertEqual(reason, result["dependency_hold"])
        self.assertTrue(result["model_started"])
        self.assertNotEqual(0, result["exit_code"], "Early parent success hid active dependency-held descendants")
        self.assert_stopped_with_artifacts(directory, handle)


if __name__ == "__main__":
    import unittest
    unittest.main()
