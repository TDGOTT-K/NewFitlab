import json
import sys
import unittest
from pathlib import Path
from unittest.mock import MagicMock, patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import check_handoff as handoff


class HandoffRequestScopeTests(unittest.TestCase):
    def test_original_root_and_narrow_directories_are_supported(self):
        for scope in ("docs/requests/T179/", "docs/requests/T179/production/",
                      "docs/requests/T179/testing/", "docs/requests/T179/testing/receipts/"):
            with self.subTest(scope=scope):
                self.assertTrue(handoff.has_request_directory("T179", [scope]))

    def test_directory_declaration_is_required_without_physical_existence_check(self):
        with patch.object(Path, "exists", side_effect=AssertionError("must not inspect disk")), \
                patch.object(Path, "is_dir", side_effect=AssertionError("must not inspect disk")):
            self.assertTrue(handoff.has_request_directory("T179", ["docs/requests/T179/new-evidence/"]))
        for writes in ([], ["src/"], ["docs/requests/T179"], ["docs/requests/T179/testing"],
                       ["docs/requests/T179/testing/verdict.md"]):
            with self.subTest(writes=writes):
                self.assertFalse(handoff.has_request_directory("T179", writes))

    def test_other_tasks_prefix_collisions_and_siblings_are_rejected(self):
        for scope in ("docs/requests/T178/", "docs/requests/T1790/", "docs/requests/T179-other/",
                      "docs/requests/", "docs/requests/T179testing/", "other/docs/requests/T179/"):
            with self.subTest(scope=scope):
                self.assertFalse(handoff.has_request_directory("T179", [scope]))

    def test_traversal_absolute_and_foreign_separator_paths_are_rejected(self):
        for scope in ("docs/requests/T179/../T178/", "docs/requests/T179/testing/../../T178/",
                      "docs/requests/T179/../../../", "/docs/requests/T179/",
                      "D:/docs/requests/T179/", "D:docs/requests/T179/",
                      "docs\\requests\\T179/", "//server/docs/requests/T179/"):
            with self.subTest(scope=scope):
                self.assertFalse(handoff.has_request_directory("T179", [scope]))

    def test_task_id_cannot_redefine_request_root(self):
        for task_id in ("", ".", "..", "T179/testing", "T179/../T178", "/T179", "D:T179", "T179\\x"):
            with self.subTest(task_id=task_id):
                self.assertFalse(handoff.has_request_directory(task_id, ["docs/requests/" + task_id + "/"]))

    def test_existing_case_insensitive_scope_convention_is_preserved(self):
        self.assertTrue(handoff.has_request_directory("T179", ["DOCS/REQUESTS/t179/Testing/"]))

    def test_actual_enrolled_pair_is_narrow_and_does_not_grant_root(self):
        plan = json.loads((ROOT / "docs/plan/tasks.json").read_text(encoding="utf-8-sig"))
        task = next(task for task in plan["tasks"] if task["id"] == "T179")
        writes = task["write"]
        self.assertNotIn("docs/requests/T179/", writes)
        self.assertIn("docs/requests/T179/production/", writes)
        self.assertIn("docs/requests/T179/testing/", writes)
        self.assertTrue(handoff.has_request_directory("T179", writes))

    def check_fixture(self, writes):
        requirements = {"capabilities": [{"id": "R%02d" % i, "state": "not_accepted",
                                          "preparatory_tasks": []} for i in range(1, 28)]}
        task = {"kind": "execution", "outputs": ["unused-output"], "suites": ["handoff"],
                "card": "tools/check_handoff.py", "write": writes}
        plan = {"execution_enabled": True, "suites": {}}
        ledger = {"mode": "execution", "preparation": [{"id": "T%03d" % i} for i in (10, 20, 30, 40)]}
        board = MagicMock()
        with patch.object(handoff, "load_plan", return_value=(plan, {"T179": task})), \
                patch.object(handoff, "read_json", side_effect=[requirements, ledger]), \
                patch.object(handoff, "catalog", return_value=[]), \
                patch.object(handoff, "packet", return_value={"bytes": 1}), \
                patch.object(handoff, "Board", return_value=board) as constructor, \
                patch.object(handoff, "coordinator_packet", return_value={
                    "requires_original_preparer": False, "reading": {"bytes": 1}}) as coordinator, \
                patch("builtins.print"):
            if handoff.has_request_directory("T179", writes):
                handoff.check(None)
                constructor.assert_called_once_with(handoff.ROOT)
                coordinator.assert_called_once()
                board.close.assert_called_once()
            else:
                with self.assertRaisesRegex(AssertionError, "T179 has no own request directory"):
                    handoff.check(None)
                constructor.assert_not_called()
                coordinator.assert_not_called()

    def test_full_check_uses_narrow_declaration_and_continues_to_coordinator(self):
        self.check_fixture(["docs/requests/T179/production/", "docs/requests/T179/testing/"])

    def test_full_check_keeps_own_evidence_obligation_before_board_access(self):
        self.check_fixture(["docs/requests/T178/", "docs/requests/T179/testing/verdict.md"])


if __name__ == "__main__":
    unittest.main()
