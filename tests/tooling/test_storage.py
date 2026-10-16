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
