"""Disposable fixture for the post-failure FitBench evidence copy."""
import json
import os
from pathlib import Path
import subprocess
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]


class FitRetentionTests(unittest.TestCase):
    def test_fit_failure_retention_uses_only_the_current_run(self):
        script = r"""
        $ErrorActionPreference = 'Stop'
        if ($env:FIXTURE_SAMPLE -eq '1') {
          function Get-CimInstance {}
          function Start-Sleep { $null = New-Item "$env:NENGINE_DIAGNOSTICS_DIR/monitor-$PID.stop" }
          & ./tools/ci-monitor.ps1 -OutputDirectory $env:NENGINE_DIAGNOSTICS_DIR -ParentProcessId $PID
          return
        }
        . ./tools/ci-retain-fit.ps1
        function Invoke-CiStorageCheck {
          param($Stage, $StorageArguments)
          if ($Stage -ne 'retain-fit-performance' -or $StorageArguments -notcontains '--scratch-expected-bytes') {
            throw 'Missing copy storage admission.'
          }
          $global:LASTEXITCODE = [int]$env:FIXTURE_STORAGE_EXIT
        }
        Save-CiFitDiagnostics -OutputDirectory $env:NENGINE_DIAGNOSTICS_DIR -ScratchRoot $args[0]
        """
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            scratch = root / "scratch"
            durable = scratch / "engine/diagnostics/ci-ci/105-1"
            durable.mkdir(parents=True)
            runner = root / "runner"
            runner.mkdir()
            source = runner / "newfitlab-performance/105-1"
            retained = durable / ".retained-fit-performance"
            env = dict(os.environ, GITHUB_RUN_ID="105", GITHUB_RUN_ATTEMPT="1", GITHUB_JOB="ci",
                       RUNNER_TEMP=str(runner), NENGINE_CI_SCRATCH_ROOT=str(scratch),
                       NENGINE_CI_PERFORMANCE_DIR=str(source), NENGINE_DIAGNOSTICS_DIR=str(durable),
                       FIXTURE_STORAGE_EXIT="0", GITHUB_ACTIONS="true", NENGINE_CI_PATH_MODE="nonperformance")

            def collect(**settings):
                return subprocess.run(["pwsh", "-NoProfile", "-Command", "& { " + script + " }", str(scratch)],
                                      cwd=ROOT, env=dict(env, **settings), capture_output=True, encoding="utf-8")

            result = collect(FIXTURE_SAMPLE="1")
            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertTrue(list(durable.glob("host-*.json")))
            self.assertFalse(retained.exists())
            result = collect()
            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            empty = json.loads((retained / "inventory.json").read_text(encoding="utf-8"))
            self.assertEqual([], empty["files"])
            self.assertIn("performance directory", empty["missing"])
            retained.rename(durable / "missing-source-result")
            source.mkdir(parents=True)
            foreign = source.with_name("106-1")
            foreign.mkdir()
            prefix = "runtime-fit-performance-" + "a" * 32
            log = b"diagnostic=phase gate=fit scenario=first tick=1\n"
            files = {prefix + ".json": b"{}", prefix + "-812.nettrace": b"fit trace",
                     "benchmark-812.log": log, "benchmark-813.log": log}
            for name, contents in files.items():
                (source / name).write_bytes(contents)
            (source / ("runtime-fit-performance-" + "b" * 32 + "-812.nettrace")).write_bytes(b"foreign invocation")
            (source / "benchmark-899.log").write_bytes(b"diagnostic=phase gate=script scenario=warm tick=1")
            (foreign / (prefix + "-814.nettrace")).write_bytes(b"foreign run")
            for settings, message in (
                ({"NENGINE_CI_PERFORMANCE_DIR": str(foreign)}, "current run performance directory"),
                ({"NENGINE_DIAGNOSTICS_DIR": str(durable.parent)}, "current run diagnostics directory"),
                ({"FIXTURE_STORAGE_EXIT": "17"}, "Storage admission refused"),
            ):
                result = collect(**settings)
                self.assertNotEqual(0, result.returncode)
                self.assertIn(message, result.stderr)
                self.assertFalse(retained.exists())
            linked = source / (prefix + "-814.nettrace")
            os.link(foreign / (prefix + "-814.nettrace"), linked)
            result = collect()
            self.assertNotEqual(0, result.returncode)
            self.assertIn("refuses a linked", result.stderr)
            self.assertFalse(retained.exists())
            linked.unlink()
            result = collect()
            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertNotEqual(0, collect().returncode)
            source.rename(root / "expired-performance")
            inventory = json.loads((retained / "inventory.json").read_text(encoding="utf-8"))
            self.assertEqual({name: len(data) for name, data in files.items()},
                             {item["name"]: item["bytes"] for item in inventory["files"]})
            self.assertEqual(["fit-performance runtime trace for PID 813"], inventory["missing"])
            self.assertEqual(set(files) | {"inventory.json"}, {item.name for item in retained.iterdir()})
            for name, contents in files.items():
                self.assertEqual(contents, (retained / name).read_bytes())

if __name__ == "__main__":
    unittest.main()
