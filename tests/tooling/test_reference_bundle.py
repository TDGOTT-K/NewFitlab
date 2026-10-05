"""Real file-flow regressions for candidate seals, independent consumers and exact publication approval."""
import hashlib
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "scripts"))
from workboard import reference_bundle as bundle


class ReferenceBundleTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        self.plan_path = "config/capture-plan.json"
        self.plan = {"format": 1, "dependencies": {
            "capture": [{"path": "capture", "kind": "tree"}],
            "auxiliary": [{"path": "helpers/store.cs", "kind": "file"}],
            "oracle": [{"path": "oracle/engine.cs", "kind": "file"}],
            "input": [{"path": "input/request.json", "kind": "file"}],
            "schema": [{"path": "schema/observed.json", "kind": "file"}],
            "lock": [{"path": "packages.lock.json", "kind": "file"}]},
            "runtime": {"capture.dll": "bin/capture.dll", "capture.pdb": "bin/capture.pdb",
                        "loaded-oracle.dll": "bin/oracle.dll", "loaded-oracle.pdb": "bin/oracle.pdb"}}
        for name in ("capture/Program.cs", "capture/Capture.csproj", "helpers/store.cs", "oracle/engine.cs",
                     "input/request.json", "schema/observed.json", "packages.lock.json", "tests/consumer.cs"):
            self.write(name, ("original " + name).encode())
        for slot, name in self.plan["runtime"].items():
            self.write(name, ("historical runtime " + slot).encode())
        self.write_json(self.plan_path, self.plan)
        self.run_identity = bundle.identity(self.root, self.plan_path)
        self.write_json("capture-output/run.json", {"format": 1, "identity": self.run_identity,
                                                  "command": ["capture.dll", "capture-output"],
                                                  "exit_code": 0, "runtime_verified_by_capture": True})
        self.observed = b'{"Bits":"8000000000000000","Failure":null,"Sources":[2,1]}\r\n'
        self.write("capture-output/case/observed.json", self.observed)
        self.write("capture-output/case/store.zip", b"complete actual store bytes")

    def tearDown(self):
        self.temp.cleanup()

    def write(self, name, data):
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)

    def write_json(self, name, value):
        self.write(name, (json.dumps(value, indent=2) + "\n").encode())

    def seal(self):
        return bundle.seal(self.root, self.plan_path, "capture-output", "candidates/one")

    def inspect(self):
        return bundle.inspect(self.root / "candidates/one", self.root)

    def approval(self, digest, target="frozen/new", **changes):
        value = {"format": 1, "author": "coordinator", "decision": "review message 42: exact material approved",
                 "manifest_sha256": digest, "target": target, **changes}
        self.write_json("approval.json", value)

    def cli(self, *args):
        return subprocess.run([sys.executable, str(REPO / "tools/reference_bundle.py"),
                               "--root", str(self.root), *args], capture_output=True, text=True)

    def test_consumers_and_rebuilt_dll_do_not_invalidate_capture_or_rewrite_history(self):
        sealed = self.seal()
        historical = (self.root / "candidates/one/runtime/bin/capture.dll").read_bytes()
        self.write("tests/consumer.cs", b"stronger assertions and additional negative tests")
        self.write("bin/capture.dll", b"later test assembly bytes")
        self.write("bin/capture.pdb", b"later test PDB bytes")
        actual = self.inspect()
        self.assertTrue(actual["capture_matches"])
        self.assertFalse(actual["current_runtime_matches"])
        self.assertEqual(actual["manifest_sha256"], sealed["manifest_sha256"])
        self.assertEqual((self.root / "candidates/one/runtime/bin/capture.dll").read_bytes(), historical)
        self.assertEqual(actual["runtime_evidence"], "historical_capture_attestation")

    def test_removed_current_binaries_preserve_valid_history_and_capture(self):
        self.seal()
        (self.root / "bin/capture.dll").unlink()
        actual = self.inspect()
        self.assertTrue(actual["capture_matches"])
        self.assertFalse(actual["current_runtime_matches"])
        self.assertIn("current_runtime_error", actual)

    def test_all_real_dependency_roles_change_invalidates_capture(self):
        self.seal()
        names = [entry["path"] for entry in self.run_identity["inputs"]]
        for name in names:
            with self.subTest(path=name):
                original = (self.root / name).read_bytes()
                self.write(name, original + b"changed")
                self.assertFalse(self.inspect()["capture_matches"])
                self.write(name, original)
        self.assertTrue(self.inspect()["capture_matches"])

    def test_dependency_tree_additions_and_deletions_are_detected(self):
        self.seal()
        self.write("capture/NewHelper.cs", b"new actual capture source")
        actual = self.inspect()
        self.assertFalse(actual["capture_matches"])
        self.assertEqual(actual["inputs"]["added"], ["capture/NewHelper.cs"])
        (self.root / "capture/NewHelper.cs").unlink()
        (self.root / "capture/Program.cs").unlink()
        self.assertFalse(self.inspect()["capture_matches"])

    def test_outputs_changes_additions_and_deletions_invalidate_capture(self):
        self.seal()
        self.write("capture-output/case/observed.json", self.observed.replace(b"null", b"false"))
        self.assertFalse(self.inspect()["capture_matches"])
        self.write("capture-output/case/observed.json", self.observed)
        self.write("capture-output/case/extra.json", b"{}")
        self.assertEqual(self.inspect()["observations"]["added"], ["case/extra.json"])
        (self.root / "capture-output/case/extra.json").unlink()
        (self.root / "capture-output/case/store.zip").unlink()
        self.assertEqual(self.inspect()["observations"]["removed"], ["case/store.zip"])

    def test_seal_requires_matching_runtime_and_loaded_runtime_attestation(self):
        self.write("bin/capture.dll", b"rebuilt after observation")
        with self.assertRaisesRegex(ValueError, "Run receipt"):
            self.seal()
        self.assertFalse((self.root / "candidates/one").exists())
        self.write("bin/capture.dll", b"historical runtime capture.dll")
        receipt = json.loads((self.root / "capture-output/run.json").read_bytes())
        receipt["runtime_verified_by_capture"] = False
        self.write_json("capture-output/run.json", receipt)
        with self.assertRaisesRegex(ValueError, "attestation"):
            self.seal()

    def test_seal_and_publish_refuse_all_existing_destinations(self):
        sealed = self.seal()
        with self.assertRaises(FileExistsError):
            self.seal()
        self.approval(sealed["manifest_sha256"])
        self.write("frozen/new/existing.txt", b"preserve user data")
        with self.assertRaises(FileExistsError):
            bundle.publish(self.root, "candidates/one", "frozen/new", "approval.json")
        self.assertEqual((self.root / "frozen/new/existing.txt").read_bytes(), b"preserve user data")

    def test_escaping_paths_are_rejected_before_writes(self):
        for name in ("../escape", "/absolute", "D:/elsewhere", "a/../b", "a\\b", "a//b", "NUL", "name."):
            with self.subTest(path=name), self.assertRaises(ValueError):
                bundle.seal(self.root, self.plan_path, "capture-output", name)
        self.plan["dependencies"]["capture"] = [{"path": "../escape", "kind": "tree"}]
        self.write_json(self.plan_path, self.plan)
        with self.assertRaises(ValueError):
            bundle.identity(self.root, self.plan_path)

    def test_candidate_cannot_be_inside_dependency_or_observation_tree(self):
        for target in ("capture/new-bundle", "capture-output/new-bundle"):
            with self.subTest(target=target):
                with self.assertRaises(ValueError):
                    bundle.seal(self.root, self.plan_path, "capture-output", target)
        self.assertFalse((self.root / "capture/new-bundle").exists())

    def test_historical_evidence_changes_additions_and_deletions_are_rejected(self):
        self.seal()
        runtime = self.root / "candidates/one/runtime/bin/capture.dll"
        original = runtime.read_bytes()
        runtime.write_bytes(b"corrupted historical binary")
        with self.assertRaisesRegex(ValueError, "Historical evidence differs"):
            self.inspect()
        runtime.write_bytes(original)
        self.write("candidates/one/extra.txt", b"unlisted output")
        with self.assertRaisesRegex(ValueError, "file set"):
            self.inspect()
        (self.root / "candidates/one/extra.txt").unlink()
        runtime.unlink()
        with self.assertRaises(OSError):
            self.inspect()

    def test_wrong_sha_target_or_author_cannot_publish(self):
        sealed = self.seal()
        for changes in ({"manifest_sha256": "0" * 64}, {"target": "frozen/other"}, {"author": "worker"}):
            with self.subTest(changes=changes):
                digest = changes.get("manifest_sha256", sealed["manifest_sha256"])
                self.approval(digest, **{k: v for k, v in changes.items() if k != "manifest_sha256"})
                with self.assertRaisesRegex(ValueError, "Independent coordinator"):
                    bundle.publish(self.root, "candidates/one", "frozen/new", "approval.json")
                self.assertFalse((self.root / "frozen/new").exists())

    def test_publish_copies_every_byte_without_normalizing_json(self):
        sealed = self.seal()
        self.approval(sealed["manifest_sha256"])
        result = bundle.publish(self.root, "candidates/one", "frozen/new", "approval.json")
        self.assertEqual(result["manifest_sha256"], sealed["manifest_sha256"])
        manifest = json.loads((self.root / "candidates/one/manifest.json").read_bytes())
        for name in ["manifest.json"] + [e["stored"] for e in manifest["files"]]:
            self.assertEqual((self.root / "candidates/one" / name).read_bytes(),
                             (self.root / "frozen/new" / name).read_bytes())
        self.assertEqual((self.root / "frozen/new/observations/case/observed.json").read_bytes(), self.observed)
        self.assertTrue((self.root / "frozen/new/publication.json").is_file())
        self.assertEqual((self.root / "frozen/new/approval.json").read_bytes(),
                         (self.root / "approval.json").read_bytes())
        with self.assertRaises(FileExistsError):
            bundle.publish(self.root, "candidates/one", "frozen/new", "approval.json")

    def test_publication_approval_corruption_is_rejected(self):
        sealed = self.seal()
        self.approval(sealed["manifest_sha256"])
        bundle.publish(self.root, "candidates/one", "frozen/new", "approval.json")
        self.write("frozen/new/approval.json", b"{}")
        with self.assertRaisesRegex(ValueError, "original approval bytes"):
            bundle.inspect(self.root / "frozen/new")

    def test_cli_identity_seal_inspect_publish_real_file_flow(self):
        identity = self.cli("identity", self.plan_path)
        self.assertEqual(identity.returncode, 0, identity.stderr)
        self.assertEqual(json.loads(identity.stdout), self.run_identity)
        seal = self.cli("seal", self.plan_path, "capture-output", "candidates/one")
        self.assertEqual(seal.returncode, 0, seal.stderr)
        self.write("tests/consumer.cs", b"consumer only edits")
        inspect = self.cli("inspect", "candidates/one")
        self.assertEqual(inspect.returncode, 0, inspect.stderr)
        self.assertTrue(json.loads(inspect.stdout)["capture_matches"])
        digest = json.loads(seal.stdout)["manifest_sha256"]
        self.assertEqual(digest, hashlib.sha256((self.root / "candidates/one/manifest.json").read_bytes()).hexdigest())
        self.approval(digest)
        publish = self.cli("publish", "candidates/one", "frozen/new", "--approval", "approval.json")
        self.assertEqual(publish.returncode, 0, publish.stderr)
        self.assertEqual(json.loads(publish.stdout)["manifest_sha256"], digest)
        self.write("capture/Program.cs", b"actual capture change")
        self.assertEqual(self.cli("inspect", "candidates/one").returncode, 1)
        self.assertEqual(self.cli("inspect", "candidates/one", "--historical-only").returncode, 0)


if __name__ == "__main__":
    unittest.main()
