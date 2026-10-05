"""T174 binary subprocess receipts before decoding, parsing or result assertions."""
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import time


def outputs(directory, label, stdout, stderr):
    streams = {}
    for name, data in (("stdout", stdout), ("stderr", stderr)):
        if data is None:
            streams[name] = {"available": False, "path": None, "bytes": None, "sha256": None}
            continue
        assert isinstance(data, bytes), "Original binary subprocess output required"
        path = directory / (label + "." + name + ".bin")
        assert not path.exists(), "Subprocess output must not be overwritten"
        path.write_bytes(data)
        streams[name] = {"available": True, "path": str(path), "bytes": len(data),
                         "sha256": hashlib.sha256(data).hexdigest()}
    log = directory / (label + ".log")
    assert not log.exists(), "Subprocess log must not be overwritten"
    log.write_bytes(b"".join(data for data in (stdout, stderr) if data is not None))
    return {"streams": streams, "log_encoding": None, "log_stream_order": ["stdout", "stderr"],
            "log_complete": all(stream["available"] for stream in streams.values())}


def capture(argv, cwd, directory, label, save, *, environment=None, timeout=None, receipt=None):
    receipt = receipt or directory / (label + ".json")
    targets = [receipt] + [directory / (label + suffix) for suffix in (".log", ".stdout.bin", ".stderr.bin")]
    assert not any(path.exists() for path in targets), "Subprocess receipt/output must not be overwritten"
    started = time.monotonic()
    try:
        result = subprocess.run(argv, cwd=cwd, env=environment, capture_output=True, timeout=timeout)
    except subprocess.TimeoutExpired as error:
        output = outputs(directory, label, error.stdout, error.stderr)
        save(receipt, {"argv": argv, "exit_code": None, "timed_out": True, **output,
                       "seconds": round(time.monotonic() - started, 3), "acceptance_evidence": False})
        raise
    except OSError as error:
        output = outputs(directory, label, None, None)
        save(receipt, {"argv": argv, "exit_code": None, "timed_out": False, **output,
                       "error_type": type(error).__name__, "error": str(error),
                       "seconds": round(time.monotonic() - started, 3), "acceptance_evidence": False})
        raise
    output = outputs(directory, label, result.stdout, result.stderr)
    save(receipt, {"argv": argv, "exit_code": result.returncode, "timed_out": False, **output,
                   "seconds": round(time.monotonic() - started, 3), "acceptance_evidence": False})
    assert output["log_complete"], "Subprocess completed without captured stdout/stderr"
    return result


def supervised(argv, cwd, target, save, *, environment=None, timeout=180, slot=None):
    """Keep the existing Job owner; its child records the actual command's distinct streams."""
    from workboard.processes import execute
    worker = [sys.executable, str(Path(__file__).resolve()), str(cwd), str(target), str(timeout), *argv]
    log = target.with_suffix(".supervisor.log")
    supervisor_receipt = target.with_suffix(".supervisor.json")
    assert not log.exists() and not supervisor_receipt.exists() and not target.exists()
    result = execute(worker, cwd, log, timeout + 10, environment=environment, slot=slot)
    data = log.read_bytes()
    supervision = {"argv": worker, **result, "acceptance_evidence": False,
                   "diagnostic_log": {"path": str(log), "bytes": len(data),
                                      "sha256": hashlib.sha256(data).hexdigest(), "streams_separated": False}}
    save(supervisor_receipt, supervision)
    if not target.exists():
        raise AssertionError("Actual command receipt unavailable; inspect " + str(supervisor_receipt))
    actual = json.loads(target.read_bytes().decode("utf-8"))
    assert actual["argv"] == argv, "Supervised command receipt argv mismatch"
    if result["timed_out"] or (result["exit_code"] != actual["exit_code"] and not actual["timed_out"]):
        raise AssertionError("Supervisor and actual command differ; inspect " + str(supervisor_receipt))
    return actual


def main():
    cwd, target, timeout = Path(sys.argv[1]), Path(sys.argv[2]), int(sys.argv[3])
    assert target.resolve().is_relative_to(Path(__file__).resolve().parent)
    def save(path, value):
        path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    result = capture(sys.argv[4:], cwd, target.parent, target.stem, save, timeout=timeout, receipt=target)
    sys.exit(result.returncode)


if __name__ == "__main__":
    main()
