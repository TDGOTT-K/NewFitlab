"""Non-launch binary probe regression checks; mocked subprocesses never execute tools."""
import hashlib
import json
from pathlib import Path
import subprocess
import sys
from unittest.mock import patch
import compiler_runtime as runtime
import source_process


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]


def save(path, value):
    path.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")


def main():
    output = Path(sys.argv[1]).resolve()
    assert output.is_relative_to(HERE / "investigation")
    output.mkdir(exist_ok=False)
    checks = []
    cases = [("localized", "编译器帮助".encode("gbk") + bytes(range(256)), b"\xff\x00\xfe"),
             ("empty", b"", b"")]
    for label, stdout, stderr in cases:
        result = subprocess.CompletedProcess(["mock"], 0, stdout, stderr)
        def native_fixture(*args, **kwargs):
            Path(kwargs["env"]["DOTNET_HOST_TRACEFILE"]).write_bytes(b"synthetic mocked selection fixture")
            return result
        with patch.object(source_process.subprocess, "run", side_effect=native_fixture) as run:
            with patch.object(runtime, "selection", return_value={"fixture": True}):
                runtime.probe(["mock"], output, label, {}, ROOT, save)
        assert run.call_args.kwargs.get("text") is None and "encoding" not in run.call_args.kwargs
        receipt = json.loads((output / (label + ".json")).read_bytes())
        assert receipt["exit_code"] == 0 and receipt["log_complete"]
        for stream, raw in (("stdout", stdout), ("stderr", stderr)):
            record = receipt["streams"][stream]
            assert Path(record["path"]).read_bytes() == raw
            assert record["sha256"] == hashlib.sha256(raw).hexdigest() and record["bytes"] == len(raw)
        assert (output / (label + ".log")).read_bytes() == stdout + stderr
        checks.append(label + ": exact streams/hash/exit retained")
    cases = [("nonzero", subprocess.CompletedProcess(["mock"], 23, b"\x81", b"\xff"), AssertionError),
             ("timeout", subprocess.TimeoutExpired(["mock"], 30, output=b"\x81\x00", stderr=None),
              subprocess.TimeoutExpired),
             ("lost-output", subprocess.CompletedProcess(["mock"], 0, None, b""), AssertionError)]
    for label, result, expected in cases:
        kwargs = {"side_effect": result} if isinstance(result, BaseException) else {"return_value": result}
        with patch.object(source_process.subprocess, "run", **kwargs), patch.object(runtime, "selection") as selected:
            try:
                runtime.probe(["mock"], output, label, {}, ROOT, save)
            except expected:
                pass
            else:
                raise AssertionError(label + " accepted")
            selected.assert_not_called()
        receipt = json.loads((output / (label + ".json")).read_bytes())
        if label == "nonzero":
            assert receipt["exit_code"] == 23 and receipt["streams"]["stdout"]["bytes"] == 1
        elif label == "timeout":
            assert receipt["exit_code"] is None and receipt["timed_out"]
            assert not receipt["streams"]["stderr"]["available"]
            assert receipt["streams"]["stderr"]["sha256"] is None
            assert receipt["streams"]["stdout"]["sha256"] == hashlib.sha256(b"\x81\x00").hexdigest()
        else:
            assert receipt["exit_code"] == 0 and not receipt["log_complete"]
            assert receipt["streams"]["stdout"]["path"] is None
        checks.append(label + ": rejects before selection; truthful receipt retained")
    def missing_selection(*args, **kwargs):
        Path(kwargs["env"]["DOTNET_HOST_TRACEFILE"]).write_bytes(b"no native selection fields")
        return subprocess.CompletedProcess(["mock"], 0, b"\xff", b"")
    with patch.object(source_process.subprocess, "run", side_effect=missing_selection):
        try:
            runtime.probe(["mock"], output, "missing-selection", {}, ROOT, save)
        except AssertionError as error:
            assert "Missing/ambiguous native host selection" in str(error)
        else:
            raise AssertionError("missing selection accepted")
    receipt = json.loads((output / "missing-selection.json").read_bytes())
    assert receipt["exit_code"] == 0 and receipt["log_complete"]
    assert receipt["streams"]["stdout"]["sha256"] == hashlib.sha256(b"\xff").hexdigest()
    checks.append("missing actual native selection: strict rejection after raw output/exit receipt")
    try:
        runtime.probe_output(output, "localized", b"x", b"y")
    except AssertionError:
        pass
    else:
        raise AssertionError("prior probe bytes overwritten")
    checks.append("existing output overwrite: strict rejection")
    actual = []
    dotnet_root = Path("D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet")
    for label in ("native-cli", "native-msbuild", "native-csc-0"):
        path = HERE / "generated/round14" / (label + "-host.log")
        data = path.read_bytes()
        actual.append({"path": str(path), "sha256": hashlib.sha256(data).hexdigest(),
                       "selection": runtime.selection(data.decode("utf-8-sig"), dotnet_root)})
    assert all(item["selection"] == actual[0]["selection"] for item in actual)
    save(output / "checks.json", {"passed": True, "checks": checks, "native_probes_launched": False,
        "build_executed": False, "source_proof_passed": False, "mock_stream_cases": True,
        "historical_round14_native_trace_read_only": actual})
    print(json.dumps({"checks": len(checks), "path": str(output / "checks.json"),
                      "sha256": hashlib.sha256((output / "checks.json").read_bytes()).hexdigest()}))


if __name__ == "__main__":
    main()
