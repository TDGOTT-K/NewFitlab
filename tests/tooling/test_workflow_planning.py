from support import BoardCase
from workboard.planning import work_options


class WorkflowPlanningTests(BoardCase):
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
