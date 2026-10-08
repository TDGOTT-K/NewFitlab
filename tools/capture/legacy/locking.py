"""Build a reflection-only adapter and retain its genuine frozen duration API output."""
import json
from pathlib import Path
import subprocess


def build_adapter(dotnet, env, work):
    project = Path(__file__).resolve().parents[1] / "legacy-lock-times/legacy-lock-times.csproj"
    output = work / "lock-adapter"
    command = [str(dotnet), "build", str(project), "-c", "Release", "--artifacts-path", str(output),
               "-p:UseSharedCompilation=false", "-m:1"]
    result = subprocess.run(command, env=env, capture_output=True, text=True, encoding="utf-8", timeout=300)
    (work / "lock-adapter-build.log").write_text(result.stdout + result.stderr, encoding="utf-8")
    if result.returncode:
        raise RuntimeError(result.stdout + result.stderr)
    return output / "bin/legacy-lock-times/release/legacy-lock-times.dll"


def lock_times(adapter, cli, dotnet, env, directory, scan, category):
    result = subprocess.run([str(dotnet), str(adapter), str(cli.parent / "NEngine.Core.dll"),
                             repr(scan), str(category)], env=env, capture_output=True, text=True, timeout=60)
    if result.returncode:
        raise RuntimeError(result.stdout + result.stderr)
    raw = directory / "target-locking-duration.json"
    raw.write_text(result.stdout, encoding="utf-8")
    return json.loads(result.stdout)
