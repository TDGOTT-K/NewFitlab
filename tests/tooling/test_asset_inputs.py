import hashlib
import json
import sys
from unittest.mock import patch

from support import REPO, BoardCase
from workboard.evidence import catalog, inspect, run_suite
from workboard.model import fingerprint


class AssetInputTests(BoardCase):
    def setUp(self):
        super().setUp()
        ignored = "evidence/\noracle/\n.tools/\n**/bin/\n**/obj/\n**/__pycache__/\n"
        (self.root / ".gitignore").write_text(ignored, encoding="utf-8")
        self.source = self.root / "oracle/patched/src/Core.cs"
        self.dll = self.root / "oracle/patched/bin/NEngine.Core.dll"
        self.manifest = self.root / "oracle/patched/ORACLE.json"
        self.source.parent.mkdir(parents=True)
        self.dll.parent.mkdir(parents=True)
        self.source.write_bytes(b"approved source")
        self.dll.write_bytes(b"sealed output")
        self.manifest.write_bytes(b'{"identity":"approved"}')
        self.suites = {}

    def spec(self, assets=None, code=None):
        if assets is None:
            assets = [{"path": "oracle/patched/src/", "exclude_dirs": ["bin", "obj"]},
                      {"path": "oracle/patched/bin/", "exclude_dirs": []}]
        if code is None:
            code = "from pathlib import Path; assert Path('oracle/patched/bin/NEngine.Core.dll').read_bytes()"
            code += " == b'sealed output'; assert Path('oracle/patched/src/Core.cs').read_bytes() == b'approved source'"
        return {"inputs": ["source.txt", "oracle/patched/ORACLE.json"], "asset_inputs": assets,
                "command": [sys.executable, "-c", code], "timeout_seconds": 10}

    def record(self, name="probe", spec=None):
        spec = self.spec() if spec is None else spec
        result = run_suite(self.root, name, spec)
        self.suites[name] = spec
        self.assertTrue(result["passed"])
        self.assertTrue(inspect(self.root, result, self.suites)["current"])
        return result

    def assert_stale(self, receipt):
        self.assertIn("source_changed", inspect(self.root, receipt, self.suites)["reasons"])
        by_id = {item["id"]: item for item in catalog(self.root, self.suites)}
        self.assertFalse(by_id[receipt["id"]]["current"])
        self.assertIn("source_changed", by_id[receipt["id"]]["reasons"])

    def numeric_spec(self, code=None):
        configured = json.loads((REPO / "docs/plan/tasks.json").read_text(encoding="utf-8"))["suites"]["dotnet"]
        spec = self.spec(configured.get("asset_inputs", []), code)
        spec["inputs"] = configured["inputs"]
        return spec

    def test_resealed_identity_does_not_revalidate_the_old_numeric_consumer(self):
        numeric = self.record("numeric-consumer", self.numeric_spec())
        self.source.write_bytes(b"replacement source")
        self.dll.write_bytes(b"replacement output")
        hashes = {"source": hashlib.sha256(self.source.read_bytes()).hexdigest(),
                  "output": hashlib.sha256(self.dll.read_bytes()).hexdigest()}
        self.manifest.write_text(json.dumps(hashes), encoding="utf-8")
        code = "import hashlib, json; from pathlib import Path; "
        code += "m = json.loads(Path('oracle/patched/ORACLE.json').read_text()); "
        code += "assert m['source'] == hashlib.sha256(Path('oracle/patched/src/Core.cs').read_bytes()).hexdigest(); "
        code += "assert m['output'] == hashlib.sha256(Path('oracle/patched/bin/NEngine.Core.dll').read_bytes())"
        code += ".hexdigest()"
        identity = self.record("replacement-identity", self.spec(code=code))
        self.assertTrue(inspect(self.root, identity, self.suites)["current"])
        self.assert_stale(numeric)

    def test_configured_numeric_inputs_bind_assets_helpers_and_nested_outputs(self):
        helpers = [self.root / name for name in ("tools/oracle-patch.ps1", "tools/build-patched-oracle.ps1",
                   "docs/requests/T105/OracleSyntax.cs", "docs/requests/T105/oracle_patch.py")]
        for path in helpers:
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(b"approved helper")
        for path in [self.manifest, self.source, self.dll] + helpers:
            with self.subTest(path=path):
                numeric = self.record("numeric-consumer", self.numeric_spec())
                before = path.read_bytes()
                path.write_bytes(before + b" changed after testing")
                self.assert_stale(numeric)
                path.write_bytes(before)
                self.assertTrue(inspect(self.root, numeric, self.suites)["current"])
        for name in ("bin", "obj", "__pycache__"):
            with self.subTest(directory=name):
                numeric = self.record("numeric-consumer", self.numeric_spec())
                target = self.dll.parent / "nested" / name / "new.dat"
                target.parent.mkdir(parents=True)
                target.write_bytes(b"untested output")
                self.assert_stale(numeric)
                target.unlink()

    def test_configured_numeric_inputs_allow_missing_assets_then_detect_generation(self):
        for path in (self.source, self.dll, self.manifest):
            path.unlink()
        self.source.parent.rmdir()
        self.dll.parent.rmdir()
        numeric = self.record("numeric-consumer", self.numeric_spec("assert 2 + 2 == 4"))
        for name in ("oracle/patched/ORACLE.json", "oracle/patched/src/", "oracle/patched/bin/"):
            self.assertEqual("MISSING", numeric["source"]["files"][name])
        self.dll.parent.mkdir()
        self.dll.write_bytes(b"generated after verification")
        self.assert_stale(numeric)

    def test_ignored_manifest_source_and_output_changes_invalidate_real_receipt(self):
        for path in (self.manifest, self.source, self.dll):
            with self.subTest(path=path):
                receipt = self.record()
                before = path.read_bytes()
                path.write_bytes(before + b" pollution")
                self.assert_stale(receipt)
                path.write_bytes(before)
                self.assertTrue(inspect(self.root, receipt, self.suites)["current"])

    def test_ignored_source_and_output_deletions_invalidate_real_receipt(self):
        for path in (self.source, self.dll):
            with self.subTest(path=path):
                receipt = self.record()
                before = path.read_bytes()
                path.unlink()
                self.assert_stale(receipt)
                path.write_bytes(before)

    def test_nested_output_add_change_and_delete_are_never_exempt(self):
        for name in ("bin", "obj", "__pycache__"):
            with self.subTest(directory=name):
                target = self.dll.parent / "nested" / name / "pollution.dat"
                receipt = self.record()
                target.parent.mkdir(parents=True)
                target.write_bytes(b"unexpected output")
                self.assert_stale(receipt)
                with_extra = self.record()
                target.write_bytes(b"changed output")
                self.assert_stale(with_extra)
                target.unlink()
                self.assert_stale(with_extra)
                self.assertTrue(inspect(self.root, receipt, self.suites)["current"])

    def test_source_cache_is_bound_but_producer_excluded_build_directories_are_not(self):
        receipt = self.record()
        for name in ("bin", "obj"):
            target = self.source.parent / name / "generated.dat"
            target.parent.mkdir()
            target.write_bytes(b"ordinary build output")
        self.assertTrue(inspect(self.root, receipt, self.suites)["current"])
        target = self.source.parent / "__pycache__/unexpected.dat"
        target.parent.mkdir()
        target.write_bytes(b"not excluded by the producer")
        self.assert_stale(receipt)

    def test_source_excluded_leaf_names_match_the_pinned_producer(self):
        receipt = self.record()
        (self.source.parent / "nested").mkdir()
        for name in ("bin", "obj"):
            (self.source.parent / "nested" / name).write_bytes(b"excluded path component")
        self.assertTrue(inspect(self.root, receipt, self.suites)["current"])

    def test_missing_asset_root_has_stable_identity_without_requiring_generation(self):
        assets = [{"path": "oracle/missing/bin/", "exclude_dirs": []}]
        spec = self.spec(assets, "assert 2 + 2 == 4")
        receipt = self.record(spec=spec)
        self.assertEqual("MISSING", receipt["source"]["files"][assets[0]["path"]])
        (self.root / assets[0]["path"]).mkdir(parents=True)
        self.assert_stale(receipt)

    def test_checker_cannot_pass_when_a_required_asset_is_absent(self):
        self.dll.unlink()
        result = run_suite(self.root, "probe", self.spec())
        self.assertNotEqual(0, result["exit_code"])
        self.assertFalse(result["passed"])

    def test_asset_generation_or_mutation_during_verification_fails_input_stability(self):
        for path in ("oracle/patched/bin/NEngine.Core.dll", "oracle/patched/bin/bin/new.dat"):
            with self.subTest(path=path):
                code = "from pathlib import Path; p = Path(" + repr(path) + "); "
                code += "p.parent.mkdir(parents=True, exist_ok=True); p.write_bytes(b'changed by checker')"
                result = run_suite(self.root, "mutation", self.spec(code=code))
                self.assertEqual(0, result["exit_code"])
                self.assertFalse(result["checks"]["inputs_unchanged"])
                self.assertFalse(result["passed"])

    def test_catalog_separates_same_inputs_with_different_asset_scopes_and_policies(self):
        code = "assert 1 + 1 == 2"
        policies = [[], [{"path": "oracle/patched/src/", "exclude_dirs": ["bin", "obj"]}],
                    [{"path": "oracle/patched/src/", "exclude_dirs": []}],
                    [{"path": "oracle/patched/bin/", "exclude_dirs": []}]]
        receipts = [self.record(str(i), self.spec(policy, code)) for i, policy in enumerate(policies)]
        with patch("workboard.evidence.fingerprint", wraps=fingerprint) as calls:
            self.assertTrue(all(item["current"] for item in catalog(self.root, self.suites)))
        self.assertEqual(4, calls.call_count)
        self.dll.write_bytes(b"changed after catalog")
        by_id = {item["id"]: item for item in catalog(self.root, self.suites)}
        self.assertTrue(all(by_id[r["id"]]["current"] for r in receipts[:3]))
        self.assertFalse(by_id[receipts[3]["id"]]["current"])

    def test_identical_assets_share_only_one_catalog_scan_and_next_call_is_fresh(self):
        self.record()
        self.record()
        with patch("workboard.evidence.fingerprint", wraps=fingerprint) as calls:
            self.assertTrue(all(item["current"] for item in catalog(self.root, self.suites)))
            self.assertEqual(1, calls.call_count)
            self.dll.write_bytes(b"changed after catalog")
            self.assertTrue(all(not item["current"] for item in catalog(self.root, self.suites)))
            self.assertEqual(2, calls.call_count)

    def test_changed_asset_policy_invalidates_historical_suite(self):
        receipt = self.record()
        self.suites["probe"] = self.spec([])
        self.assertIn("suite_changed", inspect(self.root, receipt, self.suites)["reasons"])

    def test_ordinary_inputs_keep_their_existing_build_output_exclusions(self):
        folder = self.root / "data/bin"
        folder.mkdir(parents=True)
        target = folder / "ignored.dat"
        before = fingerprint(self.root, ["data/"])
        target.write_bytes(b"ordinary build output")
        self.assertEqual(before, fingerprint(self.root, ["data/"]))
        self.assertEqual(fingerprint(self.root, ["source.txt"]), fingerprint(self.root, ["source.txt"], []))

    def test_unsafe_or_ambiguous_asset_policies_are_rejected(self):
        invalid = [None, ["oracle/"], [{"path": "../oracle/", "exclude_dirs": []}],
                   [{"path": "oracle/", "exclude_dirs": ["bin/obj"]}],
                   [{"path": "oracle/", "exclude_dirs": [], "extra": True}]]
        invalid += [[{"path": name, "exclude_dirs": []}] for name in
                    ("oracle/patched/bin", ".", "./", "oracle//bin/", "oracle/patched/bin//")]
        for policy in invalid:
            with self.subTest(policy=policy), self.assertRaises(ValueError):
                fingerprint(self.root, [], policy)
