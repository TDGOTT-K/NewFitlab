"""Real publication flows keep the one immutable source exception narrow and fail closed."""
import hashlib
import json
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "tools"))
import check_source
from reference_source_policy import RELOAD_BUNDLE
from workboard import reference_bundle as bundle


class ReferenceSourcePolicyTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        subprocess.run(["git", "init", "-q", str(self.root)], check=True, capture_output=True)
        self.write(".gitignore", b"/.capture/\n")
        self.plan_path = ".capture/plan.json"
        plan = {"format": 1, "dependencies": {
            role: [{"path": f".capture/{role}/source.cs", "kind": "file"}]
            for role in ("capture", "auxiliary", "oracle", "input", "schema", "lock")},
            "runtime": {slot: ".capture/bin/" + slot for slot in
                        ("capture.dll", "capture.pdb", "loaded-oracle.dll", "loaded-oracle.pdb")}}
        self.historical = ("// " + "x" * 121 + "\r\n#pragma warning disable X\r\n"
                           + "[Fact(Skip = \"historical\")]\r\n" + "// old\r\n" * 401).encode()
        for selectors in plan["dependencies"].values():
            self.write(selectors[0]["path"], self.historical)
        for slot, name in plan["runtime"].items():
            self.write(name, ("original " + slot).encode())
        self.write_json(self.plan_path, plan)
        identity = bundle.identity(self.root, self.plan_path)
        self.write_json(".capture/output/run.json", {"format": 1, "identity": identity,
                        "command": ["capture.dll"], "exit_code": 0, "runtime_verified_by_capture": True})
        self.write(".capture/output/observed.json", b'{"Bits":"8000000000000000","Failure":null}\r\n')
        self.sealed = bundle.seal(self.root, self.plan_path, ".capture/output", ".capture/candidate")
        self.approval_path = ".capture/approval.json"
        self.write_json(self.approval_path, {"format": 1, "author": "coordinator", "decision": "review 42",
                        "manifest_sha256": self.sealed["manifest_sha256"], "target": RELOAD_BUNDLE})

    def write(self, name, data):
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)

    def write_json(self, name, value):
        self.write(name, (json.dumps(value, indent=2) + "\n").encode())

    def publish(self, target=RELOAD_BUNDLE):
        return bundle.publish(self.root, ".capture/candidate", target, self.approval_path)

    def errors(self):
        return check_source.check(self.root)

    def assert_invalid(self):
        self.assertTrue(any("invalid approved reference bundle" in e for e in self.errors()))

    def test_exact_publication_preserves_bytes_and_ignores_only_complete_history(self):
        result = self.publish()
        self.assertEqual(result["manifest_sha256"], self.sealed["manifest_sha256"])
        original = self.root / RELOAD_BUNDLE / "inputs/.capture/oracle/source.cs"
        self.assertEqual(original.read_bytes(), self.historical)
        self.assertEqual(self.errors(), [])
        self.write(".capture/capture/source.cs", b"later capture edit")
        (self.root / ".capture/bin/capture.dll").unlink()
        self.assertEqual(self.errors(), [])
        self.assertEqual(original.read_bytes(), self.historical)

    def test_unapproved_candidate_is_rejected_even_with_valid_complete_manifest(self):
        shutil.copytree(self.root / ".capture/candidate", self.root / RELOAD_BUNDLE)
        self.assert_invalid()

    def test_changed_missing_or_extra_history_fails_before_any_exception(self):
        self.publish()
        path = self.root / RELOAD_BUNDLE / "inputs/.capture/oracle/source.cs"
        original = path.read_bytes()
        path.write_bytes(b"different")
        self.assert_invalid()
        path.write_bytes(original)
        self.write(RELOAD_BUNDLE + "/extra.txt", b"not listed")
        self.assert_invalid()
        (self.root / RELOAD_BUNDLE / "extra.txt").unlink()
        path.unlink()
        self.assert_invalid()

    def test_all_approval_bindings_and_publication_bytes_are_checked(self):
        self.publish()
        root = self.root / RELOAD_BUNDLE
        approval = (root / "approval.json").read_bytes()
        publication = (root / "publication.json").read_bytes()
        original = json.loads(approval)
        for change in ({"manifest_sha256": "0" * 64}, {"target": "tests/other/.bundle"},
                       {"author": "worker"}, {"decision": ""}):
            with self.subTest(change=change):
                value = {**original, **change}
                data = (json.dumps(value) + "\n").encode()
                self.write(RELOAD_BUNDLE + "/approval.json", data)
                receipt = json.loads(publication)
                receipt["approval"] = value
                receipt["approval_file"].update(bytes=len(data), sha256=hashlib.sha256(data).hexdigest())
                self.write_json(RELOAD_BUNDLE + "/publication.json", receipt)
                self.assert_invalid()
        (root / "approval.json").write_bytes(approval)
        (root / "publication.json").write_bytes(publication)
        self.write(RELOAD_BUNDLE + "/approval.json", approval + b" ")
        self.assert_invalid()

    def test_malformed_manifest_and_escaping_stored_path_fail_closed(self):
        self.publish()
        path = self.root / RELOAD_BUNDLE / "manifest.json"
        original = path.read_bytes()
        for data in (b"{}", b"[]", b"invalid json", b"null"):
            with self.subTest(data=data):
                path.write_bytes(data)
                self.assert_invalid()
        value = json.loads(original)
        value["identity"]["inputs"][0]["path"] = "../../escape.cs"
        value["files"][0]["path"] = "../../escape.cs"
        value["files"][0]["stored"] = "inputs/../../escape.cs"
        self.write_json(RELOAD_BUNDLE + "/manifest.json", value)
        self.assert_invalid()

    def test_publication_paths_cannot_escape_or_alias_the_target(self):
        self.publish()
        path = self.root / RELOAD_BUNDLE / "publication.json"
        original = path.read_bytes()
        for candidate in ("../escape", RELOAD_BUNDLE, RELOAD_BUNDLE + "/nested",
                          str(Path(RELOAD_BUNDLE).parent).replace("\\", "/")):
            with self.subTest(candidate=candidate):
                receipt = json.loads(original)
                receipt["candidate"] = candidate
                self.write_json(RELOAD_BUNDLE + "/publication.json", receipt)
                self.assert_invalid()
        receipt = json.loads(original)
        receipt["approval_file"]["path"] = "../escape.json"
        self.write_json(RELOAD_BUNDLE + "/publication.json", receipt)
        self.assert_invalid()

    def test_valid_publication_at_unknown_hidden_root_has_no_source_exception(self):
        target = "tests/unknown/.bundle"
        approval = json.loads((self.root / self.approval_path).read_bytes())
        approval["target"] = target
        self.write_json(self.approval_path, approval)
        self.publish(target)
        errors = self.errors()
        self.assertTrue(any(e.startswith(target) and "exceeds 400" in e for e in errors))
        self.assertTrue(any(e.startswith(target) and "exceeds 120" in e for e in errors))
        self.assertTrue(any(e.startswith(target) and "warning suppression" in e for e in errors))
        self.assertTrue(any(e.startswith(target) and "skipped test" in e for e in errors))

    def test_editable_files_outside_exact_root_keep_all_existing_gates(self):
        self.publish()
        for name in ("src/live.cs", "tests/live.cs", RELOAD_BUNDLE + "-other/live.cs",
                     "tests/NEngine.Integration.Tests/NativeFitting/ReloadReference/Approved/live.cs"):
            self.write(name, self.historical)
        errors = self.errors()
        for name in ("src/live.cs", "tests/live.cs", RELOAD_BUNDLE + "-other/live.cs",
                     "tests/NEngine.Integration.Tests/NativeFitting/ReloadReference/Approved/live.cs"):
            self.assertIn(name + ": exceeds 400 lines", errors)
            self.assertIn(name + ":1: exceeds 120 characters", errors)
            self.assertIn(name + ":2: warning suppression", errors)
            if name.startswith("tests/"):
                self.assertIn(name + ": skipped test", errors)

    def test_deleted_tracked_bundle_and_directory_link_are_rejected(self):
        self.publish()
        subprocess.run(["git", "-C", str(self.root), "add", RELOAD_BUNDLE], check=True, capture_output=True)
        path = self.root / RELOAD_BUNDLE
        backup = self.root / ".capture/published"
        shutil.move(str(path), str(backup))
        self.assert_invalid()
        if sys.platform == "win32":
            subprocess.run(["cmd", "/c", "mklink", "/J", str(path), str(backup)],
                           check=True, capture_output=True)
        else:
            path.symlink_to(backup, target_is_directory=True)
        self.assert_invalid()


if __name__ == "__main__":
    unittest.main()
