"""Windows validation lifetime: atomic job-list startup and completion-port tree drain."""
import ctypes as c
import msvcrt
import os
import shutil
import subprocess
import time
import uuid
from ctypes import wintypes as w


kernel = c.WinDLL("kernel32", use_last_error=True)
SIZE = c.c_size_t


def api(name, args, result=w.BOOL):
    function = getattr(kernel, name)
    function.argtypes, function.restype = args, result
    return function


close = api("CloseHandle", [w.HANDLE])
create_job = api("CreateJobObjectW", [c.c_void_p, w.LPCWSTR], w.HANDLE)
open_job = api("OpenJobObjectW", [w.DWORD, w.BOOL, w.LPCWSTR], w.HANDLE)
set_job = api("SetInformationJobObject", [w.HANDLE, c.c_int, c.c_void_p, w.DWORD])
query_job = api("QueryInformationJobObject", [w.HANDLE, c.c_int, c.c_void_p, w.DWORD, c.c_void_p])
terminate_job = api("TerminateJobObject", [w.HANDLE, w.UINT])
create_port = api("CreateIoCompletionPort", [w.HANDLE, w.HANDLE, SIZE, w.DWORD], w.HANDLE)
get_event = api("GetQueuedCompletionStatus", [w.HANDLE, c.POINTER(w.DWORD), c.POINTER(SIZE),
                                            c.POINTER(c.c_void_p), w.DWORD])
init_attributes = api("InitializeProcThreadAttributeList", [c.c_void_p, w.DWORD, w.DWORD, c.POINTER(SIZE)])
update_attribute = api("UpdateProcThreadAttribute", [c.c_void_p, w.DWORD, SIZE, c.c_void_p,
                                                   SIZE, c.c_void_p, c.c_void_p])
delete_attributes = api("DeleteProcThreadAttributeList", [c.c_void_p], None)
duplicate = api("DuplicateHandle", [w.HANDLE, w.HANDLE, w.HANDLE, c.POINTER(w.HANDLE),
                                   w.DWORD, w.BOOL, w.DWORD])
current_process = api("GetCurrentProcess", [], w.HANDLE)
exit_code = api("GetExitCodeProcess", [w.HANDLE, c.POINTER(w.DWORD)])


class BasicLimits(c.Structure):
    _fields_ = [("process_time", c.c_int64), ("job_time", c.c_int64), ("flags", w.DWORD),
                ("min_working_set", SIZE), ("max_working_set", SIZE), ("active_limit", w.DWORD),
                ("affinity", SIZE), ("priority", w.DWORD), ("scheduling", w.DWORD)]


class ExtendedLimits(c.Structure):
    _fields_ = [("basic", BasicLimits), ("io", c.c_uint64 * 6), ("process_memory", SIZE),
                ("job_memory", SIZE), ("peak_process_memory", SIZE), ("peak_job_memory", SIZE)]


class Accounting(c.Structure):
    _fields_ = [("times", c.c_int64 * 4), ("faults", w.DWORD), ("total", w.DWORD),
                ("active", w.DWORD), ("terminated", w.DWORD)]


class PortAssociation(c.Structure):
    _fields_ = [("key", c.c_void_p), ("port", w.HANDLE)]


class Startup(c.Structure):
    _fields_ = [("cb", w.DWORD), ("reserved", w.LPWSTR), ("desktop", w.LPWSTR), ("title", w.LPWSTR),
                ("x", w.DWORD), ("y", w.DWORD), ("width", w.DWORD), ("height", w.DWORD),
                ("chars_x", w.DWORD), ("chars_y", w.DWORD), ("fill", w.DWORD), ("flags", w.DWORD),
                ("show", w.WORD), ("reserved_size", w.WORD), ("reserved_bytes", c.c_void_p),
                ("stdin", w.HANDLE), ("stdout", w.HANDLE), ("stderr", w.HANDLE)]


class StartupEx(c.Structure):
    _fields_ = [("startup", Startup), ("attributes", c.c_void_p)]


class ProcessInfo(c.Structure):
    _fields_ = [("process", w.HANDLE), ("thread", w.HANDLE), ("pid", w.DWORD), ("tid", w.DWORD)]


create_process = api("CreateProcessW", [w.LPCWSTR, w.LPWSTR, c.c_void_p, c.c_void_p, w.BOOL,
                                      w.DWORD, c.c_void_p, w.LPCWSTR, c.POINTER(StartupEx),
                                      c.POINTER(ProcessInfo)])


def checked(value):
    if not value:
        raise c.WinError(c.get_last_error())
    return value


def job_active(name):
    """Unknown/access denied must block, never be interpreted as an empty tree."""
    handle = open_job(4, False, name)  # JOB_OBJECT_QUERY
    if not handle:
        if c.get_last_error() == 2:
            return False
        raise c.WinError(c.get_last_error())
    try:
        data = Accounting()
        checked(query_job(handle, 1, c.byref(data), c.sizeof(data), None))
        return data.active != 0
    finally:
        close(handle)


class WindowsJob:
    def __init__(self):
        self.name = "Local\\NewFitlab-validation-" + uuid.uuid4().hex
        self.job = checked(create_job(None, self.name))
        self.port = None
        self.process = None
        self.started = False
        try:
            limits = ExtendedLimits()
            limits.basic.flags = 0x2000  # KILL_ON_JOB_CLOSE; no breakaway permission.
            checked(set_job(self.job, 9, c.byref(limits), c.sizeof(limits)))
            self.port = checked(create_port(w.HANDLE(-1), None, 0, 1))
            association = PortAssociation(1, self.port)
            checked(set_job(self.job, 7, c.byref(association), c.sizeof(association)))
        except BaseException:
            self.close()
            raise

    def start(self, command, root, stream, environment, *, stdin_path=None):
        # The job and inherited stdio handles are installed by CreateProcess itself. There is no
        # unbound/suspended child that can survive a supervisor death between launch and assignment.
        size = SIZE()
        init_attributes(None, 2, 0, c.byref(size))
        attributes = c.create_string_buffer(size.value)
        checked(init_attributes(attributes, 2, 0, c.byref(size)))
        handles = []
        try:
            jobs = (w.HANDLE * 1)(self.job)
            checked(update_attribute(attributes, 0, 0x2000D, jobs, c.sizeof(jobs), None, None))
            with open(stdin_path or os.devnull, "rb") as stdin:
                for stream_handle in (msvcrt.get_osfhandle(stdin.fileno()),
                                      msvcrt.get_osfhandle(stream.fileno())):
                    handle = w.HANDLE()
                    checked(duplicate(current_process(), stream_handle, current_process(),
                                      c.byref(handle), 0, True, 2))
                    handles.append(handle.value)
                inherited = (w.HANDLE * len(handles))(*handles)
                checked(update_attribute(attributes, 0, 0x20002, inherited,
                                         c.sizeof(inherited), None, None))
                startup = StartupEx()
                startup.startup.cb = c.sizeof(startup)
                startup.startup.flags = 0x100  # STARTF_USESTDHANDLES
                startup.startup.stdin = handles[0]
                startup.startup.stdout = startup.startup.stderr = handles[1]
                startup.attributes = c.cast(attributes, c.c_void_p)
                info = ProcessInfo()
                block = "\0".join(k + "=" + v for k, v in sorted(environment.items())) + "\0\0"
                env = c.create_unicode_buffer(block)
                command = [str(arg) for arg in command]
                self.executable = shutil.which(command[0], path=environment.get("PATH")) or command[0]
                command[0] = self.executable
                argv = c.create_unicode_buffer(subprocess.list2cmdline(command))
                try:
                    checked(create_process(None, argv, None, None, True, 0x80000 | 0x400 | 0x8000000,
                                           env, str(root), c.byref(startup), c.byref(info)))
                finally:
                    # Also capture a successful native launch if Python cancellation arrives on return.
                    if info.process:
                        self.process, self.pid, self.started = info.process, info.pid, True
                        close(info.thread)
        finally:
            delete_attributes(attributes)
            for handle in handles:
                close(handle)

    def wait(self, timeout):
        deadline = time.monotonic() + timeout
        while True:
            message, key, pointer = w.DWORD(), SIZE(), c.c_void_p()
            remaining = max(0, deadline - time.monotonic())
            if not get_event(self.port, c.byref(message), c.byref(key), c.byref(pointer),
                             min(100, int(remaining * 1000))):
                if c.get_last_error() == 258:
                    if time.monotonic() >= deadline:
                        raise subprocess.TimeoutExpired("validation process tree", timeout)
                    continue  # Allow Python cancellation between event waits; never infer tree exit.
                raise c.WinError(c.get_last_error())
            if message.value == 4:  # JOB_OBJECT_MSG_ACTIVE_PROCESS_ZERO
                code = w.DWORD()
                checked(exit_code(self.process, c.byref(code)))
                return code.value

    def terminate(self):
        if self.started:
            checked(terminate_job(self.job, 1))
            # Check actual active count as the zero notification may already have been consumed.
            if job_active(self.name):
                self.wait(30)

    def close(self):
        for name in ("job", "port", "process"):
            handle = getattr(self, name, None)
            if handle:
                checked(close(handle))
                setattr(self, name, None)
