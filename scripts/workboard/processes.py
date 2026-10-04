"""One bounded, shell-free command; always preserve its output and terminate its tree on timeout."""
import os
import signal
import subprocess
import time


def execute(command, root, log, timeout, *, environment=None, slot=None):
    options = ({"creationflags": subprocess.CREATE_NO_WINDOW} if os.name == "nt"
               else {"start_new_session": True})
    started = time.monotonic()
    timed_out = False
    with log.open("wb") as stream:
        process = subprocess.Popen(command, cwd=root, stdout=stream, stderr=subprocess.STDOUT,
                                   env={**os.environ, **(environment or {})}, **options)
        try:
            if slot is not None:
                slot.child(process.pid)
            try:
                code = process.wait(timeout=timeout)
            except subprocess.TimeoutExpired:
                timed_out = True
                terminate(process)
                code = process.returncode
        except BaseException:
            terminate(process)
            raise
    return {"exit_code": code, "timed_out": timed_out, "seconds": round(time.monotonic() - started, 3)}


def terminate(process):
    if process.poll() is None:
        if os.name == "nt":
            subprocess.run(["taskkill", "/PID", str(process.pid), "/T", "/F"],
                           capture_output=True, timeout=30)
        else:
            os.killpg(process.pid, signal.SIGKILL)
        process.wait(timeout=30)
