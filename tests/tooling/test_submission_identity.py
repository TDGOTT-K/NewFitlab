import json
import subprocess
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

from support import BoardCase
from workboard.dispatch import launch, poll
from workboard.integration import review_packet, verify_integration
from workboard.model import git, read_json, write_json
from workboard.store import Board


class SubmissionIdentityTests(BoardCase):
    def launch_worker(self):
        # Reuse the transport suite's offline wrapper; Git/worktree/SQLite remain real.
        proxy = SimpleNamespace(Popen=lambda *a, **k: SimpleNamespace(pid=112233),
                                STDOUT=subprocess.STDOUT,
                                CREATE_NO_WINDOW=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        with patch("workboard.dispatch.subprocess", proxy):
            request = launch(self.root, self.plan, self.tasks, self.board, "T1")
        self.worktree = Path(request["worktree"])
        self.run = Path(request["prompt"]).parent
        self.request_bytes = (self.run / "request.json").read_bytes()
        self.running = self.board.claims()["T1"]
        (self.worktree / "source.txt").write_text("real worker output\n", encoding="utf-8")
        git(self.worktree, "add", "source.txt")
        git(self.worktree, "commit", "-qm", "worker output")
        self.head = git(self.worktree, "rev-parse", "HEAD")
        self.assertNotEqual(request["base"], self.head)
        return request

    def submit_from_worker(self, request, details):
        linked = Board(self.worktree)
        try:
            self.assertEqual(self.board.path.resolve(), linked.path.resolve())
            linked.submit("T1", request["claim"]["owner"], request["claim"]["epoch"], details)
        finally:
            linked.close()

    def assert_request_unchanged(self, request):
        self.assertEqual(self.request_bytes, (self.run / "request.json").read_bytes())
        self.assertEqual(request, read_json(self.run / "request.json"))

    def assert_rejected(self, request, details, message):
        # Caller-owned failure input survives; the transaction leaves the entire row intact.
        path = self.run / "rejected-submit.json"
        write_json(path, details)
        rejected_bytes = path.read_bytes()
        with self.assertRaisesRegex(ValueError, message):
            self.submit_from_worker(request, read_json(path))
        self.assertEqual(self.running, self.board.claims()["T1"])
        self.assertEqual(rejected_bytes, path.read_bytes())
        self.assert_request_unchanged(request)

    def test_missing_head_and_commit_alias_reject_without_changing_running_claim(self):
        request = self.launch_worker()
        for details in ({}, {"commit": self.head}, {"head": None}, {"head": ""}, {"head": " \t"},
                        {"head": 123}, {"head": False}, {"head": [self.head]}, []):
            with self.subTest(details=details):
                self.assert_rejected(request, details, "explicit nonempty head")
        self.submit_from_worker(request, {"head": self.head, "conclusion": "corrected in same epoch"})
        row = self.board.claims()["T1"]
        self.assertEqual("submitted", row["state"])
        self.assertEqual(self.running["epoch"], row["epoch"])
        self.assertEqual({**request, "head": self.head, "conclusion": "corrected in same epoch"},
                         json.loads(row["details"]))

    def test_every_original_request_field_rejects_conflicts_before_state_change(self):
        request = self.launch_worker()
        for key, value in request.items():
            conflict = {"changed": value} if not isinstance(value, dict) else {**value, "changed": True}
            with self.subTest(field=key):
                self.assert_rejected(request, {"head": self.head, key: conflict}, "launch identity: " + key)
        self.submit_from_worker(request, {"head": self.head})
        self.assertEqual({**request, "head": self.head}, json.loads(self.board.claims()["T1"]["details"]))

    def test_partial_submission_preserves_identity_evidence_failure_and_return_readability(self):
        request = self.launch_worker()
        details = {"head": self.head, "evidence": ["evidence/probe/result.json"],
                   "failures": [{"command": "fixed check", "exit_code": 1, "repro": "fixture failure"}],
                   "conclusion": "bounded output with a retained failure"}
        original = json.loads(json.dumps(details))
        self.submit_from_worker(request, details)
        self.assertEqual(original, details)
        expected = {**request, **details}
        self.assertEqual(expected, json.loads(self.board.claims()["T1"]["details"]))
        self.assert_request_unchanged(request)
        self.assert_review_and_return(request, expected, exit_code=7)

    def test_json_identity_types_cannot_be_overwritten_by_equal_python_values(self):
        request = self.launch_worker()
        claim = {**request["claim"], "epoch": True}
        for details in ({"head": self.head, "claim": claim},
                        {"head": self.head, "wrapper_pid": float(request["wrapper_pid"])}):
            with self.subTest(details=details):
                self.assert_rejected(request, details, "launch identity")

    def test_complete_consistent_submission_preserves_all_original_fields(self):
        request = self.launch_worker()
        details = {**request, "head": self.head, "evidence": ["bounded fixture"], "conclusion": "passed"}
        submitted = self.run / "submit.json"
        write_json(submitted, details)
        self.submit_from_worker(request, read_json(submitted))
        self.assertEqual(details, json.loads(self.board.claims()["T1"]["details"]))
        self.assertEqual(details, read_json(submitted))
        self.assert_request_unchanged(request)
        self.assert_review_and_return(request, details, exit_code=0)

    def assert_review_and_return(self, request, expected, exit_code):
        review = review_packet(self.root, self.tasks["T1"], self.board.claims()["T1"])
        self.assertTrue(review["ready_for_review"])
        self.assertEqual(self.head, review["worker_head"])
        self.assertEqual(request["base"], review["base"])
        self.assertEqual(request["worktree"], review["worktree"])
        self.assertEqual(["source.txt"], review["changed_paths"])
        self.assertEqual([], review["outside_scope"])
        receipt = {"exit_code": exit_code, "timed_out": False, "error": None,
                   "worktree": request["worktree"], "base": request["base"]}
        write_json(self.run / "exit.json", receipt)
        before = self.board.claims()["T1"]
        result = poll(self.board, "T1")
        self.assertEqual("returned", result["state"])
        self.assertEqual(receipt, result["result"])
        self.assertEqual(expected, result["details"])
        self.assertEqual(before, self.board.claims()["T1"])
        self.assertEqual(receipt, read_json(self.run / "exit.json"))
        self.assert_request_unchanged(request)

    def test_preserved_identity_supports_exact_cherry_pick_and_rejects_changed_content(self):
        request = self.launch_worker()
        self.submit_from_worker(request, {"head": self.head})
        details = json.loads(self.board.claims()["T1"]["details"])
        (self.root / "second.txt").write_text("independent mainline output", encoding="utf-8")
        self.git("add", "second.txt")
        self.git("commit", "-qm", "independent work")
        self.git("cherry-pick", self.head)
        integrated = self.git("rev-parse", "HEAD")
        self.assertNotEqual(self.head, integrated)
        mapping = verify_integration(self.root, self.tasks["T1"], details, integrated)
        self.assertEqual({"worker_head": self.head, "integrated_head": integrated, "base": request["base"]},
                         mapping)
        (self.root / "source.txt").write_text("changed during integration\n", encoding="utf-8")
        self.git("add", "source.txt")
        self.git("commit", "-qm", "different integrated content")
        with self.assertRaisesRegex(ValueError, "differs"):
            verify_integration(self.root, self.tasks["T1"], details, integrated)
        self.assert_request_unchanged(request)

    def test_manual_claim_keeps_legacy_submit_behavior_without_launch(self):
        token = self.board.claim(self.plan, self.tasks, "T1", "manual-worker")
        details = {"commit": self.git("rev-parse", "HEAD"), "conclusion": "legacy manual submission"}
        self.board.submit("T1", token["owner"], token["epoch"], details)
        row = self.board.claims()["T1"]
        self.assertEqual("submitted", row["state"])
        self.assertEqual(details, json.loads(row["details"]))
        self.assertNotIn("head", json.loads(row["details"]))
        token = self.board.claim(self.plan, self.tasks, "T2", "another-manual-worker")
        self.board.submit("T2", token["owner"], token["epoch"], {})
        self.assertEqual({}, json.loads(self.board.claims()["T2"]["details"]))
