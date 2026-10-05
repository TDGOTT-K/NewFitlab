"""Bounded non-launch regression and exact source-proof subprocess call-site inventory."""
import ast
import hashlib
import json
from pathlib import Path
import subprocess
import sys
from unittest.mock import patch
import compiler_tools
import probe_output_check
import source_process
import source_environment
import source_probe
import supervisor_failure_check


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0, str(ROOT / "scripts"))


def save(path, value):
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def read(path):
    return json.loads(path.read_bytes())


def failure(action, expected):
    try:
        action()
    except expected:
        return
    raise AssertionError("Expected failure was accepted")


def supervisor_fixture(worker, cwd, log, timeout, *, environment=None, slot=None):
    assert worker[1] == str(HERE / "source_process.py") and timeout == int(worker[4]) + 10
    target = Path(worker[3])
    try:
        result = source_process.capture(worker[5:], cwd, target.parent, target.stem, save,
                                        environment=environment, timeout=int(worker[4]), receipt=target)
        exit_code = result.returncode
    except subprocess.TimeoutExpired:
        exit_code = 1
    log.write_bytes(b"mocked Job supervisor diagnostics")
    return {"exit_code": exit_code, "timed_out": False, "seconds": 0, "executable": worker[0]}


def main():
    output = Path(sys.argv[1]).resolve()
    assert output.is_relative_to(HERE / "investigation")
    output.mkdir(exist_ok=False)
    checks = []
    sys.argv = [str(HERE / "probe_output_check.py"), str(output / "native-mocks")]
    probe_output_check.main()
    checks.extend(read(output / "native-mocks/checks.json")["checks"])
    records = [{"Path": "N号引擎", "FileVersion": "版本", "AssemblyVersion": None}]
    valid = json.dumps(records, ensure_ascii=False).encode("utf-8")
    cases = [("utf8", valid, None), ("invalid-encoding", json.dumps(records, ensure_ascii=False).encode("gbk"),
             UnicodeDecodeError), ("invalid-json", b"{", json.JSONDecodeError)]
    for phase, data, expected in cases:
        result = subprocess.CompletedProcess(["mock"], 0, data, b"\xff\x00")
        with patch.object(source_process.subprocess, "run", return_value=result), \
                patch.object(compiler_tools.shutil, "which", return_value="mock-pwsh"):
            if expected:
                failure(lambda: compiler_tools.versions(output, phase, save), expected)
            else:
                _, value = compiler_tools.versions(output, phase, save)
                assert value == records
        receipt = read(output / ("compiler-tool-versions-" + phase + "-run.json"))
        assert receipt["exit_code"] == 0 and receipt["streams"]["stdout"]["sha256"] == hashlib.sha256(data).hexdigest()
        checks.append(phase + ": original collector output/exit preserved before strict JSON")
    with patch.object(source_process.subprocess, "run", side_effect=FileNotFoundError("mock launch failure")):
        failure(lambda: source_process.capture(["missing"], ROOT, output, "missing-tool", save), FileNotFoundError)
    missing = read(output / "missing-tool.json")
    assert missing["exit_code"] is None and not missing["streams"]["stdout"]["available"]
    checks.append("launch failure: unknown exit and unavailable streams retained honestly")
    original_argv = list(sys.argv)
    sys.argv = [str(HERE / "build_identity.py")]
    import build_identity
    sys.argv = original_argv
    build_identity.GENERATED = output
    with patch.object(source_process.subprocess, "run", return_value=subprocess.CompletedProcess(
            ["mock"], 0, b'{"Properties":{"Value":"utf8"}}', b"")):
        _, text = build_identity.command(Path("mock-dotnet"), "fixed.csproj", "-getProperty:Value")
        assert json.loads(text)["Properties"]["Value"] == "utf8"
    with patch.object(source_process.subprocess, "run", return_value=subprocess.CompletedProcess(
            ["mock"], 0, bytes(range(256)), b"")):
        _, raw = build_identity.command(Path("mock-dotnet"), "fixed.csproj", "-preprocess:fixture.xml")
        assert raw == bytes(range(256))
    checks.append("SDK query strict UTF8 JSON; unparsed preprocess output remains raw")
    from workboard import environment, processes, resources
    previous = environment.sdk_executable, environment.git, environment.execute, resources.git
    with source_environment.boundaries(ROOT, output / "delegated", save):
        with patch.object(source_process.subprocess, "run", return_value=subprocess.CompletedProcess(
                ["mock"], 0, b"10.0.401\r\n", b"")):
            _, version = environment.sdk_executable(ROOT)
            assert version == "10.0.401"
        with patch.object(source_process.subprocess, "run", return_value=subprocess.CompletedProcess(
                ["mock"], 0, "源.lock\n".encode("utf-8"), b"")):
            assert environment.git(ROOT, "ls-files") == "源.lock"
            assert resources.git(ROOT, "rev-parse", "--git-common-dir") == "源.lock"
        with patch.object(processes, "execute", side_effect=supervisor_fixture), \
                patch.object(source_process.subprocess, "run", return_value=subprocess.CompletedProcess(
                    ["mock"], 0, bytes(range(256)), b"\x81\xff")):
            restored = environment.execute(["mock-sdk", "restore"], ROOT, output / "restore.log", 180)
            assert restored["exit_code"] == 0 and restored["log_complete"]
            for label, argv in (("identity-child", ["mock-python", "build_identity.py", "round16"]),
                                ("runtime-child", ["mock-sdk", "Capture.dll", "--provenance"])):
                target = output / (label + ".json")
                source_probe.run(argv, target, {})
                receipt = read(target)
                assert receipt["argv"] == argv and receipt["streams"]["stdout"]["bytes"] == 256
    assert previous == (environment.sdk_executable, environment.git, environment.execute, resources.git)
    checks.append("delegated SDK/Git/restore and both proof children retain raw receipts; scoped adapters restored")
    for label, mocked in (("supervised-nonzero", subprocess.CompletedProcess(["mock"], 23, b"\xff", b"")),
                          ("supervised-timeout", subprocess.TimeoutExpired(["mock"], 180, b"\xff", None))):
        kwargs = {"side_effect": mocked} if isinstance(mocked, BaseException) else {"return_value": mocked}
        with patch.object(processes, "execute", side_effect=supervisor_fixture), \
                patch.object(source_process.subprocess, "run", **kwargs):
            target = output / (label + ".json")
            failure(lambda: source_probe.run(["mock-runtime"], target, {}), AssertionError)
        receipt = read(target)
        assert receipt["streams"]["stdout"]["sha256"] == hashlib.sha256(b"\xff").hexdigest()
        assert receipt["timed_out"] if label.endswith("timeout") else receipt["exit_code"] == 23
    checks.append("supervised original nonzero and partial timeout: exact target receipts retained then rejected")
    checks.extend(supervisor_failure_check.check(output / "supervisor-failures", ROOT, save))
    files = ["source_probe.py", "build_identity.py", "compiler_runtime.py", "compiler_tools.py",
             "compiler_tasks.py", "source_environment.py", "source_process.py"]
    inventory = []
    direct = []
    for name in files:
        path = HERE / name
        text = path.read_text(encoding="utf-8")
        assert len(text.splitlines()) <= 400 and all(len(line) <= 120 for line in text.splitlines())
        tree = ast.parse(text)
        calls = []
        for node in ast.walk(tree):
            if not isinstance(node, ast.Call):
                continue
            callee = ast.unparse(node.func)
            if callee in ("subprocess.run", "subprocess.check_output", "subprocess.Popen"):
                direct.append(name + ":" + str(node.lineno))
            if callee in ("capture", "supervised", "command", "probe", "prepare_environment"):
                calls.append({"callee": callee, "line": node.lineno})
        inventory.append({"path": str(path), "sha256": hashlib.sha256(path.read_bytes()).hexdigest(), "calls": calls})
    assert len(direct) == 1 and direct[0].startswith("source_process.py:")
    collector = (HERE / "compiler_tool_versions.ps1").read_text(encoding="utf-8")
    assert "UTF8Encoding]::new($false, $true)" in collector and "OpenStandardOutput()" in collector
    assert "OutputEncoding =" not in collector
    checks.append("exact flow AST: one binary subprocess.run; delegated bindings and explicit collector UTF8 emission")
    save(output / "call-sites.json", inventory)
    save(output / "checks.json", {"passed": True, "native_probes_launched": False, "build_executed": False,
        "source_proof_passed": False, "mocked_subprocesses_and_supervisor": True, "checks": checks,
        "direct_subprocess_sites": direct,
        "call_sites_sha256": hashlib.sha256((output / "call-sites.json").read_bytes()).hexdigest()})
    print(json.dumps({"checks": len(checks), "path": str(output / "checks.json"),
                      "sha256": hashlib.sha256((output / "checks.json").read_bytes()).hexdigest()}))


if __name__ == "__main__":
    main()
