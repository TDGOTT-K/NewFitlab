import concurrent.futures
import json
import subprocess
import sys
import time

from support import BoardCase, Board, REPO
from workboard.model import load_plan, overlaps, packet
from workboard.report import dispatch_plan, report
from workboard.scope import check_scope
from workboard.evidence import run_suite


class CoordinationTests(BoardCase):
    def test_preparation_mode_never_dispatches_execution(self):
        self.plan["execution_enabled"] = False
        self.assertEqual([], self.board.ready(self.plan, self.tasks))
        self.assertEqual([], dispatch_plan(self.root, self.plan, self.tasks, self.board))
        with self.assertRaises(ValueError):
            self.board.claim(self.plan, self.tasks, "T1", "worker")

    def test_dependencies_are_unlocked_by_reviewed_output(self):
        self.tasks["T2"]["depends"] = ["T1"]
        self.assertEqual(["T1"], self.board.ready(self.plan, self.tasks))
        self.finish()
        self.assertEqual(["T2"], self.board.ready(self.plan, self.tasks))
        (self.root / "source.txt").write_text("changed", encoding="utf-8")
        self.assertNotIn("T2", self.board.ready(self.plan, self.tasks))

    def test_overlapping_paths_block_and_disjoint_paths_can_run(self):
        self.board.claim(self.plan, self.tasks, "T1", "worker")
        self.assertEqual(["T2"], self.board.ready(self.plan, self.tasks))
        self.tasks["T2"]["write"] = ["source.txt"]
        self.assertEqual([], self.board.ready(self.plan, self.tasks))
        self.assertTrue(overlaps("src/", "src/a.cs"))
        self.assertFalse(overlaps("src/a/", "src/ab/"))

    def test_two_concurrent_claimers_only_one_wins(self):
        def claim(owner):
            board = Board(self.root)
            try:
                return board.claim(self.plan, self.tasks, "T1", owner)["owner"]
            except ValueError:
                return None
            finally:
                board.close()
        with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
            results = list(pool.map(claim, ["a", "b"]))
        self.assertEqual(1, sum(x is not None for x in results))

    def test_expired_worker_is_not_silently_reassigned(self):
        token = self.board.claim(self.plan, self.tasks, "T1", "worker")
        self.board.db.execute("UPDATE claims SET expires=0")
        with self.assertRaises(ValueError):
            self.board.claim(self.plan, self.tasks, "T1", "new")
        self.board.recover("T1", "coordinator", "old worker terminated; checkout retained for inspection")
        new = self.board.claim(self.plan, self.tasks, "T1", "new")
        self.assertGreater(new["epoch"], token["epoch"])
        with self.assertRaises(ValueError):
            self.board.submit("T1", "worker", token["epoch"], {})

    def test_cannot_self_accept(self):
        token = self.board.claim(self.plan, self.tasks, "T1", "worker")
        self.board.submit("T1", "worker", token["epoch"], {})
        with self.assertRaises(ValueError):
            self.board.accept(self.tasks["T1"], "worker", [])

    def test_messages_and_claims_survive_coordinator_replacement(self):
        self.board.claim(self.plan, self.tasks, "T1", "worker")
        self.board.message("T1", "worker", "question", "shared contract needs clarification")
        reopened = Board(self.root)
        try:
            self.assertEqual("worker", reopened.claims()["T1"]["owner"])
            self.assertEqual("question", reopened.inbox()[0]["kind"])
            self.assertEqual([], reopened.inbox(after=1))
        finally:
            reopened.close()

    def test_cycle_unknown_dependency_and_unsafe_paths_are_rejected(self):
        self.tasks["T1"]["depends"] = ["T2"]
        self.tasks["T2"]["depends"] = ["T1"]
        self.save_plan()
        with self.assertRaises(ValueError):
            load_plan(self.root)
        self.tasks["T2"]["depends"] = ["missing"]
        self.save_plan()
        with self.assertRaises(ValueError):
            load_plan(self.root)
        self.tasks["T2"]["depends"] = []
        self.tasks["T1"]["write"] = ["../outside"]
        self.save_plan()
        with self.assertRaises(ValueError):
            load_plan(self.root)

    def test_read_packet_has_enforced_budget(self):
        self.tasks["T1"]["read_budget_bytes"] = 2
        with self.assertRaises(ValueError):
            packet(self.root, self.tasks["T1"])

    def test_scope_catches_committed_deletion_and_untracked_addition(self):
        base = self.git("rev-parse", "HEAD")
        (self.root / "card.md").unlink()
        self.git("add", "card.md")
        self.git("commit", "-qm", "forbidden deletion")
        (self.root / "new.txt").write_text("unexpected", encoding="utf-8")
        result = check_scope(self.root, self.tasks["T1"], base)
        self.assertFalse(result["passed"])
        self.assertEqual(["card.md", "new.txt"], result["outside_scope"])

    def test_new_session_can_report_unfinished_and_verified_separately(self):
        self.save_plan()
        self.finish()
        result = report(self.root, self.plan, self.tasks, self.board)
        self.assertEqual("integrated", result["tasks"][0]["state"])
        self.assertEqual("ready", result["tasks"][1]["state"])
        self.assertEqual("reviewer", result["tasks"][0]["acceptance"]["reviewer"])
        self.assertEqual(["T2"], result["ready"])

    def test_fresh_process_reads_status_as_utf8_on_windows(self):
        self.save_plan()
        payload = subprocess.check_output([sys.executable, str(REPO / "scripts/board.py"),
                                           "--root", str(self.root), "status"])
        result = json.loads(payload.decode("utf-8"))
        self.assertTrue(result["execution_enabled"])
        self.assertIn("当前文件", result["meaning"])

    def test_unmerged_commit_cannot_be_accepted_using_mainline_tests(self):
        base = self.git("rev-parse", "HEAD")
        token = self.board.claim(self.plan, self.tasks, "T1", "worker")
        self.git("checkout", "-qb", "worker")
        (self.root / "source.txt").write_text("new work", encoding="utf-8")
        self.git("add", "source.txt")
        self.git("commit", "-qm", "worker output")
        worker = self.git("rev-parse", "HEAD")
        self.git("checkout", "-q", "--detach", base)
        self.board.submit("T1", "worker", token["epoch"], {"head": worker, "base": base})
        with self.assertRaises(subprocess.CalledProcessError):
            self.board.accept(self.tasks["T1"], "reviewer", [])

    def test_missing_accepted_evidence_invalidates_verification(self):
        import sys
        spec = {"inputs": ["source.txt"], "command": [sys.executable, "-c", "print('ok')"],
                "timeout_seconds": 10}
        self.plan["suites"]["probe"] = spec
        self.tasks["T1"]["suites"] = ["probe"]
        result = run_suite(self.root, "probe", spec)
        token = self.board.claim(self.plan, self.tasks, "T1", "worker")
        self.board.submit("T1", "worker", token["epoch"], {"head": self.git("rev-parse", "HEAD")})
        self.board.accept(self.tasks["T1"], "reviewer", [result["id"]])
        self.assertTrue(self.board.accepted(self.tasks, self.plan)["T1"]["current"])
        (self.root / next(iter(result["artifacts"]))).unlink()
        self.assertFalse(self.board.accepted(self.tasks, self.plan)["T1"]["current"])
