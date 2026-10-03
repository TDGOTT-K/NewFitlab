from support import BoardCase
from workboard.report import dispatch_plan
from workboard.model import packet


class ReadyLifecycleTests(BoardCase):
    def test_stale_accepted_work_is_not_redispatched_and_dependency_stays_blocked(self):
        self.tasks["T2"]["depends"] = ["T1"]
        self.finish()
        (self.root / "source.txt").write_text("changed by later work", encoding="utf-8")
        self.assertFalse(self.board.accepted(self.tasks, self.plan)["T1"]["current"])
        self.assertEqual([], self.board.ready(self.plan, self.tasks))
        self.assertEqual([], dispatch_plan(self.root, self.plan, self.tasks, self.board))

    def test_stale_evidence_does_not_block_independent_work(self):
        self.finish()
        (self.root / "source.txt").write_text("changed by later work", encoding="utf-8")
        self.assertEqual(["T2"], self.board.ready(self.plan, self.tasks))

    def test_historical_card_is_not_launched_in_a_new_clone_and_has_no_growing_read_pack(self):
        self.tasks["T1"]["lifecycle"] = "historical"
        self.tasks["T1"]["read_budget_bytes"] = 100
        self.tasks["T1"]["read"] = ["source.txt"]
        (self.root / "source.txt").write_text("new unrelated code" * 1000, encoding="utf-8")
        reading = packet(self.root, self.tasks["T1"])
        self.assertTrue(reading["historical"])
        self.assertFalse(reading["launchable"])
        self.assertEqual(["card.md"], reading["files"])
        self.assertEqual(["T2"], self.board.ready(self.plan, self.tasks))
