"""Real Git combinations close atomically without weakening candidate or single-card gates."""
import json
import subprocess
import sys
from unittest.mock import patch

from support import BoardCase
from workboard.batch_acceptance import accept_batch
from workboard.candidates import publish
from workboard.model import write_json
from workboard.evidence import run_suite


class BatchAcceptanceTests(BoardCase):
    def setUp(self):
        super().setUp()
        self.tasks["T1"]["outputs"] = ["source.txt"]
        self.finish()
        self.tasks["T2"].update(depends=["T1"], outputs=["second.txt"], consumes={
            "T1": {"paths": ["source.txt"], "allow_candidate": False}})
        token = self.board.claim(self.plan, self.tasks, "T2", "worker-two")
        base = self.git("rev-parse", "HEAD")
        second = self.commit("second.txt", "static precondition")
        self.board.submit("T2", "worker-two", token["epoch"], {"base": base, "head": second})
        with patch("workboard.development.inspect_development", side_effect=[
                {"current": True, "kind": "build"}, {"current": True, "kind": "test"}]):
            publish(self.board, self.tasks, "T2", "reviewer", ["build", "test"], "stable interface")
        self.tasks["T3"] = {**self.tasks["T2"], "id": "T3", "write": ["source.txt", "third.txt"],
                            "outputs": ["third.txt"], "depends": ["T1", "T2"], "consumes": {
                                "T1": {"paths": ["source.txt"], "allow_candidate": False},
                                "T2": {"paths": ["second.txt"], "allow_candidate": True}}}
        token = self.board.claim(self.plan, self.tasks, "T3", "worker-three")
        base = self.git("rev-parse", "HEAD")
        self.commit("source.txt", "old interface plus dependent extension")
        third = self.commit("third.txt", "complete tail")
        self.board.submit("T3", "worker-three", token["epoch"], {"base": base, "head": third})
        self.members = {"T2": second, "T3": third}
        self.before = self.board.claims()

    def commit(self, path, value):
        (self.root / path).write_text(value, encoding="utf-8")
        self.git("add", path)
        self.git("commit", "-qm", path)
        return self.git("rev-parse", "HEAD")

    def accept(self, **changes):
        return accept_batch(self.board, self.plan, self.tasks, changes.get("members", self.members),
                            changes.get("reviewer", "reviewer"), "old interface preserved; exact combined review")

    def rejected(self, pattern):
        before = self.board.claims()
        with self.assertRaisesRegex((ValueError, subprocess.CalledProcessError), pattern):
            self.accept()
        self.assertEqual(before, self.board.claims())
        self.assertFalse(self.board.db.execute("SELECT 1 FROM acceptances WHERE task='T2'").fetchone())

    def test_real_dependent_combination_is_atomic_and_preserves_original_pins(self):
        request = self.root / "request.json"
        write_json(request, {"pins": json.loads(self.before["T2"]["details"])["dependency_pins"]})
        original = request.read_bytes()
        result = self.accept()
        self.assertEqual(["T2", "T3"], result["accepted"])
        records = self.board.claims()
        for key in self.members:
            self.assertEqual("accepted", records[key]["state"])
            old = json.loads(self.before[key]["details"])
            new = json.loads(records[key]["details"])
            self.assertEqual(old["dependency_pins"], new["dependency_pins"])
            self.assertEqual(result["id"], new["acceptance_batch"]["id"])
        self.assertEqual(original, request.read_bytes())
        evolved = result["reconciled_dependencies"]["T2"][0]
        self.assertEqual({"source.txt": ["T3"]}, evolved["changed_by"])
        self.assertEqual(2, self.board.db.execute(
            "SELECT COUNT(*) FROM acceptances WHERE task IN ('T2','T3')").fetchone()[0])

    def test_single_card_and_second_candidate_still_fail(self):
        with self.assertRaisesRegex(ValueError, "dependency must be accepted"):
            self.board.accept(self.tasks["T2"], "reviewer", [], self.members["T2"])
        with self.assertRaisesRegex(ValueError, "dependency must be accepted"):
            publish(self.board, self.tasks, "T3", "reviewer", ["build", "test"], "not a final batch")
        self.assertEqual(self.before, self.board.claims())

    def test_external_unaccepted_candidate_is_not_allowed(self):
        self.members.pop("T2")
        self.tasks["T4"] = {**self.tasks["T2"], "id": "T4", "depends": [], "consumes": {},
                            "write": ["fourth.txt"], "outputs": ["fourth.txt"]}
        token = self.board.claim(self.plan, self.tasks, "T4", "worker-four")
        base = self.git("rev-parse", "HEAD")
        head = self.commit("fourth.txt", "independent task cannot hide external candidate")
        self.board.submit("T4", "worker-four", token["epoch"], {"base": base, "head": head})
        self.members["T4"] = head
        self.rejected("accepted or close unchanged")

    def test_unrelated_writer_cannot_explain_a_pin_evolution(self):
        self.tasks["T3"]["depends"].remove("T2")
        self.tasks["T3"]["consumes"].pop("T2")
        value = json.loads(self.before["T3"]["details"])
        value["dependency_pins"] = [p for p in value["dependency_pins"] if p["task"] != "T2"]
        self.update("T3", value)
        self.rejected("outside this dependent")

    def test_additional_current_edit_and_wrong_mapping_are_rejected(self):
        wrong = {**self.members, "T3": self.members["T2"]}
        with self.assertRaisesRegex(ValueError, "differs"):
            self.accept(members=wrong)
        self.commit("source.txt", "another edit outside exact tail output")
        self.rejected("differs")

    def test_dirty_tracked_and_untracked_consumed_files_are_rejected(self):
        (self.root / "source.txt").write_text("dirty", encoding="utf-8")
        self.rejected("returned non-zero exit status")

    def test_untracked_member_output_cannot_replace_missing_committed_output(self):
        self.tasks["T2"]["outputs"].append("missing.txt")
        self.rejected("required task output")
        self.tasks["T2"]["outputs"].pop()
        (self.root / "second.txt").unlink()
        self.rejected("returned non-zero exit status")

    def test_changed_file_mode_and_deleted_member_output_are_rejected(self):
        self.git("update-index", "--chmod=+x", "source.txt")
        self.git("commit", "-qm", "mode changed outside mapped output")
        self.rejected("differs")

    def test_pin_entries_and_original_consumer_base_must_match(self):
        value = json.loads(self.before["T2"]["details"])
        value["dependency_pins"][0]["entries"] = ["100644 blob bad\tsource.txt"]
        self.update("T2", value)
        self.rejected("original dependency pin")

    def test_original_base_cannot_be_replaced_with_later_source(self):
        value = json.loads(self.before["T2"]["details"])
        value["base"] = self.members["T3"]
        self.update("T2", value)
        self.rejected("returned non-zero exit status")

    def test_hold_separate_reviewer_and_product_gate_remain_required(self):
        with self.assertRaisesRegex(ValueError, "separate reviewers"):
            self.accept(reviewer="worker-two")
        self.tasks["T3"]["gate"] = "product_review"
        self.rejected("gated")
        self.tasks["T3"].pop("gate")
        with self.board.transaction():
            self.board.db.execute("INSERT INTO work_holds VALUES (?,?,?,?,?)",
                                  ("T3", self.before["T3"]["epoch"], "held", "stop", 1))
        self.rejected("dependency changed")

    def test_required_current_evidence_is_enforced_inside_batch_api(self):
        self.tasks["T3"]["suites"] = ["dotnet"]
        self.rejected("required evidence")
        proof = {"current": True, "suite": "dotnet", "id": "current-proof"}
        with patch("workboard.batch_acceptance.catalog", return_value=[proof]):
            result = self.accept()
        self.assertEqual(["current-proof"], result["evidence"]["T3"])

    def test_false_current_proof_is_never_selected(self):
        self.tasks["T2"]["suites"] = ["dotnet"]
        with patch("workboard.batch_acceptance.catalog", return_value=[
                {"current": False, "suite": "dotnet", "id": "stale-or-failed"}]):
            self.rejected("required evidence")

    def test_exception_after_first_write_rolls_back_the_whole_batch(self):
        original = self.board.record_acceptance

        def record(task, *args):
            original(task, *args)
            if task["id"] == "T3":
                raise ValueError("failure after second write")

        with patch.object(self.board, "record_acceptance", side_effect=record):
            self.rejected("failure after second write")

    def test_current_checkout_drift_during_evidence_inspection_is_rejected(self):
        def mutate(*args):
            (self.root / "third.txt").write_text("drift", encoding="utf-8")
            return []

        with patch("workboard.batch_acceptance.catalog", side_effect=mutate):
            self.rejected("returned non-zero exit status")

    def test_post_write_untracked_input_artifact_and_head_drift_all_roll_back(self):
        spec = {"inputs": ["source.txt", "extra-inputs/"],
                "command": [sys.executable, "-c", "print('assertion executed')"], "timeout_seconds": 30}
        self.plan["suites"]["check"] = spec
        for key in self.members:
            self.tasks[key]["suites"] = ["check"]
        original = self.board.record_acceptance
        for kind in ("untracked", "artifact", "head"):
            with self.subTest(kind=kind):
                proof = run_suite(self.root, "check", spec)
                self.assertTrue(proof["passed"])
                log = self.root / "evidence" / proof["id"] / "output.log"
                bytes_before = log.read_bytes()

                def drift(task, *args):
                    original(task, *args)
                    if task["id"] != "T3":
                        return
                    if kind == "untracked":
                        target = self.root / "extra-inputs"
                        target.mkdir(exist_ok=True)
                        (target / "new.txt").write_text("new suite input", encoding="utf-8")
                    elif kind == "artifact":
                        log.write_text("damaged proof", encoding="utf-8")
                    else:
                        self.commit("card.md", "HEAD changed after an acceptance write")

                with patch.object(self.board, "record_acceptance", side_effect=drift):
                    self.rejected("changed during final batch")
                if kind == "untracked":
                    (self.root / "extra-inputs/new.txt").unlink()
                elif kind == "artifact":
                    log.write_bytes(bytes_before)

    def update(self, key, value):
        with self.board.transaction():
            self.board.db.execute("UPDATE claims SET details=? WHERE task=?", (json.dumps(value), key))
