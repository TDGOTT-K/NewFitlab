"""Protocol 2 worker lifetime: durable dependency holds stop only the affected process tree."""
import os
import signal
import sqlite3
import subprocess
import time
from pathlib import Path

from .executables import worker_command
from .model import write_json


def hold_reason(request):
    if request.get("workflow_protocol") != 2:
        return None
    database = Path(request["board_path"])
    with sqlite3.connect(database.as_uri() + "?mode=ro", uri=True, timeout=5) as db:
        row = db.execute("SELECT reason FROM work_holds WHERE task=? AND epoch=? LIMIT 1",
                         (request["task"], request["claim"]["epoch"])).fetchone()
    return row[0] if row else None


def run(request, log):
    started = time.time()
    environment = {**os.environ, **request.get("environment", {})}
    tree = None
    process = None
    held, timed_out, code = None, False, 1
    deadline = time.monotonic() + request["timeout_seconds"]
    try:
        held = hold_reason(request)
        if held:
            return {"exit_code": 1, "timed_out": False, "dependency_hold": held,
                    "model_started": False, "wrapper_started": started}
        command = worker_command(request["command"])
        write_json(Path(request["prompt"]).parent / "launch.json", {"command": command, "started": time.time(),
                   "task": request["task"], "claim": request["claim"]})
        if os.name == "nt":
            from .windows_job import WindowsJob
            tree = WindowsJob()
            tree.start(command, request["worktree"], log, environment, stdin_path=request["prompt"])
        else:
            with open(request["prompt"], "rb") as prompt:
                process = subprocess.Popen(command, cwd=request["worktree"], stdin=prompt,
                                           stdout=log, stderr=subprocess.STDOUT, env=environment,
                                           start_new_session=True)
        while True:
            held = hold_reason(request)
            timed_out = time.monotonic() >= deadline
            if held or timed_out:
                break
            try:
                code = tree.wait(1) if tree else process.wait(timeout=1)
                break
            except subprocess.TimeoutExpired:
                continue
        return {"exit_code": code, "timed_out": timed_out, "dependency_hold": held,
                "model_started": True, "wrapper_started": started}
    finally:
        if tree:
            try:
                tree.terminate()
            finally:
                tree.close()
        elif process and process.poll() is None:
            os.killpg(process.pid, signal.SIGKILL)
            process.wait(timeout=30)
