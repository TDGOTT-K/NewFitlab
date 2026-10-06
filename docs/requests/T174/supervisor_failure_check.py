"""Non-launch supervisor exception/absence/mismatch checks; keep actual bytes untouched."""
import hashlib
import json
from pathlib import Path
import subprocess
from unittest.mock import patch
import source_process


def check(directory, root, save):
    from workboard import processes
    directory.mkdir(exist_ok=False)
    checks = []
    argv = ["mock-sdk", "--provenance"]
    raw_log = bytes(range(256))
    def emitted(target, actual_argv=argv):
        with patch.object(source_process.subprocess, "run", return_value=subprocess.CompletedProcess(
                actual_argv, 23, b"\x81\x00\xff", b"")):
            source_process.capture(actual_argv, root, directory, target.stem, save, receipt=target)
        paths = [target] + [directory / (target.stem + suffix)
                            for suffix in (".log", ".stdout.bin", ".stderr.bin")]
        return {path: path.read_bytes() for path in paths}
    for log_present in (False, True):
        for target_present in (False, True):
            label = "raise-log" + str(int(log_present)) + "-target" + str(int(target_present))
            target = directory / (label + ".json")
            error = OSError("mock Job launch/wait/cleanup failure")
            error.__notes__ = ["mock tree cleanup diagnostic retained"]
            originals = {}
            def execute(worker, cwd, log, timeout, **kwargs):
                if log_present:
                    log.write_bytes(raw_log)
                if target_present:
                    originals.update(emitted(target))
                raise error
            with patch.object(processes, "execute", side_effect=execute):
                try:
                    source_process.supervised(argv, root, target, save)
                except OSError as caught:
                    assert caught is error and caught.__notes__ == error.__notes__
                else:
                    raise AssertionError("Runner exception accepted")
            receipt = json.loads(target.with_suffix(".supervisor.json").read_bytes())
            assert receipt["exit_code"] is None and receipt["timed_out"] is None
            assert receipt["error_type"] == "OSError" and receipt["error"] == str(error)
            assert receipt["error_notes"] == ["mock tree cleanup diagnostic retained"]
            assert receipt["diagnostic_log"]["available"] == log_present
            assert receipt["actual_receipt"]["available"] == target_present
            if log_present:
                assert receipt["diagnostic_log"]["sha256"] == hashlib.sha256(raw_log).hexdigest()
                assert receipt["diagnostic_log"]["bytes"] == 256
            else:
                assert receipt["diagnostic_log"]["path"] is None and receipt["diagnostic_log"]["sha256"] is None
            assert target.exists() == target_present
            assert all(path.read_bytes() == raw for path, raw in originals.items())
            checks.append(label + ": original error/cleanup notes and unknown status retained; target unchanged")
    for mode in ("missing-target", "exit-mismatch", "argv-mismatch"):
        target = directory / (mode + ".json")
        originals = {}
        def execute(worker, cwd, log, timeout, **kwargs):
            log.write_bytes(raw_log)
            if mode != "missing-target":
                actual_argv = ["different-command"] if mode == "argv-mismatch" else argv
                originals.update(emitted(target, actual_argv))
            return {"exit_code": 0, "timed_out": False, "seconds": 0, "executable": worker[0]}
        with patch.object(processes, "execute", side_effect=execute):
            try:
                source_process.supervised(argv, root, target, save)
            except AssertionError as error:
                assert {"missing-target": "unavailable", "exit-mismatch": "differ",
                        "argv-mismatch": "argv mismatch"}[mode] in str(error)
            else:
                raise AssertionError(mode + " accepted")
        receipt = json.loads(target.with_suffix(".supervisor.json").read_bytes())
        assert receipt["exit_code"] == 0 and receipt["timed_out"] is False
        assert receipt["diagnostic_log"]["sha256"] == hashlib.sha256(raw_log).hexdigest()
        assert all(path.read_bytes() == raw for path, raw in originals.items())
        assert target.exists() == (mode != "missing-target")
        checks.append(mode + ": reject after truthful supervisor receipt; actual files unchanged")
    target = directory / "receipt-write-failure.json"
    error = OSError("mock original runner failure")
    def unavailable_save(path, value):
        raise PermissionError("mock supervisor receipt unavailable")
    with patch.object(processes, "execute", side_effect=error):
        try:
            source_process.supervised(argv, root, target, unavailable_save)
        except OSError as caught:
            assert caught is error and "Failure receipt could not be saved" in error.__notes__[0]
        else:
            raise AssertionError("Original runner failure masked")
    assert not target.exists() and not target.with_suffix(".supervisor.json").exists()
    checks.append("receipt-write-failure: original error propagates with persistence failure note")
    save(directory / "checks.json", {"passed": True, "native_probes_launched": False,
        "mocked_execute_and_subprocess": True, "checks": checks})
    return checks
