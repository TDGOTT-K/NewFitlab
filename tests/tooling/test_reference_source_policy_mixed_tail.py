"""Keep the second immutable-source exception exact and fail closed using real publication flows."""
import hashlib
import importlib.util
import json
import subprocess
import sys
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "tools"))
sys.path.insert(0, str(REPO / "scripts"))
import check_source
import reference_source_policy as policy


def fixture(name, target):
    path = REPO / "tests/tooling/test_reference_source_policy.py"
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    module.RELOAD_BUNDLE = target
    return module


mixed_fixture = fixture("mixed_tail_source_policy_regression", policy.MIXED_TAIL_BUNDLE)


class MixedTailRegression(mixed_fixture.ReferenceSourcePolicyTests):
    """Run the original complete-publication controls at the second exact root."""

    def publish(self, target=policy.MIXED_TAIL_BUNDLE):
        return super().publish(target)

    def names(self):
        data = subprocess.check_output([
            "git", "-C", str(self.root), "ls-files", "-co", "--exclude-standard", "-z"])
        return sorted(set(data.decode("utf-8").split("\0")))

    def publish_reload(self):
        value = json.loads((self.root / self.approval_path).read_bytes())
        value["target"] = policy.RELOAD_BUNDLE
        self.write_json(self.approval_path, value)
        self.publish(policy.RELOAD_BUNDLE)

    def test_two_complete_publications_grant_exact_union_and_preserve_all_observation_bytes(self):
        self.publish()
        self.publish_reload()
        expected = set()
        for target in (policy.RELOAD_BUNDLE, policy.MIXED_TAIL_BUNDLE):
            published = self.root / target
            manifest = json.loads((published / "manifest.json").read_bytes())
            names = [entry["stored"] for entry in manifest["files"]]
            expected.update(target + "/" + name for name in names + [
                "manifest.json", "approval.json", "publication.json"])
            for entry in manifest["files"]:
                data = (published / entry["stored"]).read_bytes()
                self.assertEqual(len(data), entry["bytes"])
                self.assertEqual(hashlib.sha256(data).hexdigest(), entry["sha256"])
            self.assertEqual((published / "observations/observed.json").read_bytes(),
                             b'{"Bits":"8000000000000000","Failure":null}\r\n')
        self.assertEqual(policy.immutable_sources(self.root, self.names()), frozenset(expected))
        self.assertEqual(self.errors(), [])

    def test_one_broken_publication_withholds_all_source_exceptions(self):
        self.publish()
        self.publish_reload()
        self.write(policy.MIXED_TAIL_BUNDLE + "/runtime/.capture/bin/capture.dll", b"tampered")
        with self.assertRaisesRegex(ValueError, "Historical evidence differs"):
            policy.immutable_sources(self.root, self.names())
        errors = self.errors()
        self.assertTrue(any("invalid approved reference bundle" in error for error in errors))
        for target in (policy.RELOAD_BUNDLE, policy.MIXED_TAIL_BUNDLE):
            self.assertIn(target + "/inputs/.capture/oracle/source.cs: exceeds 400 lines", errors)

    def test_approval_cannot_cross_between_exact_roots_even_with_rebound_publication_hash(self):
        self.publish()
        root = self.root / policy.MIXED_TAIL_BUNDLE
        approval = json.loads((root / "approval.json").read_bytes())
        approval["target"] = policy.RELOAD_BUNDLE
        data = (json.dumps(approval) + "\n").encode()
        publication = json.loads((root / "publication.json").read_bytes())
        publication["approval"] = approval
        publication["approval_file"].update(bytes=len(data), sha256=hashlib.sha256(data).hexdigest())
        self.write(policy.MIXED_TAIL_BUNDLE + "/approval.json", data)
        self.write_json(policy.MIXED_TAIL_BUNDLE + "/publication.json", publication)
        self.assert_invalid()

    def test_null_or_missing_manifest_members_are_strict_failures(self):
        self.publish()
        name = policy.MIXED_TAIL_BUNDLE + "/manifest.json"
        original = json.loads((self.root / name).read_bytes())
        for key in ("files", "identity", "observations", "plan"):
            for missing in (False, True):
                with self.subTest(key=key, missing=missing):
                    value = dict(original)
                    if missing:
                        del value[key]
                    else:
                        value[key] = None
                    self.write_json(name, value)
                    self.assert_invalid()

    def test_second_exact_root_does_not_exempt_adjacent_hidden_or_editable_sources(self):
        self.publish()
        base = policy.MIXED_TAIL_BUNDLE
        for name in (base + "-other/live.cs", base.rsplit("/", 1)[0] + "/live.cs"):
            self.write(name, self.historical)
            errors = self.errors()
            self.assertIn(name + ": exceeds 400 lines", errors)
            self.assertIn(name + ":1: exceeds 120 characters", errors)
            self.assertIn(name + ":2: warning suppression", errors)
            self.assertIn(name + ": skipped test", errors)

    def test_second_root_missing_on_disk_but_tracked_is_strict_failure(self):
        self.publish()
        subprocess.run(["git", "-C", str(self.root), "add", policy.MIXED_TAIL_BUNDLE],
                       check=True, capture_output=True)
        for path in (self.root / policy.MIXED_TAIL_BUNDLE).rglob("*"):
            if path.is_file():
                path.unlink()
        self.assert_invalid()


if __name__ == "__main__":
    unittest.main()
