import json
import subprocess
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch, Mock

from support import BoardCase
from workboard.dispatch import launch
from workboard.environment import prepare_environment
from workboard.model import read_json, write_json
from workboard.reference_assets import COMMIT, digest, prepare_references


def reference(root):
    for kind in ("raw", "patched"):
        base = root / "oracle" / kind
        for name in ("src/rule.cs", "bin/NEngine.Core.dll"):
            p = base / name
            p.parent.mkdir(parents=True, exist_ok=True)
            p.write_bytes((kind + name).encode())
        value = {"commit": COMMIT, "sdk": "10.0.401", "detMathPatched": kind == "patched",
                 "source_files": {"src/rule.cs": digest(base / "src/rule.cs")},
                 "outputs": {"bin/NEngine.Core.dll": digest(base / "bin/NEngine.Core.dll")}}
        if kind == "raw":
            (base / "export.tar").write_bytes(b"archive")
            value["outputs"]["export.tar"] = digest(base / "export.tar")
        else:
            value.update(mathPatchComplete=True, usableAsDifferentialReference=True, blocking_remaining=[],
                         raw_manifest_sha256=digest(root / "oracle/raw/ORACLE.json"))
        write_json(base / "ORACLE.json", value)


class WorkflowEnvironmentTests(BoardCase):
    def test_copy_verified_assets_then_refuse_to_overwrite_a_changed_destination(self):
        reference(self.root)
        destination = self.root / "checkout"
        destination.mkdir()
        first = prepare_references(self.root, destination, "10.0.401")
        self.assertEqual("copied_and_verified", first["status"]["patched"])
        second = prepare_references(self.root, destination, "10.0.401")
        self.assertEqual(first["files"], second["files"])
        damaged = destination / "oracle/patched/bin/NEngine.Core.dll"
        damaged.write_bytes(b"keep failure")
        with self.assertRaisesRegex(ValueError, "differs"):
            prepare_references(self.root, destination, "10.0.401")
        self.assertEqual(b"keep failure", damaged.read_bytes())

    def test_extra_asset_or_wrong_binding_fails_before_destination_copy(self):
        reference(self.root)
        destination = self.root / "checkout"
        destination.mkdir()
        (self.root / "oracle/raw/bin/extra.dll").write_bytes(b"mixed")
        with self.assertRaisesRegex(ValueError, "file set"):
            prepare_references(self.root, destination, "10.0.401")
        self.assertFalse((destination / "oracle").exists())

    def test_prepare_preserves_lock_and_isolates_http_environment(self):
        (self.root / "NEngine.slnx").write_text("fixture", encoding="utf-8")
        (self.root / "packages.lock.json").write_text("{}", encoding="utf-8")
        self.git("add", "NEngine.slnx", "packages.lock.json")
        self.git("commit", "-qm", "locked project")
        sdk = self.root / "sdk/dotnet.exe"
        calls = []

        def restore(command, root, log, timeout, **kwargs):
            calls.append((command, kwargs))
            log.write_text("native restore fixture", encoding="utf-8")
            return {"exit_code": 0, "timed_out": False}

        with patch("workboard.environment.sdk_executable", return_value=(sdk, "10.0.401")), \
                patch("workboard.environment.execute", side_effect=restore):
            result = prepare_environment(self.root, self.root, {"references": False})
        self.assertTrue(result["passed"])
        self.assertIn("--locked-mode", calls[0][0])
        self.assertIn("--no-cache", calls[0][0])
        self.assertEqual(str(self.root / ".tools/nuget-http"),
                         calls[0][1]["environment"]["NUGET_HTTP_CACHE_PATH"])
        self.assertEqual("{}", (self.root / "packages.lock.json").read_text())

    def test_failed_preflight_blocks_model_start_and_preserves_request(self):
        self.plan["worker_environment"] = {"references": True}
        model = Mock()
        proxy = SimpleNamespace(Popen=model, STDOUT=subprocess.STDOUT,
                                CREATE_NO_WINDOW=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        with patch("workboard.dispatch.prepare_environment", side_effect=ValueError("missing SDK")), \
                patch("workboard.dispatch.subprocess", proxy):
            with self.assertRaises(ValueError):
                launch(self.root, self.plan, self.tasks, self.board, "T1")
            model.assert_not_called()
        claim = self.board.claims()["T1"]
        self.assertEqual("blocked", claim["state"])
        request = json.loads(claim["details"])
        self.assertFalse(request["preflight"]["passed"])
        exit_receipt = read_json(Path(request["prompt"]).parent / "exit.json")
        self.assertFalse(exit_receipt["model_started"])
        self.assertTrue(Path(request["worktree"]).exists())

    def test_successful_preflight_precedes_model_and_binds_environment_to_request(self):
        self.plan["worker_environment"] = {"references": True}
        order = []

        def prepare(*args, **kwargs):
            order.append("prepare")
            return {"environment": {"NUGET_HTTP_CACHE_PATH": "checkout-local"}}

        def start(*args, **kwargs):
            order.append("model")
            return SimpleNamespace(pid=112233)

        proxy = SimpleNamespace(Popen=start, STDOUT=subprocess.STDOUT,
                                CREATE_NO_WINDOW=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        with patch("workboard.dispatch.prepare_environment", side_effect=prepare), \
                patch("workboard.dispatch.subprocess", proxy):
            result = launch(self.root, self.plan, self.tasks, self.board, "T1")
        self.assertEqual(["prepare", "model"], order)
        self.assertEqual("checkout-local", result["environment"]["NUGET_HTTP_CACHE_PATH"])
        self.assertTrue(result["preflight"]["passed"])
