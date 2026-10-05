"""Keep all three historical-source exceptions exact using complete real publications."""
import hashlib
import json
import subprocess
import sys
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "tools"))
sys.path.insert(0, str(REPO / "scripts"))
import reference_source_policy as policy
from test_reference_source_policy_mixed_tail import fixture


TARGETS = (policy.RELOAD_BUNDLE, policy.MIXED_TAIL_BUNDLE, policy.EMPTY_DRONE_BAY_BUNDLE)
empty_drone_fixture = fixture("empty_drone_bay_source_policy_regression", policy.EMPTY_DRONE_BAY_BUNDLE)


class EmptyDroneBayRegression(empty_drone_fixture.ReferenceSourcePolicyTests):
    """Inherit every original publication assertion at the third exact root."""

    def publish(self, target=policy.EMPTY_DRONE_BAY_BUNDLE):
        return super().publish(target)

    def names(self):
        data = subprocess.check_output([
            "git", "-C", str(self.root), "ls-files", "-co", "--exclude-standard", "-z"])
        return sorted(set(data.decode("utf-8").split("\0")))

    def publish_all(self):
        approval = json.loads((self.root / self.approval_path).read_bytes())
        for target in TARGETS:
            self.write_json(self.approval_path, {**approval, "target": target})
            self.publish(target)

    def assert_source_gates(self, name, errors):
        self.assertIn(name + ": exceeds 400 lines", errors)
        self.assertIn(name + ":1: exceeds 120 characters", errors)
        self.assertIn(name + ":2: warning suppression", errors)
        self.assertIn(name + ": skipped test", errors)

    def test_three_complete_publications_grant_exact_union_and_preserve_all_original_bytes(self):
        self.publish_all()
        expected = set()
        candidate = self.root / ".capture/candidate"
        for target in TARGETS:
            published = self.root / target
            self.assertEqual((published / "manifest.json").read_bytes(), (candidate / "manifest.json").read_bytes())
            manifest = json.loads((published / "manifest.json").read_bytes())
            for entry in manifest["files"]:
                data = (published / entry["stored"]).read_bytes()
                self.assertEqual(data, (candidate / entry["stored"]).read_bytes())
                self.assertEqual(len(data), entry["bytes"])
                self.assertEqual(hashlib.sha256(data).hexdigest(), entry["sha256"])
                expected.add(target + "/" + entry["stored"])
            expected.update(target + "/" + name for name in (
                "manifest.json", "approval.json", "publication.json"))
            self.assertEqual((published / "inputs/.capture/oracle/source.cs").read_bytes(), self.historical)
            self.assertEqual((published / "observations/observed.json").read_bytes(),
                             b'{"Bits":"8000000000000000","Failure":null}\r\n')
            approval_data = (published / "approval.json").read_bytes()
            publication = json.loads((published / "publication.json").read_bytes())
            self.assertEqual(json.loads(approval_data)["target"], target)
            self.assertEqual(publication["approval"], json.loads(approval_data))
            self.assertEqual(publication["approval_file"]["bytes"], len(approval_data))
            self.assertEqual(publication["approval_file"]["sha256"], hashlib.sha256(approval_data).hexdigest())
        self.assertEqual(policy.immutable_sources(self.root, self.names()), frozenset(expected))
        self.assertEqual(self.errors(), [])

    def test_any_broken_root_withholds_all_three_source_exceptions(self):
        self.publish_all()
        for broken in TARGETS:
            with self.subTest(broken=broken):
                path = self.root / broken / "runtime/.capture/bin/capture.dll"
                original = path.read_bytes()
                self.write(broken + "/runtime/.capture/bin/capture.dll", b"tampered")
                with self.assertRaisesRegex(ValueError, "Historical evidence differs"):
                    policy.immutable_sources(self.root, self.names())
                errors = self.errors()
                self.assertTrue(any("invalid approved reference bundle" in error for error in errors))
                for target in TARGETS:
                    self.assert_source_gates(target + "/inputs/.capture/oracle/source.cs", errors)
                self.write(broken + "/runtime/.capture/bin/capture.dll", original)
                self.assertEqual(self.errors(), [])

    def test_approval_cannot_cross_any_exact_roots_with_rebound_publication_hash(self):
        self.publish_all()
        for target in TARGETS:
            root = self.root / target
            approval_bytes = (root / "approval.json").read_bytes()
            publication_bytes = (root / "publication.json").read_bytes()
            for other in TARGETS:
                if other == target:
                    continue
                with self.subTest(target=target, other=other):
                    approval = {**json.loads(approval_bytes), "target": other}
                    data = (json.dumps(approval) + "\n").encode()
                    publication = json.loads(publication_bytes)
                    publication["approval"] = approval
                    publication["approval_file"].update(bytes=len(data), sha256=hashlib.sha256(data).hexdigest())
                    self.write(target + "/approval.json", data)
                    self.write_json(target + "/publication.json", publication)
                    with self.assertRaises(ValueError):
                        policy.immutable_sources(self.root, self.names())
                    self.assert_invalid()
                    self.write(target + "/approval.json", approval_bytes)
                    self.write(target + "/publication.json", publication_bytes)
                    self.assertEqual(self.errors(), [])

    def test_all_exact_roots_keep_every_gate_on_adjacent_hidden_and_editable_sources(self):
        self.publish_all()
        names = ["tests/live.cs"]
        for target in TARGETS:
            names.extend((target + "-other/live.cs", target.rsplit("/", 1)[0] + "/live.cs"))
        for name in names:
            self.write(name, self.historical)
        errors = self.errors()
        immutable = policy.immutable_sources(self.root, self.names())
        for name in names:
            self.assertNotIn(name, immutable)
            self.assert_source_gates(name, errors)

    def test_third_exact_root_absent_and_untracked_is_normal(self):
        self.assertFalse((self.root / policy.EMPTY_DRONE_BAY_BUNDLE).exists())
        self.assertEqual(policy.immutable_sources(self.root, self.names()), frozenset())
        self.assertEqual(self.errors(), [])


if __name__ == "__main__":
    unittest.main()
