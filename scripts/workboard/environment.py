"""Pinned SDK, repository-shared packages and checkout-local reference readiness."""
import os
import shutil
import subprocess
import time
import uuid
from pathlib import Path

from .model import git, read_json, write_json
from .processes import execute
from .reference_assets import digest, prepare_references
from .resources import ValidationSlot, common_dir


def sdk_executable(root):
    root = Path(root)
    expected = read_json(root / "global.json")["sdk"]["version"]
    candidates = []
    if os.environ.get("NENGINE_DOTNET_ROOT"):
        candidates.append(Path(os.environ["NENGINE_DOTNET_ROOT"]) / "dotnet.exe")
    candidates += [root / ".tools/dotnet/dotnet.exe",
                   Path(os.environ.get("NENGINE_ORACLE_SOURCE", "D:/AI/GPT6/N号引擎-维护-0.201-r45"))
                   / ".tools/dotnet/dotnet.exe"]
    if shutil.which("dotnet"):
        candidates.append(Path(shutil.which("dotnet")))
    for executable in candidates:
        if executable.is_file():
            result = subprocess.run([str(executable), "--version"], cwd=root, capture_output=True,
                                    text=True, timeout=20)
            if result.returncode == 0 and result.stdout.strip() == expected:
                return executable.resolve(), expected
    raise ValueError("Pinned SDK " + expected + " unavailable; set NENGINE_DOTNET_ROOT or bootstrap it")


def checkout_environment(root, sdk):
    root = Path(root).resolve()
    packages = common_dir(root).parent / ".tools/nuget-packages"
    return {"NENGINE_DOTNET_ROOT": str(sdk.parent), "DOTNET_ROOT": str(sdk.parent),
            "PATH": str(sdk.parent) + os.pathsep + os.environ.get("PATH", ""),
            "NUGET_PACKAGES": str(packages),
            "NUGET_HTTP_CACHE_PATH": str(root / ".tools/nuget-http"),
            "MSBUILDDISABLENODEREUSE": "1",
            "UseSharedCompilation": "false", "DOTNET_CLI_TELEMETRY_OPTOUT": "1"}


def stored_environment(root):
    if (Path(root) / ".tools/nuget-packages/.pruned-rebuild-required").exists():
        raise ValueError("Duplicate cache reclaimed; run board prepare to bind shared packages before reuse")
    path = Path(root) / ".tools/environment/current.json"
    if not path.is_file():
        return {}
    value = read_json(path)
    if value["root"] != str(Path(root).resolve()) or not value["passed"]:
        raise ValueError("Environment receipt belongs to a different checkout")
    # PATH belongs to the current process, not to the captured session.
    return checkout_environment(root, Path(value["sdk"]))


def check_prepared_references(root):
    path = Path(root) / ".tools/environment/current.json"
    if not path.is_file():
        return
    receipt = read_json(path)
    expected = receipt.get("references", {}).get("files")
    if expected is not None:
        actual = prepare_references(root, root, receipt["sdk_version"])
        if actual["files"] != expected:
            raise ValueError("Prepared reference seal changed; preserve the original receipt")


def source_checkout(root):
    root = Path(root).resolve()
    candidate = common_dir(root).parent
    return candidate if (candidate / "oracle/raw/ORACLE.json").is_file() else root


def project_path(root, project):
    relative = Path(project)
    path = (root / relative).resolve()
    if relative.is_absolute() or ".." in relative.parts or not path.is_relative_to(root):
        raise ValueError("Project must stay within the current checkout")
    if path.suffix not in (".slnx", ".sln", ".csproj") or not path.is_file():
        raise ValueError("Expected an existing solution or project")
    return path


def lock_identity(root):
    names = git(root, "ls-files", "--", "**/packages.lock.json", "packages.lock.json").splitlines()
    return {name: digest(root / name) for name in names}


def prepare_environment(source, root, profile, *, project=None, output=None):
    """No model call. Failures preserve the checkout, copied assets, command log and original receipts."""
    root, source = Path(root).resolve(), Path(source).resolve()
    run = Path(output) if output else root / ".tools/environment" / uuid.uuid4().hex
    run.mkdir(parents=True, exist_ok=False)
    receipt = {"root": str(root), "source": str(source), "passed": False, "started": time.time()}
    try:
        with ValidationSlot(root, "prepare", "light") as slot:
            check_prepared_references(root)
            sdk, version = sdk_executable(root)
            receipt.update(sdk=str(sdk), sdk_version=version)
            environment = checkout_environment(root, sdk)
            receipt["environment"] = {k: v for k, v in environment.items() if k != "PATH"}
            if profile.get("references"):
                receipt["references"] = prepare_references(source, root, version)
            destination = Path(environment["NUGET_PACKAGES"])
            destination.mkdir(parents=True, exist_ok=True)
            Path(environment["NUGET_HTTP_CACHE_PATH"]).mkdir(parents=True, exist_ok=True)
            target = project_path(root, project or profile.get("restore_project", "NEngine.slnx"))
            before = lock_identity(root)
            adjacent = target.parent / "packages.lock.json"
            if target.suffix == ".csproj" and not adjacent.is_file():
                raise ValueError("Project lock file missing; establish and review its locked dependencies first")
            if adjacent.is_file():
                before[adjacent.relative_to(root).as_posix()] = digest(adjacent)
            command = [str(sdk), "restore", str(target), "--locked-mode", "--force", "--no-cache",
                       "--disable-parallel", "-p:UseSharedCompilation=false"]
            receipt["command"] = command
            receipt["restore"] = execute(command, root, run / "restore.log", 180,
                                         environment=environment, slot=slot)
            after = {name: digest(root / name) for name in before}
            receipt["lock_files_unchanged"] = before == after
            receipt["lock_files"] = before
            if receipt["restore"]["exit_code"] != 0 or receipt["restore"]["timed_out"] or before != after:
                raise ValueError("Locked native restore failed or changed locks; inspect " + str(run / "restore.log"))
            if profile.get("references"):
                check = prepare_references(source, root, version)
                if check["files"] != receipt["references"]["files"]:
                    raise ValueError("Reference inputs changed during restore")
            receipt["passed"] = True
            marker = root / ".tools/nuget-packages/.pruned-rebuild-required"
            marker.unlink(missing_ok=True)
        receipt["finished"] = time.time()
        write_json(root / ".tools/environment/current.json", receipt)
    except BaseException as error:
        receipt["passed"] = False
        receipt["error"] = str(error)
        receipt["error_type"] = type(error).__name__
        receipt["cancelled"] = isinstance(error, KeyboardInterrupt)
        raise
    finally:
        receipt.setdefault("finished", time.time())
        write_json(run / "result.json", receipt)
    return receipt
