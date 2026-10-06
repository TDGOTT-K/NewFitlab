"""Scope delegated environment subprocess receipts to T174 without editing shared tooling."""
from contextlib import contextmanager
import os
from pathlib import Path
import shutil
from source_process import capture, supervised


@contextmanager
def boundaries(root, directory, save):
    from workboard import environment, resources
    directory.mkdir(exist_ok=False)
    index = 0
    def command(argv, cwd, timeout=None):
        nonlocal index
        label = "environment-command-" + str(index).zfill(3)
        index += 1
        return capture(argv, cwd, directory, label, save, timeout=timeout)
    def sdk_executable(checkout):
        checkout = Path(checkout)
        expected = environment.read_json(checkout / "global.json")["sdk"]["version"]
        candidates = []
        if os.environ.get("NENGINE_DOTNET_ROOT"):
            candidates.append(Path(os.environ["NENGINE_DOTNET_ROOT"]) / "dotnet.exe")
        candidates += [checkout / ".tools/dotnet/dotnet.exe",
                       Path(os.environ.get("NENGINE_ORACLE_SOURCE", "D:/AI/GPT6/N号引擎-维护-0.201-r45"))
                       / ".tools/dotnet/dotnet.exe"]
        if shutil.which("dotnet"):
            candidates.append(Path(shutil.which("dotnet")))
        for executable in candidates:
            if executable.is_file():
                result = command([str(executable), "--version"], checkout, 20)
                if result.returncode == 0 and result.stdout.decode("ascii").strip() == expected:
                    return executable.resolve(), expected
        raise ValueError("Pinned SDK " + expected + " unavailable; set NENGINE_DOTNET_ROOT or bootstrap it")
    def git(checkout, *args):
        result = command(["git", "-C", str(checkout), *args], checkout)
        assert result.returncode == 0, "Delegated environment Git command failed"
        return result.stdout.decode("utf-8").strip()
    def execute(argv, checkout, log, timeout, *, environment=None, slot=None):
        return supervised(argv, checkout, log.with_suffix(".json"), save,
                          environment=environment, timeout=timeout, slot=slot)
    previous = environment.sdk_executable, environment.git, environment.execute, resources.git
    environment.sdk_executable, environment.git, environment.execute, resources.git = sdk_executable, git, execute, git
    try:
        yield
    finally:
        environment.sdk_executable, environment.git, environment.execute, resources.git = previous
