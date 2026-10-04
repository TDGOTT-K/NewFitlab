import json
import os
import sys
from unittest.mock import patch

from support import BoardCase
from workboard.evidence import catalog, run_suite
from workboard.model import AssetDiscovery


class AcceptanceStaleProofTests(BoardCase):
    def test_real_artifact_loss_blocks_acceptance_and_restoration_requires_real_inputs_again(self):
        self.finish()
        self.tasks["T1"]["suites"] = ["build"]
        self.plan["suites"] = {"build": {"inputs": ["source.txt"],
                                       "command": [sys.executable, "-c", "assert 2 + 2 == 4"],
                                       "timeout_seconds": 10}}
        self.save_plan()
        receipt = run_suite(self.root, "build", self.plan["suites"]["build"])
        self.assertTrue(receipt["passed"])
        self.board.accept(self.tasks["T1"], "reviewer", [receipt["id"]])
        log = self.root / next(name for name in receipt["artifacts"] if name.endswith("output.log"))
        saved = log.read_bytes()
        with patch.object(self.board, "input_stamp", wraps=self.board.input_stamp) as hashes:
            before = self.board.accepted(self.tasks, self.plan,
                                         evidence=catalog(self.root, self.plan["suites"]))["T1"]
            self.assertTrue(before["current"])
            self.assertEqual(1, hashes.call_count)
            log.unlink()
            evidence = catalog(self.root, self.plan["suites"])
            self.assertIn("artifact_missing_or_changed:" + log.relative_to(self.root).as_posix(),
                          evidence[0]["reasons"])
            after = self.board.accepted(self.tasks, self.plan, evidence=evidence)["T1"]
            self.assertFalse(after["current"])
            self.assertEqual(1, hashes.call_count)
            self.assertEqual({k: v for k, v in before.items() if k != "current"},
                             {k: v for k, v in after.items() if k != "current"})
            log.write_bytes(saved)
            self.assertTrue(self.board.accepted(self.tasks, self.plan,
                                                evidence=catalog(self.root, self.plan["suites"]))["T1"]["current"])
            self.assertEqual(2, hashes.call_count)

    def accepted_row(self, proof):
        self.finish()
        self.board.db.execute("UPDATE acceptances SET evidence=? WHERE task='T1'", (json.dumps(proof),))
        return self.board.accepted(self.tasks)["T1"]

    def proofs(self):
        return [{"id": "build-one", "suite": "build", "current": True},
                {"id": "dotnet-one", "suite": "dotnet", "current": True}]

    def test_invalid_proofs_keep_the_row_stale_without_rehashing_task_inputs(self):
        original = self.accepted_row(["build-one", "dotnet-one"])
        self.tasks["T1"]["suites"] = ["build", "dotnet"]
        cases = [[], [{"id": "build-one", "suite": "build", "current": True}],
                 [{"id": "build-one", "suite": "build", "current": False}, self.proofs()[1]],
                 [{"id": "build-one", "suite": "tooling", "current": True}, self.proofs()[1]]]
        for evidence in cases:
            with self.subTest(evidence=evidence), patch.object(self.board, "input_stamp") as hashes:
                actual = self.board.accepted(self.tasks, self.plan, evidence=evidence)["T1"]
                hashes.assert_not_called()
                self.assertFalse(actual["current"])
                self.assertEqual({k: v for k, v in original.items() if k != "current"},
                                 {k: v for k, v in actual.items() if k != "current"})
        self.board.db.execute("UPDATE acceptances SET evidence=? WHERE task='T1'",
                              (json.dumps(["build-one", "dotnet-one", "failed-extra"]),))
        evidence = self.proofs() + [{"id": "failed-extra", "suite": "build", "current": False}]
        with patch.object(self.board, "input_stamp") as hashes:
            self.assertFalse(self.board.accepted(self.tasks, self.plan, evidence=evidence)["T1"]["current"])
            hashes.assert_not_called()

    def test_current_proofs_still_read_changed_bytes_even_with_original_mtime(self):
        self.accepted_row(["build-one", "dotnet-one"])
        self.tasks["T1"]["suites"] = ["build", "dotnet"]
        source = self.root / "source.txt"
        saved = source.stat()
        with AssetDiscovery(self.root) as discovery, patch.object(
                self.board, "input_stamp", wraps=self.board.input_stamp) as hashes:
            self.assertTrue(self.board.accepted(self.tasks, self.plan, evidence=self.proofs(),
                                                discovery=discovery)["T1"]["current"])
            source.write_bytes(b"modified")
            os.utime(source, ns=(saved.st_atime_ns, saved.st_mtime_ns))
            self.assertFalse(self.board.accepted(self.tasks, self.plan, evidence=self.proofs(),
                                                 discovery=discovery)["T1"]["current"])
            self.assertEqual(2, hashes.call_count)

    def test_current_proofs_still_reject_missing_machine_material(self):
        fixture = self.root / "tests/fixtures/seed.json"
        fixture.parent.mkdir(parents=True)
        fixture.write_bytes(b"{}")
        self.tasks["T1"]["machine_read"] = ["tests/fixtures/seed.json"]
        self.accepted_row(["build-one", "dotnet-one"])
        self.tasks["T1"]["suites"] = ["build", "dotnet"]
        fixture.unlink()
        with patch.object(self.board, "input_stamp", wraps=self.board.input_stamp) as hashes:
            self.assertFalse(self.board.accepted(self.tasks, self.plan, evidence=self.proofs())["T1"]["current"])
            self.assertEqual(1, hashes.call_count)

    def test_without_plan_and_empty_legacy_proofs_still_hash_real_inputs(self):
        self.accepted_row(["missing-proof"])
        with patch.object(self.board, "input_stamp", wraps=self.board.input_stamp) as hashes:
            self.assertTrue(self.board.accepted(self.tasks)["T1"]["current"])
            self.assertEqual(1, hashes.call_count)
        self.board.db.execute("UPDATE acceptances SET evidence='[]' WHERE task='T1'")
        with patch.object(self.board, "input_stamp", wraps=self.board.input_stamp) as hashes:
            self.assertTrue(self.board.accepted(self.tasks, self.plan, evidence=[])["T1"]["current"])
            (self.root / "source.txt").write_bytes(b"modified")
            self.assertFalse(self.board.accepted(self.tasks, self.plan, evidence=[])["T1"]["current"])
            self.assertEqual(2, hashes.call_count)
