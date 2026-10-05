"""Resolve native Windows hosts without shell parsing or changing the user's global PATH."""
import os
import shutil
from pathlib import Path

from .resources import common_dir


def suite_environment(root, command, environment):
    value = dict(environment)
    if os.name == "nt" and Path(command[0]).stem.lower() == "pwsh":
        portable = common_dir(root).parent / ".tools/pwsh-portable"
        if (portable / "pwsh.exe").is_file():
            value["PATH"] = str(portable) + os.pathsep + value.get("PATH", os.environ.get("PATH", ""))
    return value


def worker_command(command):
    value = list(command)
    if os.name != "nt" or value[0] != "codex":
        return value
    found = shutil.which("codex")
    if found and Path(found).suffix.lower() == ".exe":
        value[0] = found
        return value
    # The desktop launcher is a .cmd shim selecting the newest installed native runtime.
    # Execute that binary directly: cmd quoting must not reinterpret config/model arguments.
    directory = Path(os.environ.get("LOCALAPPDATA", "")) / "OpenAI/Codex/bin"
    binaries = [p / "codex.exe" for p in directory.iterdir() if p.is_dir() and (p / "codex.exe").is_file()]
    if not binaries:
        raise FileNotFoundError("Native Codex runtime unavailable; install CLI or pass its executable path")
    value[0] = str(max(binaries, key=lambda p: p.parent.stat().st_mtime))
    return value
