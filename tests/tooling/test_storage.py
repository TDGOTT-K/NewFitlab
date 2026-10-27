"""Capacity policy and retained, mandatory TRX evidence checks without exhausting a real volume."""
import contextlib
import io
from pathlib import Path
import subprocess
import sys
import tempfile
from types import SimpleNamespace
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import check_storage as storage
import check_trx as trx


class StorageTests(unittest.TestCase):
    def test_scratch_vanishing_entries_and_pending_directories(self):
        for at_stat in (True, False):
            with self.subTest(at_stat=at_stat), patch.object(storage.os, "scandir") as scan, \
                    patch.object(storage.shutil, "disk_usage") as usage, contextlib.redirect_stdout(io.StringIO()):
                usage.return_value.free = storage.SCRATCH_FREE
                stat = unittest.mock.Mock(side_effect=FileNotFoundError() if at_stat else lambda **_: ROOT.stat())
                entry = SimpleNamespace(path=ROOT, is_symlink=lambda: False, is_dir=lambda **_: True, stat=stat)
                scan.return_value.__enter__.return_value = [entry]
                if not at_stat: scan.side_effect = [scan.return_value, FileNotFoundError()]
                storage.scratch_snapshot(ROOT, 0)
                self.assertEqual((1, 1 if at_stat else 2), (stat.call_count, scan.call_count))

    def test_ci_workspace_retains_three_gib_without_diagnostics_on_its_volume(self):
        with tempfile.TemporaryDirectory() as root, patch.object(storage.shutil, "disk_usage") as usage:
            usage.return_value.free = 3 * storage.GIB - 1
            self.assertEqual(storage.GIB, storage.storage_snapshot([("workspace", root)])[0]["required"])
            volume = storage.storage_snapshot([("workspace", root)], ci_workspace=True)[0]
            self.assertEqual(3 * storage.GIB, volume["required"])
            self.assertLess(volume["free"], volume["required"])

    def test_scratch_exact_limits_io_and_missing_never_fall_back(self):
        with tempfile.TemporaryDirectory() as root, patch.object(storage.shutil, "disk_usage") as usage:
            Path(root, "retained").write_bytes(b"123")
            usage.return_value.free = storage.SCRATCH_FREE
            with contextlib.redirect_stdout(io.StringIO()):
                storage.scratch_snapshot(root, storage.SCRATCH_LIMIT - 3)
                for expected, free in ((storage.SCRATCH_LIMIT - 2, storage.SCRATCH_FREE),
                                       (0, storage.SCRATCH_FREE - 1), (-1, storage.SCRATCH_FREE)):
                    usage.return_value.free = free
                    with self.assertRaises(OSError):
                        storage.scratch_snapshot(root, expected)
                with patch.object(storage.os, "scandir", side_effect=OSError("E I/O")):
                    with self.assertRaisesRegex(OSError, "E I/O"):
                        storage.scratch_snapshot(root, 0)
                with self.assertRaises(OSError):
                    storage.scratch_snapshot(Path(root, "missing"), 0)
            self.assertEqual(b"123", Path(root, "retained").read_bytes())
            self.assertFalse(Path(root, "missing").exists())

    def test_scratch_reparse_entry_rejected_without_traversal(self):
        with tempfile.TemporaryDirectory() as root, patch.object(storage.os, "scandir") as scan:
            entry = SimpleNamespace(path="synthetic-junction", is_symlink=lambda: False,
                                    stat=lambda **_: SimpleNamespace(st_file_attributes=0x400))
            scan.return_value.__enter__.return_value = [entry]
            with self.assertRaisesRegex(OSError, "reparse point"):
                storage.scratch_snapshot(root, 0)

    def test_performance_paths_child_inheritance_and_ne_failure_restoration(self):
        script = r"""
        $ErrorActionPreference='Stop'
        . ./tools/ci-output-paths.ps1
        $originalTemp=$env:TEMP; $originalTmp=$env:TMP
        $env:NENGINE_CI_SCRATCH_ROOT=$args[0]
        $env:NENGINE_CI_ORIGINAL_TEMP=Join-Path $args[0] 'original-temp'
        $env:NENGINE_CI_ORIGINAL_TMP=Join-Path $args[0] 'original-tmp'
        $env:NENGINE_CI_PERFORMANCE_DIR=Join-Path $args[0] 'original-performance'
        $env:NENGINE_DIAGNOSTICS_DIR=Join-Path $args[0] 'nonperformance'
        Set-CiPerformancePaths
        $child=& pwsh -NoProfile -Command `
          '[ordered]@{temp=$env:TEMP;tmp=$env:TMP;diag=$env:NENGINE_DIAGNOSTICS_DIR}|ConvertTo-Json -Compress'
        if ($LASTEXITCODE) { throw 'Child failed.' }
        $paths=$child | ConvertFrom-Json
        if ($paths.temp -ne $env:NENGINE_CI_ORIGINAL_TEMP -or $paths.tmp -ne $env:NENGINE_CI_ORIGINAL_TMP -or
            $paths.diag -ne $env:NENGINE_CI_PERFORMANCE_DIR) { throw 'Performance child inheritance changed.' }
        $env:TEMP=$originalTemp; $env:TMP=$originalTmp
        $env:NENGINE_DIAGNOSTICS_DIR=Join-Path $args[0] 'nonperformance'
        $env:NENGINE_CI_PATH_MODE=$null
        $env:NENGINE_DOTNET_ROOT=$args[0]
        function python { $global:LASTEXITCODE=1 }
        try { & ./ne.ps1 bench; throw 'Unexpected admission.' } catch {
          if ($_.ToString() -notlike '*Storage preflight failed at preflight*') { throw }
        }
        if ($env:TEMP -ne $originalTemp -or $env:TMP -ne $originalTmp -or $env:NENGINE_CI_PATH_MODE -or
            $env:NENGINE_DIAGNOSTICS_DIR -ne (Join-Path $args[0] 'nonperformance')) {
          throw 'Caller paths were not restored on failure.'
        }
        if (Test-Path -LiteralPath $env:NENGINE_CI_PERFORMANCE_DIR) { throw 'Failed gate wrote diagnostics.' }
        """
        with tempfile.TemporaryDirectory() as root:
            Path(root, "dotnet.exe").touch()
            result = subprocess.run(["pwsh", "-NoProfile", "-Command", "& {" + script + "}", root],
                                    cwd=ROOT, capture_output=True, text=True, check=False)
            self.assertEqual(0, result.returncode, result.stderr)

    def test_launch_chain_keeps_gates_and_switches_before_first_measurement(self):
        launcher = (ROOT / "ne.ps1").read_text(encoding="utf-8-sig")
        transition = launcher.index("Assert-RunStorage 'before-performance-paths'")
        self.assertLess(launcher.index('Assert-RunStorage "after-test:$project"'), transition)
        self.assertLess(transition, launcher.index("Invoke-RuntimeDiagnostics 'static-load'"))
        for gate in ("& $PSCommandPath bench", "& $PSCommandPath script-bench", "--blame-crash",
                     "--blame-crash-dump-type", "tools/check_trx.py $Results"):
            self.assertIn(gate, launcher)
        workflow = (ROOT / ".github/workflows/ci.yml").read_text(encoding="utf-8")
        self.assertNotIn('$env:NENGINE_DIAGNOSTICS_DIR="$env:RUNNER_TEMP', workflow)
        for output in ("$env:NENGINE_DIAGNOSTICS_DIR/tests", "$env:NENGINE_DIAGNOSTICS_DIR/check-head.json",
                       "$env:NENGINE_DIAGNOSTICS_DIR/check-base.json", "${{ env.NENGINE_CI_PERFORMANCE_DIR }}/"):
            self.assertIn(output, workflow)
        uploads = [step for step in workflow.split("      - ") if "uses: actions/upload-artifact@v4" in step]
        self.assertEqual(2, len(uploads))
        for upload, variable in zip(uploads, ("NENGINE_DIAGNOSTICS_DIR", "NENGINE_CI_PERFORMANCE_DIR")):
            self.assertIn("path: ${{ env." + variable + " }}/", upload)

    def test_standalone_runtime_diagnostics_loads_scratch_guard_and_fails_closed(self):
        script = r"""
        $ErrorActionPreference='Stop'
        . ./tools/runtime-diagnostics.ps1
        $env:NENGINE_CI_SCRATCH_ROOT=$args[0]
        $env:NENGINE_DIAGNOSTICS_DIR=Join-Path $args[0] 'rejected-diagnostics'
        $env:NENGINE_BENCHMARK_DIAGNOSTICS='1'
        function python { $global:LASTEXITCODE=1 }
        try { Invoke-RuntimeDiagnostics 'denied' { throw 'Action ran.' }; throw 'Unexpected admission.' } catch {
          if ($_.ToString() -ne 'CI scratch admission failed; no D fallback.') { throw }
        }
        if (Test-Path -LiteralPath $env:NENGINE_DIAGNOSTICS_DIR) { throw 'Failed gate wrote diagnostics.' }
        """
        with tempfile.TemporaryDirectory() as root:
            result = subprocess.run(["pwsh", "-NoProfile", "-Command", "& {" + script + "}", root],
                                    cwd=ROOT, capture_output=True, text=True, check=False)
            self.assertEqual((0, ""), (result.returncode, result.stderr))

    def test_unavailable_volume_fails_instead_of_looping_at_root(self):
        with patch.object(storage.Path, "exists", return_value=False):
            with self.assertRaisesRegex(FileNotFoundError, "No existing volume for target"):
                storage.locate_target("unavailable-volume/results")

    def test_shared_volume_budget_and_exact_boundary(self):
        with tempfile.TemporaryDirectory() as scratch:
            output = Path(scratch) / "not created" / "结果"
            with patch.object(storage.shutil, "disk_usage", return_value=SimpleNamespace(free=3 * storage.GIB)):
                volumes = storage.storage_snapshot([("workspace", scratch), ("results", output),
                                                    ("diagnostics", output), ("diagnostics", output)])
                self.assertEqual(1, len(volumes))
                self.assertEqual(3 * storage.GIB, volumes[0]["required"])
                self.assertFalse(output.exists())
                self.assertEqual(output.resolve(), volumes[0]["targets"][1][1])
                self.assertTrue(storage.locate_target("artifacts/nonexistent/结果")[0].is_absolute())
                with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
                    self.assertEqual(0, storage.main(["--stage", "test", "--diagnostics", str(output)]))
                    storage.shutil.disk_usage.return_value.free -= 1
                    self.assertEqual(1, storage.main(["--stage", "test", "--diagnostics", str(output)]))
                    self.assertEqual(0, storage.main(["--stage", "test", "--diagnostics", str(output),
                                                     "--report-only"]))

    def test_every_volume_is_checked_and_diagnostics_can_move(self):
        targets = [("workspace", "repo"), ("results", "results"), ("temporary", "temp"), ("diagnostics", "diag")]
        def locate(path):
            return Path(path), Path(path), path
        for low_role, low_path in targets:
            with self.subTest(role=low_role), patch.object(storage, "locate_target", side_effect=locate), \
                    patch.object(storage.shutil, "disk_usage", side_effect=lambda path: SimpleNamespace(
                        free=0 if str(path) == low_path else 4 * storage.GIB)):
                volumes = storage.storage_snapshot(targets)
                self.assertEqual([low_role], [v["targets"][0][0] for v in volumes if v["free"] < v["required"]])
        with patch.object(storage, "storage_snapshot", side_effect=OSError("volume unavailable")), \
                contextlib.redirect_stderr(io.StringIO()) as error:
            self.assertEqual(1, storage.main(["--stage", "preflight", "--workspace", "missing"]))
            self.assertIn("volume unavailable", error.getvalue())

    def test_preflight_blocks_before_dotnet_or_diagnostic_writes(self):
        with tempfile.TemporaryDirectory() as scratch:
            Path(scratch, "dotnet.exe").touch()
            script = r"""
            $ErrorActionPreference='Stop'
            $env:NENGINE_DOTNET_ROOT=$args[0]
            $env:NENGINE_DIAGNOSTICS_DIR=Join-Path $args[0] 'no-diagnostics'
            $env:NENGINE_DIAGNOSTICS_MONITOR=$null
            function python { $global:LASTEXITCODE=1 }
            try { & ./ne.ps1 ci; throw 'Unexpected admission.' } catch {
              if ($_.ToString() -notlike '*Storage preflight failed at preflight*') { throw }
            }
            if (Test-Path -LiteralPath $env:NENGINE_DIAGNOSTICS_DIR) { throw 'Preflight wrote diagnostics.' }
            """
            result = subprocess.run(["pwsh", "-NoProfile", "-Command", "& {" + script + "}", scratch],
                                    cwd=ROOT, capture_output=True, text=True, check=False)
            self.assertEqual(0, result.returncode, result.stderr)

    def test_trx_corruption_keeps_evidence_and_explains_storage(self):
        with tempfile.TemporaryDirectory() as scratch:
            path = Path(scratch) / "engine.trx"
            for content in ("", '<TestRun><Counters total="1152" passed="1152"', "<broken>"):
                path.write_text(content, encoding="utf-8")
                with self.assertRaisesRegex(ValueError, "TRX evidence unreadable") as error:
                    trx.trx_counts(scratch)
                message = str(error.exception)
                for expected in (str(path), f"size_bytes={len(content)}", "free_bytes=", "storage exhaustion",
                                 "Preserve existing TRX/traces", "NENGINE_DIAGNOSTICS_DIR"):
                    self.assertIn(expected, message)
                self.assertEqual(content, path.read_text(encoding="utf-8"))
            path.write_text('<TestRun><Counters total="2" passed="2"/></TestRun>', encoding="utf-8")
            self.assertEqual(({"total": 2, "passed": 2, "failed": 0, "notExecuted": 0}, 1), trx.trx_counts(scratch))
            for content in ('<TestRun/>', '<TestRun><Counters total="0"/></TestRun>'):
                path.write_text(content, encoding="utf-8")
                with self.assertRaises(ValueError):
                    trx.trx_counts(scratch)
            path.write_text('<TestRun><Counters total="1" notExecuted="1"/></TestRun>', encoding="utf-8")
            with patch.object(sys, "argv", ["check_trx.py", scratch]), self.assertRaises(SystemExit):
                trx.main()


if __name__ == "__main__":
    unittest.main()
