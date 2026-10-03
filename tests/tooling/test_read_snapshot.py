import os
from unittest.mock import patch

from support import BoardCase, Board
from workboard.coordinator import coordinator_packet
from workboard.evidence import catalog, run_suite
from workboard.model import write_json


class ReadSnapshotTests(BoardCase):
    def setup_coordinator(self):
        self.save_plan()
        write_json(self.root / "docs/plan/coordinator.json", {
            "requires_original_preparer": False, "read": ["card.md"], "role_card": "card.md",
            "read_budget_bytes": 10000, "first_wave_priority": ["T1", "T2"]
        })

    def accept_two_tasks(self):
        tokens = {key: self.board.claim(self.plan, self.tasks, key, "worker") for key in self.tasks}
        base = self.git("rev-parse", "HEAD")
        (self.root / "source.txt").write_text("changed", encoding="utf-8")
        (self.root / "second.txt").write_text("second", encoding="utf-8")
        self.git("add", "source.txt", "second.txt")
        self.git("commit", "-qm", "bounded worker artifacts")
        head = self.git("rev-parse", "HEAD")
        # Each original artifact has its own exact task scope and base.
        self.tasks["T1"]["write"] = ["source.txt", "second.txt"]
        self.tasks["T2"]["write"] = ["source.txt", "second.txt"]
        for key in self.tasks:
            self.board.submit(key, "worker", tokens[key]["epoch"], {"base": base, "head": head})
            self.board.accept(self.tasks[key], "reviewer", [])

    def test_accepted_file_hashing_does_not_hold_a_sqlite_read_lock(self):
        self.accept_two_tasks()
        other = Board(self.root)
        other.db.execute("PRAGMA busy_timeout=100")
        original = self.board.input_stamp
        writes = []

        def during_hash(task):
            other.message(task["id"], "other-worker", "handoff", "real independent connection write")
            cursor = other.inbox(0)[-1]["seq"]
            other.checkpoint_coordinator("other-coordinator", cursor, "real commit during fingerprint")
            writes.append(cursor)
            return original(task)

        try:
            with patch.object(self.board, "input_stamp", side_effect=during_hash):
                result = self.board.accepted(self.tasks)
            self.assertTrue(all(row["current"] for row in result.values()))
            self.assertEqual([1, 2], writes)
            self.assertEqual(2, self.board.coordinator_state()["cursor"])
            self.assertEqual(2, len(self.board.inbox(0)))
        finally:
            other.close()

    def test_response_scans_catalog_and_acceptance_once_without_cross_response_cache(self):
        self.setup_coordinator()
        self.accept_two_tasks()
        with patch("workboard.coordinator.catalog", wraps=catalog) as scans, \
                patch("workboard.store.catalog", wraps=catalog) as redundant, \
                patch.object(self.board, "accepted", wraps=self.board.accepted) as accepted:
            first = coordinator_packet(self.root, self.plan, self.tasks, self.board)
            self.assertEqual([], first["ready"])
            self.assertEqual(1, scans.call_count)
            self.assertEqual(0, redundant.call_count)
            self.assertEqual(1, accepted.call_count)
            source = self.root / "source.txt"
            stamp = source.stat()
            source.write_text("altered", encoding="utf-8")
            os.utime(source, ns=(stamp.st_atime_ns, stamp.st_mtime_ns))
            second = coordinator_packet(self.root, self.plan, self.tasks, self.board)
            self.assertEqual([], second["ready"])
            self.assertEqual(["T1", "T2"], second["revalidation_required"])
            self.assertEqual(2, scans.call_count)
            self.assertEqual(0, redundant.call_count)
            self.assertEqual(2, accepted.call_count)

    def test_supplied_catalog_is_local_and_next_response_checks_artifact_content(self):
        self.setup_coordinator()
        import sys
        spec = {"inputs": ["source.txt"], "command": [sys.executable, "-c", "print('real evidence')"],
                "timeout_seconds": 10}
        self.plan["suites"] = {"probe": spec}
        result = run_suite(self.root, "probe", spec)
        evidence = catalog(self.root, self.plan["suites"])
        with patch("workboard.coordinator.catalog", wraps=catalog) as scans:
            first = coordinator_packet(self.root, self.plan, self.tasks, self.board, evidence=evidence)
            self.assertTrue(first["evidence"]["probe"]["current"])
            self.assertEqual(0, scans.call_count)
            artifact = self.root / next(iter(result["artifacts"]))
            stamp = artifact.stat()
            artifact.write_bytes(b"changed artifact")
            os.utime(artifact, ns=(stamp.st_atime_ns, stamp.st_mtime_ns))
            second = coordinator_packet(self.root, self.plan, self.tasks, self.board)
            self.assertFalse(second["evidence"]["probe"]["current"])
            self.assertEqual(1, scans.call_count)
