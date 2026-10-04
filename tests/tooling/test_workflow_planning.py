from support import BoardCase
from workboard.planning import work_options
from workboard.report import dispatch_plan
from unittest.mock import Mock


class WorkflowPlanningTests(BoardCase):
    def test_paused_dispatch_does_not_scan_evidence_or_claims(self):
        board = Mock()
        board.claims.side_effect = AssertionError("Paused dispatch read claims")
        board.ready.side_effect = AssertionError("Paused dispatch scanned historical proofs")
        self.plan["execution_enabled"] = False
        self.assertEqual([], dispatch_plan(self.root, self.plan, self.tasks, board))
        board.claims.assert_not_called()
        board.ready.assert_not_called()

    def test_historical_return_stays_visible_for_review_without_redispatch(self):
        self.tasks["T1"]["lifecycle"] = "historical"
        claims = {"T1": {"state": "submitted", "expires": 0}}
        result = work_options(self.plan, self.tasks, claims, {})
        self.assertEqual("review_return", result["ongoing"][0]["next"])
        self.assertEqual("T1", result["ongoing"][0]["task"])
        self.assertEqual(["T2"], result["parallel_batch"])
        claims["T1"]["state"] = "released"
        result = work_options(self.plan, self.tasks, claims, {})
        self.assertEqual([], result["ongoing"])
        self.assertNotIn("T1", result["runnable_candidates"])

    def test_paused_authorization_is_distinct_from_real_dependencies(self):
        self.plan["execution_enabled"] = False
        result = work_options(self.plan, self.tasks, {}, {})
        self.assertEqual("paused", result["authorization"])
        self.assertEqual([], result["parallel_batch"])
        self.assertEqual(["T1", "T2"], result["parallel_after_resume"])
        self.assertEqual([], result["hard_waits"])
        self.tasks["T2"]["depends"] = ["T1"]
        result = work_options(self.plan, self.tasks, {}, {"T1": {"current": False}})
        self.assertEqual("dependency_evidence", result["hard_waits"][0]["reasons"][0]["kind"])

    def test_parallel_batch_respects_paths_priority_slots_and_blocked_owners(self):
        self.tasks["T2"]["write"] = ["source.txt"]
        result = work_options(self.plan, self.tasks, {}, {}, ["T2", "T1"])
        self.assertEqual(["T2"], result["parallel_batch"])
        claims = {"T1": {"state": "blocked", "expires": 0}}
        result = work_options(self.plan, self.tasks, claims, {})
        self.assertEqual([], result["parallel_batch"])
        self.assertEqual("write_conflict", result["hard_waits"][0]["reasons"][0]["kind"])
        self.assertEqual("inspect_failure_before_recovery", result["ongoing"][0]["next"])
        self.tasks["T2"]["write"] = ["second.txt"]
        self.plan["max_workers"] = 1
        result = work_options(self.plan, self.tasks, {"T1": {"state": "running", "expires": 0}}, {})
        self.assertEqual(["T2"], result["runnable_candidates"])
        self.assertEqual([], result["parallel_batch"])
        self.assertEqual(0, result["available_slots"])
