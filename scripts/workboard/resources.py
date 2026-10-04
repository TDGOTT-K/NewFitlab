"""Cross-process validation resources. OS locks arbitrate; receipts explain waits without model approval."""
import hashlib
import os
import time
import uuid
from contextlib import ExitStack, contextmanager
from pathlib import Path

from .model import git, read_json, write_json


def common_dir(root):
    path = Path(git(root, "rev-parse", "--git-common-dir"))
    return (path if path.is_absolute() else Path(root) / path).resolve()


def alive(pid):
    if not pid:
        return False
    if os.name == "nt":
        import ctypes
        kernel = ctypes.WinDLL("kernel32", use_last_error=True)
        kernel.OpenProcess.restype = ctypes.c_void_p
        kernel.OpenProcess.argtypes = [ctypes.c_ulong, ctypes.c_int, ctypes.c_ulong]
        kernel.CloseHandle.argtypes = [ctypes.c_void_p]
        handle = kernel.OpenProcess(0x1000, False, pid)
        if not handle:
            return ctypes.get_last_error() == 5  # Access denied is not proof of termination.
        try:
            code = ctypes.c_ulong()
            kernel.GetExitCodeProcess.argtypes = [ctypes.c_void_p, ctypes.POINTER(ctypes.c_ulong)]
            return not kernel.GetExitCodeProcess(handle, ctypes.byref(code)) or code.value == 259
        finally:
            kernel.CloseHandle(handle)
    try:
        os.kill(pid, 0)
        return True
    except ProcessLookupError:
        return False
    except PermissionError:
        return True


def tree_alive(value):
    if value.get("tree_cleanup_error_type"):
        return True  # Cleanup was not proved; retain the failure for explicit inspection/recovery.
    if value.get("job_name") and os.name == "nt":
        from .windows_job import job_active
        try:
            return job_active(value["job_name"])
        except OSError as error:
            value.update(tree_query_error=str(error), tree_query_error_type=type(error).__name__)
            return True  # Unable to query is blocked evidence, not proof of cleanup.
    return alive(value.get("child_pid"))


@contextmanager
def file_lock(path, deadline):
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("a+b") as stream:
        if path.stat().st_size == 0:
            stream.write(b"0")
            stream.flush()
        while True:
            stream.seek(0)
            try:
                if os.name == "nt":
                    import msvcrt
                    msvcrt.locking(stream.fileno(), msvcrt.LK_NBLCK, 1)
                else:
                    import fcntl
                    fcntl.flock(stream, fcntl.LOCK_EX | fcntl.LOCK_NB)
                break
            except OSError:
                if time.monotonic() >= deadline:
                    raise TimeoutError("Validation resource wait exceeded its budget: " + path.name)
                time.sleep(0.2)
        try:
            yield
        finally:
            stream.seek(0)
            if os.name == "nt":
                msvcrt.locking(stream.fileno(), msvcrt.LK_UNLCK, 1)
            else:
                fcntl.flock(stream, fcntl.LOCK_UN)


class ValidationSlot:
    def __init__(self, root, name, lane, wait_seconds=900):
        if lane not in ("light", "heavy") or not 0 <= wait_seconds <= 1800:
            raise ValueError("Invalid validation lane or wait budget")
        self.root = Path(root).resolve()
        self.directory = common_dir(root) / "validation"
        self.path = self.directory / "runs" / (uuid.uuid4().hex + ".json")
        checkout = hashlib.sha256(os.path.normcase(str(self.root)).encode()).hexdigest()[:20]
        self.keys = ["checkout-" + checkout] + (["heavy"] if lane == "heavy" else [])
        self.wait_seconds = wait_seconds
        self.stack = ExitStack()
        self.data = {"checkout": str(self.root), "name": name, "lane": lane, "pid": os.getpid(),
                     "child_pid": None, "state": "waiting", "requested": time.time(), "waiting_for": None}

    def save(self):
        write_json(self.path, self.data)

    def __enter__(self):
        deadline = time.monotonic() + self.wait_seconds
        try:
            for key in self.keys:
                self.data["waiting_for"] = key
                self.save()
                self.stack.enter_context(file_lock(self.directory / (key + ".lock"), deadline))
            # A force-killed supervisor may leave its child alive despite releasing the OS lock.
            for other in validation_activity(self.root):
                if (other["receipt"] == str(self.path) or other["state"] not in ("running", "orphan_running")
                        or not tree_alive(other)):
                    continue
                if other["checkout"] == str(self.root) or (other["lane"] == self.data["lane"] == "heavy"):
                    raise ValueError("Prior validation child still runs; inspect " + other["receipt"])
            self.data.update(state="running", waiting_for=None, acquired=time.time())
            self.save()
            return self
        except BaseException as error:
            self.data.update(state="not_started", finished=time.time(),
                             error=str(error), error_type=type(error).__name__)
            self.save()
            self.stack.close()
            raise

    def child(self, pid):
        self.data["child_pid"] = pid
        self.save()

    def tree(self, name):
        self.data["job_name"] = name
        self.save()

    def __exit__(self, kind, value, traceback):
        # If termination itself failed, retain running-child information for the next caller.
        self.data.update(state="finished" if not tree_alive(self.data) else "orphan_running",
                         finished=time.time(), error=None if kind is None else str(value))
        self.save()
        self.stack.close()


def validation_activity(root):
    rows = []
    for path in (common_dir(root) / "validation" / "runs").glob("*.json"):
        value = read_json(path)
        if value["state"] not in ("waiting", "running", "orphan_running"):
            continue
        if not alive(value["pid"]):
            value["state"] = "orphan_running" if tree_alive(value) else "interrupted"
        rows.append({**value, "receipt": str(path)})
    return sorted(rows, key=lambda x: x["requested"])
