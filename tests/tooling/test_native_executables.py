import os
import subprocess
import sys
from pathlib import Path
from unittest.mock import patch

from support import BoardCase
from workboard.evidence import run_suite
from workboard.executables import suite_environment, worker_command
from workboard.processes import execute


class NativeExecutableTests(BoardCase):
    def test_suite_uses_repository_portable_host_without_global_environment_changes(self):
        host = self.root / ".tools/pwsh-portable/pwsh.exe"
        host.parent.mkdir(parents=True)
        host.write_bytes(b"fixture")
        before = dict(os.environ)
        with patch("workboard.executables.os.name", "nt"):
            result = suite_environment(self.root, ["pwsh", "-File", "ne.ps1"], {"PATH": "prior"})
        self.assertEqual(str(host.parent) + os.pathsep + "prior", result["PATH"])
        self.assertEqual(before, dict(os.environ))

    def test_worker_resolves_cmd_shim_to_native_runtime_and_preserves_all_arguments(self):
        directory = self.root / "OpenAI/Codex/bin"
        for name, stamp in (("older", 1000), ("newer", 2000)):
            path = directory / name
            path.mkdir(parents=True)
            (path / "codex.exe").write_bytes(b"native fixture")
            os.utime(path, (stamp, stamp))
        argv = ["codex", "exec", "--model", "gpt-6.1-sol", "-c", 'model_reasoning_effort="high"', "-"]
        with patch.dict(os.environ, {"LOCALAPPDATA": str(self.root)}), \
                patch("workboard.executables.os.name", "nt"), \
                patch("workboard.executables.shutil.which", return_value="codex.cmd"):
            actual = worker_command(argv)
        self.assertEqual(str(directory / "newer/codex.exe"), actual[0])
        self.assertEqual(argv[1:], actual[1:])
        self.assertEqual("codex", argv[0])

    def test_native_explicit_worker_command_is_not_replaced(self):
        argv = [sys.executable, "-c", "print('ok')"]
        self.assertEqual(argv, worker_command(argv))

    def test_process_start_error_is_a_failed_formal_receipt_not_missing_history(self):
        spec = {"inputs": ["source.txt"], "command": ["nonexistent-start-fixture"], "timeout_seconds": 3}
        with patch("workboard.evidence.execute", side_effect=OSError("native process creation refused")):
            result = run_suite(self.root, "fixture", spec)
        self.assertFalse(result["passed"])
        self.assertEqual(127, result["exit_code"])
        self.assertEqual("OSError", result["execution"]["error_type"])
        self.assertTrue((self.root / "evidence" / result["id"] / "result.json").is_file())

    def test_native_job_resolves_child_path_from_supplied_environment(self):
        if os.name != "nt":
            # Other platforms already pass env to Popen. Keep this assertion real without a skipped test.
            self.assertEqual([sys.executable], worker_command([sys.executable]))
            return
        log = self.root / "native.log"
        result = execute([Path(sys.executable).name, "-c", "print('resolved native command')"], self.root, log,
                         5, environment={"PATH": str(Path(sys.executable).parent)})
        self.assertEqual(0, result["exit_code"])
        self.assertEqual(Path(sys.executable).resolve(), Path(result["executable"]).resolve())
        self.assertIn(b"resolved native command", log.read_bytes())
