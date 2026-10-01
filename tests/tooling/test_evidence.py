import sys

from support import BoardCase
from workboard.evidence import inspect, run_suite


class EvidenceTests(BoardCase):
    def spec(self, code="print('bounded check passed')"):
        return {"inputs": ["source.txt"], "command": [sys.executable, "-c", code], "timeout_seconds": 10}

    def test_content_change_invalidates_evidence_even_with_same_commit(self):
        spec = self.spec()
        result = run_suite(self.root, "probe", spec)
        self.assertTrue(result["passed"])
        self.assertTrue(inspect(self.root, result, {"probe": spec})["current"])
        (self.root / "source.txt").write_text("different", encoding="utf-8")
        self.assertIn("source_changed", inspect(self.root, result, {"probe": spec})["reasons"])

    def test_added_input_file_invalidates_evidence(self):
        spec = self.spec()
        spec["inputs"] = ["data/"]
        (self.root / "data").mkdir()
        result = run_suite(self.root, "probe", spec)
        (self.root / "data/new.txt").write_text("new", encoding="utf-8")
        self.assertFalse(inspect(self.root, result, {"probe": spec})["current"])

    def test_changed_log_invalidates_evidence(self):
        spec = self.spec()
        result = run_suite(self.root, "probe", spec)
        (self.root / next(iter(result["artifacts"]))).write_text("tampered", encoding="utf-8")
        self.assertFalse(inspect(self.root, result, {"probe": spec})["current"])

    def test_check_cannot_change_its_own_inputs(self):
        spec = self.spec("from pathlib import Path; Path('source.txt').write_text('changed')")
        result = run_suite(self.root, "probe", spec)
        self.assertFalse(result["passed"])
        self.assertFalse(result["checks"]["inputs_unchanged"])

    def test_zero_exit_without_tests_is_not_verification(self):
        spec = {**self.spec(), "min_tests": 1}
        result = run_suite(self.root, "probe", spec)
        self.assertFalse(result["passed"])

    def test_skipped_test_cannot_count_as_pass(self):
        xml = '<TestRun><Counters total="2" passed="1" failed="0" notExecuted="1"/></TestRun>'
        code = "from pathlib import Path; Path(r'{out}/fake.trx').write_text(" + repr(xml) + ")"
        result = run_suite(self.root, "probe", {**self.spec(code), "min_tests": 1})
        self.assertFalse(result["passed"])
        self.assertFalse(result["checks"]["no_skips"])

    def test_failing_command_preserves_nonzero_exit(self):
        result = run_suite(self.root, "probe", self.spec("raise SystemExit(7)"))
        self.assertEqual(7, result["exit_code"])
        self.assertFalse(result["passed"])

    def test_changed_suite_invalidates_old_pass(self):
        spec = self.spec()
        result = run_suite(self.root, "probe", spec)
        changed = {**spec, "timeout_seconds": 20}
        self.assertIn("suite_changed", inspect(self.root, result, {"probe": changed})["reasons"])
