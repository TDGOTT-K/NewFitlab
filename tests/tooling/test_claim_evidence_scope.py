import concurrent.futures
import os
import sys

from support import Board, BoardCase
from workboard.evidence import run_suite
from workboard.model import write_json


class ClaimEvidenceScopeTests(BoardCase):
    def accept_dependency(self):
        spec = {"inputs": ["source.txt"], "command": [sys.executable, "-c", "assert 2 + 2 == 4"],
                "timeout_seconds": 10}
        self.plan["suites"] = {"probe": spec}
        self.tasks["T1"]["suites"] = ["probe"]
        self.tasks["T2"]["depends"] = ["T1"]
        self.save_plan()
        self.git("add", "docs/plan")
        self.git("commit", "-qm", "pin suites")
        self.finish()
        result = run_suite(self.root, "probe", spec)
        self.board.accept(self.tasks["T1"], "reviewer", [result["id"]])
        return result

    def noise(self):
        path = self.root / "evidence/unrelated/result.json"
        path.parent.mkdir(parents=True)
        path.write_text("not a valid receipt", encoding="utf-8")

    def test_independent_candidate_never_reads_unrelated_history(self):
        self.noise()
        token = self.board.claim(self.plan, self.tasks, "T1", "worker")
        self.assertEqual(1, token["epoch"])
        self.assertEqual("running", self.board.claims()["T1"]["state"])

    def test_dependency_checks_only_its_exact_proofs(self):
        self.accept_dependency()
        self.noise()
        token = self.board.claim(self.plan, self.tasks, "T2", "worker")
        self.assertEqual("T2", token["task"])

    def test_same_size_and_mtime_source_change_still_blocks_dependency(self):
        self.accept_dependency()
        path = self.root / "source.txt"
        before = path.stat()
        path.write_bytes(b"modified")
        self.assertEqual(before.st_size, path.stat().st_size)
        os.utime(path, ns=(before.st_atime_ns, before.st_mtime_ns))
        self.assertEqual(before.st_mtime_ns, path.stat().st_mtime_ns)
        with self.assertRaisesRegex(ValueError, "gated, dependent"):
            self.board.claim(self.plan, self.tasks, "T2", "worker")
        self.assertNotIn("T2", self.board.claims())

    def test_missing_receipt_or_artifact_blocks_dependency(self):
        result = self.accept_dependency()
        receipt = self.root / "evidence" / result["id"] / "result.json"
        contents = receipt.read_bytes()
        receipt.unlink()
        with self.assertRaisesRegex(ValueError, "gated, dependent"):
            self.board.claim(self.plan, self.tasks, "T2", "worker")
        receipt.write_bytes(contents)
        (self.root / next(iter(result["artifacts"]))).unlink()
        with self.assertRaisesRegex(ValueError, "gated, dependent"):
            self.board.claim(self.plan, self.tasks, "T2", "worker")
        self.assertNotIn("T2", self.board.claims())

    def test_changed_or_missing_required_suite_blocks_dependency(self):
        self.accept_dependency()
        original = self.plan["suites"]["probe"]["timeout_seconds"]
        self.plan["suites"]["probe"]["timeout_seconds"] = original + 1
        with self.assertRaisesRegex(ValueError, "gated, dependent"):
            self.board.claim(self.plan, self.tasks, "T2", "worker")
        self.plan["suites"]["probe"]["timeout_seconds"] = original
        self.tasks["T1"]["suites"].append("missing")
        with self.assertRaisesRegex(ValueError, "gated, dependent"):
            self.board.claim(self.plan, self.tasks, "T2", "worker")

    def test_all_active_paths_remain_visible_to_claim(self):
        self.board.claim(self.plan, self.tasks, "T1", "worker")
        self.tasks["T2"]["write"] = ["source.txt"]
        with self.assertRaisesRegex(ValueError, "gated, dependent"):
            self.board.claim(self.plan, self.tasks, "T2", "other")
        self.assertNotIn("T2", self.board.claims())

    def test_two_connections_competing_for_last_slot_only_one_wins(self):
        self.plan["max_workers"] = 1

        def claim(task_id):
            board = Board(self.root)
            try:
                return board.claim(self.plan, self.tasks, task_id, task_id)
            except ValueError:
                return None
            finally:
                board.close()

        with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
            results = list(pool.map(claim, ["T1", "T2"]))
        self.assertEqual(1, sum(result is not None for result in results))

    def test_preparation_dependency_retains_current_suite_fallback(self):
        self.tasks["T1"]["kind"] = "preparation"
        self.tasks["T1"]["suites"] = ["probe"]
        self.tasks["T2"]["depends"] = ["T1"]
        spec = {"inputs": ["source.txt"], "command": [sys.executable, "-c", "assert 2 + 2 == 4"],
                "timeout_seconds": 10}
        self.plan["suites"] = {"probe": spec}
        write_json(self.root / "LEDGER.json", {"preparation": [{"id": "T1", "state": "verified"}]})
        with self.assertRaisesRegex(ValueError, "gated, dependent"):
            self.board.claim(self.plan, self.tasks, "T2", "worker")
        result = run_suite(self.root, "probe", spec)
        self.assertTrue(result["passed"])
        self.assertEqual("T2", self.board.claim(self.plan, self.tasks, "T2", "worker")["task"])
