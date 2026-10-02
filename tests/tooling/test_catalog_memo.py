import sys
from unittest.mock import patch

from support import BoardCase
from workboard.evidence import catalog, inspect, run_suite
from workboard.model import fingerprint, read_json, write_json


class CatalogMemoTests(BoardCase):
    def setUp(self):
        super().setUp()
        self.suites = {}

    def spec(self, inputs=None, code=None, timeout=10):
        if code is None:
            code = "from pathlib import Path; assert Path('source.txt').read_text() == 'original'"
        return {"inputs": ["source.txt"] if inputs is None else inputs,
                "command": [sys.executable, "-c", code], "timeout_seconds": timeout}

    def record(self, name="probe", spec=None):
        spec = self.spec() if spec is None else spec
        self.suites[name] = spec
        result = run_suite(self.root, name, spec)
        self.assertTrue(result["passed"])
        return result

    def scan(self):
        return {item["id"]: item for item in catalog(self.root, self.suites)}

    def assert_fresh_after_change(self, receipts, mutate, restore):
        with patch("workboard.evidence.fingerprint", wraps=fingerprint) as calls:
            self.assertTrue(all(item["current"] for item in self.scan().values()))
            self.assertEqual(1, calls.call_count)
            mutate()
            changed = self.scan()
            self.assertEqual(2, calls.call_count)
            for receipt in receipts:
                self.assertIn("source_changed", changed[receipt["id"]]["reasons"])
                self.assertFalse(changed[receipt["id"]]["current"])
            fresh = inspect(self.root, receipts[0], self.suites)
            self.assertIn("source_changed", fresh["reasons"])
            self.assertEqual(3, calls.call_count)
            restore()
            self.assertTrue(all(item["current"] for item in self.scan().values()))
            self.assertEqual(4, calls.call_count)

    def test_same_current_inputs_share_source_across_real_receipts_and_suites(self):
        first = self.record("first")
        second = self.record("first")
        spec = self.spec(code="from pathlib import Path; assert Path('source.txt').read_text() == 'original'; print(2)",
                         timeout=11)
        third = self.record("second", spec)
        self.assertNotEqual(first["suite_spec"], third["suite_spec"])
        with patch("workboard.evidence.fingerprint", wraps=fingerprint) as calls:
            result = self.scan()
        self.assertEqual(1, calls.call_count)
        self.assertEqual({first["id"], second["id"], third["id"]}, set(result))
        self.assertTrue(all(item["current"] for item in result.values()))

    def test_different_current_inputs_are_scanned_separately(self):
        self.record("first")
        (self.root / "other.txt").write_text("other", encoding="utf-8")
        spec = self.spec(["other.txt"], "from pathlib import Path; assert Path('other.txt').read_text() == 'other'")
        self.record("second", spec)
        with patch("workboard.evidence.fingerprint", wraps=fingerprint) as calls:
            result = self.scan()
        self.assertEqual(2, calls.call_count)
        self.assertTrue(all(item["current"] for item in result.values()))

    def test_input_key_preserves_exact_order(self):
        (self.root / "other.txt").write_text("pinned other input", encoding="utf-8")
        self.record("first", self.spec(["source.txt", "other.txt"]))
        self.record("second", self.spec(["other.txt", "source.txt"]))
        with patch("workboard.evidence.fingerprint", wraps=fingerprint) as calls:
            result = self.scan()
        self.assertEqual(2, calls.call_count)
        self.assertTrue(all(item["current"] for item in result.values()))

    def test_empty_inputs_are_a_valid_local_memo_key(self):
        spec = self.spec([], "assert 1 + 1 == 2")
        self.record(spec=spec)
        self.record(spec=spec)
        with patch("workboard.evidence.fingerprint", wraps=fingerprint) as calls:
            self.assertTrue(all(item["current"] for item in self.scan().values()))
        self.assertEqual(1, calls.call_count)

    def test_standalone_inspect_recalculates_every_time(self):
        receipt = self.record()
        with patch("workboard.evidence.fingerprint", wraps=fingerprint) as calls:
            self.assertTrue(inspect(self.root, receipt, self.suites)["current"])
            (self.root / "source.txt").write_text("changed", encoding="utf-8")
            self.assertIn("source_changed", inspect(self.root, receipt, self.suites)["reasons"])
        self.assertEqual(2, calls.call_count)

    def test_source_and_ordinary_asset_changes_invalidate_next_call(self):
        folder = self.root / "data"
        folder.mkdir()
        asset = folder / "seed.bin"
        asset.write_bytes(b"ordinary pinned input")
        added = folder / "added.bin"
        source = self.root / "source.txt"
        spec = self.spec(["source.txt", "data/"])
        receipts = [self.record(spec=spec), self.record(spec=spec)]
        operations = [(lambda: source.write_text("changed", encoding="utf-8"),
                       lambda: source.write_text("original", encoding="utf-8")),
                      (lambda: added.write_bytes(b"ordinary added input"), added.unlink),
                      (asset.unlink, lambda: asset.write_bytes(b"ordinary pinned input"))]
        for mutate, restore in operations:
            with self.subTest(operation=mutate):
                self.assert_fresh_after_change(receipts, mutate, restore)

    def test_declared_ignored_machine_asset_changes_invalidate_next_call(self):
        scope = "tests/NEngine.Tests/Fixtures/Native/"
        folder = self.root / scope / "bin"
        folder.mkdir(parents=True)
        asset = folder / "seed.bin"
        asset.write_bytes(b"machine pinned input")
        added = folder / "added.bin"
        (self.root / ".gitignore").write_text("evidence/\n**/bin/\n", encoding="utf-8")
        self.tasks["T1"]["machine_read"] = [scope]
        self.save_plan()
        code = "from pathlib import Path; assert Path(" + repr(scope + "bin/seed.bin")
        code += ").read_bytes() == b'machine pinned input'"
        spec = self.spec(["tests/"], code)
        receipts = [self.record(spec=spec), self.record(spec=spec)]
        operations = [(lambda: asset.write_bytes(b"machine changed input"),
                       lambda: asset.write_bytes(b"machine pinned input")),
                      (lambda: added.write_bytes(b"machine added input"), added.unlink),
                      (asset.unlink, lambda: asset.write_bytes(b"machine pinned input"))]
        for mutate, restore in operations:
            with self.subTest(operation=mutate):
                self.assert_fresh_after_change(receipts, mutate, restore)

    def test_artifact_hash_and_missing_file_are_checked_per_receipt(self):
        good, bad = self.record(), self.record()
        artifact = next(iter(bad["artifacts"]))
        path = self.root / artifact
        original = path.read_bytes()
        for mutate in (lambda: path.write_bytes(b"changed proof output"), path.unlink):
            with self.subTest(operation=mutate):
                mutate()
                with patch("workboard.evidence.fingerprint", wraps=fingerprint) as calls:
                    result = self.scan()
                self.assertEqual(1, calls.call_count)
                self.assertTrue(result[good["id"]]["current"])
                self.assertFalse(result[bad["id"]]["current"])
                self.assertIn("artifact_missing_or_changed:" + artifact, result[bad["id"]]["reasons"])
                path.write_bytes(original)

    def test_spec_passed_and_each_check_are_validated_per_receipt(self):
        good, bad = self.record(), self.record()
        path = self.root / "evidence" / bad["id"] / "result.json"
        original = read_json(path)
        operations = [("suite_changed", lambda r: r["suite_spec"].update(timeout_seconds=11)),
                      ("failed", lambda r: r.update(passed=False)),
                      ("failed", lambda r: r["checks"].update(exit_zero=False))]
        for reason, mutate in operations:
            with self.subTest(reason=reason, operation=mutate):
                changed = read_json(path)
                mutate(changed)
                write_json(path, changed)
                with patch("workboard.evidence.fingerprint", wraps=fingerprint) as calls:
                    result = self.scan()
                self.assertEqual(1, calls.call_count)
                self.assertTrue(result[good["id"]]["current"])
                self.assertFalse(result[bad["id"]]["current"])
                self.assertIn(reason, result[bad["id"]]["reasons"])
                write_json(path, original)

    def test_current_inputs_are_used_even_for_changed_historical_spec(self):
        old = self.record("first")
        good = self.record("second")
        (self.root / "extra.txt").write_text("newly required input", encoding="utf-8")
        self.suites["first"] = self.spec(["source.txt", "extra.txt"])
        with patch("workboard.evidence.fingerprint", wraps=fingerprint) as calls:
            result = self.scan()
        self.assertEqual(2, calls.call_count)
        self.assertTrue(result[good["id"]]["current"])
        self.assertIn("suite_changed", result[old["id"]]["reasons"])
        self.assertIn("source_changed", result[old["id"]]["reasons"])

    def test_unknown_suite_remains_stale_without_skipping_artifacts(self):
        receipt = self.record("removed")
        artifact = next(iter(receipt["artifacts"]))
        (self.root / artifact).unlink()
        self.suites = {}
        with patch("workboard.evidence.fingerprint", wraps=fingerprint) as calls:
            result = self.scan()[receipt["id"]]
        self.assertEqual(0, calls.call_count)
        self.assertFalse(result["current"])
        self.assertIn("suite_changed", result["reasons"])
        self.assertIn("artifact_missing_or_changed:" + artifact, result["reasons"])

    def test_run_suite_before_and_after_do_not_share_a_memo(self):
        code = "from pathlib import Path; Path('source.txt').write_text('changed'); "
        code += "assert Path('source.txt').read_text() == 'changed'"
        with patch("workboard.evidence.fingerprint", wraps=fingerprint) as calls:
            result = run_suite(self.root, "mutation", self.spec(code=code))
        self.assertEqual(2, calls.call_count)
        self.assertEqual(0, result["exit_code"])
        self.assertFalse(result["checks"]["inputs_unchanged"])
        self.assertFalse(result["passed"])
