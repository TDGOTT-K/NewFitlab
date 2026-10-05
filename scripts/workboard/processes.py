"""One bounded, shell-free command; always preserve its output and terminate its tree on timeout."""
import os
import signal
import subprocess
import sys
import time


def execute(command, root, log, timeout, *, environment=None, slot=None):
    if os.name == "nt":
        return execute_windows(command, root, log, timeout, environment=environment, slot=slot)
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


def execute_windows(command, root, log, timeout, *, environment=None, slot=None):
    from .windows_job import WindowsJob
    started = time.monotonic()
    timed_out = False
    tree = WindowsJob()
    try:
        with log.open("wb") as stream:
            if slot is not None:
                slot.tree(tree.name)
            tree.start(command, root, stream, {**os.environ, **(environment or {})})
            if slot is not None:
                slot.child(tree.pid)
            try:
                code = tree.wait(timeout)
            except subprocess.TimeoutExpired:
                timed_out = True
                tree.terminate()
                code = 1
    except BaseException as error:
        try:
            tree.terminate()
        except BaseException as cleanup:
            cleanup_failure(slot, error, cleanup)
        raise
    finally:
        original = sys.exc_info()[1]
        try:
            tree.close()
        except BaseException as cleanup:
            cleanup_failure(slot, original, cleanup)
            if original is None:
                raise
    return {"exit_code": code, "timed_out": timed_out, "seconds": round(time.monotonic() - started, 3),
            "executable": tree.executable}


def cleanup_failure(slot, original, cleanup):
    if slot is not None:
        slot.data.update(tree_cleanup_error=str(cleanup), tree_cleanup_error_type=type(cleanup).__name__)
        slot.save()
    if original is not None:
        note = "Process-tree cleanup failed: " + type(cleanup).__name__ + ": " + str(cleanup)
        original.__notes__ = getattr(original, "__notes__", []) + [note]


def terminate(process):
    if process.poll() is None:
        if os.name == "nt":
            subprocess.run(["taskkill", "/PID", str(process.pid), "/T", "/F"],
                           capture_output=True, timeout=30)
        else:
            os.killpg(process.pid, signal.SIGKILL)
        process.wait(timeout=30)
