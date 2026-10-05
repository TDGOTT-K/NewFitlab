"""Retained Git/SQLite resume fixtures; model spawning is substituted, never executed."""
import copy
import json
import subprocess
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import Mock, patch

from support import BoardCase
from workboard.dependencies import require_declared_closed, same_product_contract, snapshot
from workboard.dispatch import launch
from workboard.model import git, read_json, write_json
from workboard.resume_dependencies import dependency_source_extensions


class ResumeDependencyTests(BoardCase):
    def setUp(self):
        super().setUp()
        (self.root / "helpers").mkdir()
        (self.root / "helpers/helper.cs").write_text("class Helper {}", encoding="utf-8")
        (self.root / "helpers/extra.cs").write_text("class Extra {}", encoding="utf-8")
        (self.root / "extra.txt").write_text("provider extra", encoding="utf-8")
        self.tasks["T0"] = {**copy.deepcopy(self.tasks["T1"]), "id": "T0", "write": ["helpers/"]}
        self.tasks["T1"].update(depends=["T0"], write=["source.txt", "extra.txt"], consumes={
            "T0": {"paths": ["helpers/"], "allow_candidate": False}})
        self.tasks["T2"].update(depends=["T1"], consumes={
            "T1": {"paths": ["source.txt"], "allow_candidate": False}}, outputs=["second.txt"])
        self.plan["tasks"] = list(self.tasks.values())
        self.save_plan()
        self.git("add", "helpers", "extra.txt", "docs")
        self.git("commit", "-qm", "original dependency graph and helpers")
        self.finish("T0")
        self.finish("T1")
        self.model = Mock(return_value=SimpleNamespace(pid=112233))
        self.proxy = SimpleNamespace(Popen=self.model, STDOUT=subprocess.STDOUT,
                                     CREATE_NO_WINDOW=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        self.first = self.fake_launch()
        self.worktree = Path(self.first["worktree"])
        (self.worktree / "second.txt").write_text("preserved implementation", encoding="utf-8")
        git(self.worktree, "add", "second.txt")
        git(self.worktree, "commit", "-qm", "consumer implementation")
        self.worker_head = git(self.worktree, "rev-parse", "HEAD")
        self.run = Path(self.first["prompt"]).parent
        write_json(self.run / "exit.json", {"exit_code": 1, "timed_out": False,
                                           "base": self.first["base"], "worktree": self.first["worktree"]})
        self.board.recover("T2", "coordinator", "fixture never starts a model; worker commit inspected")
        self.old_bytes = {name: (self.run / name).read_bytes()
                          for name in ("request.json", "exit.json", "prompt.txt")}
        self.old_claim = copy.deepcopy(self.board.claims()["T2"])
        self.old = copy.deepcopy(self.tasks["T2"])
        self.new = copy.deepcopy(self.old)
        self.new["depends"].append("T0")
        self.new["consumes"]["T0"] = {"paths": ["helpers/"], "allow_candidate": False}
        self.new["consumes"]["T1"]["paths"].append("extra.txt")

    def fake_launch(self, resume=False):
        with patch("workboard.dispatch.subprocess", self.proxy):
            return launch(self.root, self.plan, self.tasks, self.board, "T2", resume=resume)

    def check(self, new=None, base=None):
        common = base or self.git("merge-base", self.worker_head, "HEAD")
        return dependency_source_extensions(self.board, self.first, self.old, new or self.new,
                                            self.tasks, self.worktree, common)

    def original_is_intact(self):
        for name, data in self.old_bytes.items():
            self.assertEqual(data, (self.run / name).read_bytes(), name)
        self.assertEqual("preserved implementation", (self.worktree / "second.txt").read_text())

    def reject(self, new=None, pattern="resume"):
        with self.assertRaisesRegex(ValueError, pattern):
            self.check(new)
        self.assertEqual(self.old_claim, self.board.claims()["T2"])
        self.original_is_intact()

    def test_pure_append_returns_full_entries_without_mutating_inputs_or_old_identity(self):
        before = copy.deepcopy((self.old, self.new))
        result = self.check()
        self.assertEqual(self.first["claim"]["epoch"], result["previous_epoch"])
        self.assertEqual(["T1", "T0"], [record["task"] for record in result["providers"]])
        for record in result["providers"]:
            self.assertEqual("accepted_artifacts", record["kind"])
            self.assertEqual(snapshot(self.root, record["head"], record["paths"]), record["entries"])
        self.assertEqual(2, len(result["providers"][1]["entries"]))
        self.assertEqual(before, (self.old, self.new))
        self.assertFalse(same_product_contract(self.old, self.new))
        self.assertEqual({}, self.check(self.old))
        self.original_is_intact()

    def test_existing_consumes_only_migration_retains_normal_workflow_contract_checks(self):
        new = copy.deepcopy(self.old)
        new["consumes"]["T1"]["paths"] = ["extra.txt"]
        self.assertTrue(same_product_contract(self.old, new))
        self.assertEqual({}, self.check(new))
        self.assertEqual(self.old_claim, self.board.claims()["T2"])
        self.original_is_intact()

    def test_old_dependency_deletion_reorder_replacement_and_unbound_append_are_rejected(self):
        for dependencies in (["T0"], ["T0", "T1"], [], ["T1", "unknown"], ["T1", "T0", "T0"]):
            with self.subTest(depends=dependencies):
                new = copy.deepcopy(self.new)
                new["depends"] = dependencies
                self.reject(new)

    def test_every_product_field_preserves_json_value_and_type(self):
        changes = {"read": ["different.md"], "write": ["other.txt"], "card": "other.md",
                   "outputs": ["other.txt"], "suites": ["other"], "title": "new product",
                   "read_budget_bytes": 10000.0, "assertions": {"skip": True}}
        for field, value in changes.items():
            with self.subTest(field=field):
                new = copy.deepcopy(self.new)
                new[field] = value
                self.reject(new)

    def test_original_consumes_provider_policy_and_path_cannot_change(self):
        for mode in ("remove-provider", "remove-path", "replace-path", "reorder-path", "policy", "policy-type"):
            with self.subTest(mode=mode):
                new = copy.deepcopy(self.new)
                if mode == "remove-provider":
                    del new["consumes"]["T1"]
                elif mode == "remove-path":
                    new["consumes"]["T1"]["paths"] = ["extra.txt"]
                elif mode == "replace-path":
                    new["consumes"]["T1"]["paths"][0] = "other.txt"
                elif mode == "reorder-path":
                    new["consumes"]["T1"]["paths"].reverse()
                else:
                    new["consumes"]["T1"]["allow_candidate"] = True if mode == "policy" else 0
                self.reject(new)

    def test_new_owner_requires_original_closure_declared_write_and_accepted_policy(self):
        new = copy.deepcopy(self.new)
        new["consumes"]["T0"]["allow_candidate"] = True
        self.reject(new)
        self.tasks["T0"]["write"] = ["elsewhere/"]
        self.reject(pattern="ownership")
        self.tasks["T0"]["write"] = ["helpers/"]
        new = copy.deepcopy(self.new)
        new["consumes"]["T0"]["paths"] = ["card.md"]
        self.reject(new, "ownership")
        new["consumes"]["T0"]["paths"] = ["../helpers/"]
        self.reject(new)
        self.tasks["outside"] = {**self.tasks["T0"], "id": "outside"}
        new = copy.deepcopy(self.new)
        new["depends"].append("outside")
        new["consumes"]["outside"] = {"paths": ["helpers/"], "allow_candidate": False}
        self.reject(new, "closure")

    def test_candidate_only_new_owner_does_not_replace_an_acceptance(self):
        accepted = dict(self.board.db.execute("SELECT * FROM acceptances WHERE task='T0'").fetchone())
        self.board.db.execute("DELETE FROM acceptances WHERE task='T0'")
        self.board.db.execute("INSERT INTO candidates VALUES (?,?,?,?,?,?)",
                              ("T0", "candidate", accepted["head"], "reviewer", "{}", accepted["created"]))
        self.reject(pattern="accepted")

    def test_active_and_post_acceptance_repair_reject_unchanged_bytes(self):
        accepted = self.board.db.execute("SELECT created FROM acceptances WHERE task='T0'").fetchone()[0]
        self.board.db.execute("INSERT INTO dependency_changes VALUES (?,?,?,?,?,?,NULL)",
                              ("repair", "T0", json.dumps({"T0": ["helpers/"]}), "repair", "coordinator",
                               accepted + 1))
        self.reject(pattern="accepted")
        self.board.db.execute("UPDATE dependency_changes SET resolved='{}' WHERE id='repair'")
        self.reject(pattern="accepted")

    def test_dirty_staged_and_untracked_helper_sources_in_both_trees_are_rejected(self):
        for checkout in (self.root, self.worktree):
            for mode in ("dirty", "staged", "untracked"):
                with self.subTest(checkout=checkout, mode=mode):
                    path = checkout / ("helpers/untracked.cs" if mode == "untracked" else "helpers/helper.cs")
                    original = path.read_bytes() if path.exists() else None
                    path.write_text("different", encoding="utf-8")
                    if mode == "staged":
                        git(checkout, "add", "helpers/helper.cs")
                    self.reject(pattern="dirty/untracked")
                    if original is None:
                        path.unlink()
                    else:
                        path.write_bytes(original)
                        git(checkout, "add", "helpers/helper.cs")

    def test_changed_retained_or_main_helper_blob_and_file_mode_are_rejected(self):
        original_head = self.worker_head
        for checkout in (self.worktree, self.root):
            path = checkout / "helpers/helper.cs"
            original = path.read_bytes()
            path.write_text("different", encoding="utf-8")
            git(checkout, "add", "helpers/helper.cs")
            git(checkout, "commit", "-qm", "changed helper")
            self.reject(pattern="identity")
            path.write_bytes(original)
            git(checkout, "add", "helpers/helper.cs")
            git(checkout, "commit", "-qm", "restore helper bytes honestly")
            self.worker_head = git(self.worktree, "rev-parse", "HEAD")
        git(self.worktree, "update-index", "--chmod=+x", "helpers/helper.cs")
        git(self.worktree, "commit", "-qm", "different helper mode")
        self.reject(pattern="identity")
        self.assertNotEqual(original_head, git(self.worktree, "rev-parse", "HEAD"))

    def test_changed_accepted_original_base_and_new_common_base_objects_are_rejected(self):
        (self.root / "helpers/helper.cs").write_text("different", encoding="utf-8")
        self.git("add", "helpers/helper.cs")
        self.git("commit", "-qm", "alternate helper version")
        changed = self.git("rev-parse", "HEAD")
        self.git("revert", "--no-edit", changed)
        accepted = self.board.db.execute("SELECT head FROM acceptances WHERE task='T0'").fetchone()[0]
        self.board.db.execute("UPDATE acceptances SET head=? WHERE task='T0'", (changed,))
        self.reject(pattern="identity")
        self.board.db.execute("UPDATE acceptances SET head=? WHERE task='T0'", (accepted,))
        original = self.first["base"]
        self.first["base"] = changed
        self.reject(pattern="identity")
        self.first["base"] = original
        with self.assertRaisesRegex(ValueError, "identity"):
            self.check(base=changed)
        self.original_is_intact()

    def test_symlink_type_directory_inventory_and_owner_swap_cannot_hide_unchanged_blob(self):
        blob = git(self.worktree, "rev-parse", "HEAD:helpers/helper.cs")
        git(self.worktree, "update-index", "--cacheinfo", "120000," + blob + ",helpers/helper.cs")
        git(self.worktree, "commit", "-qm", "different helper tree entry type")
        self.reject(pattern="identity")
        git(self.worktree, "update-index", "--cacheinfo", "100644," + blob + ",helpers/helper.cs")
        git(self.worktree, "commit", "-qm", "restore original helper entry type")
        self.worker_head = git(self.worktree, "rev-parse", "HEAD")
        (self.worktree / "helpers/added.cs").write_text("class Added {}", encoding="utf-8")
        git(self.worktree, "add", "helpers/added.cs")
        git(self.worktree, "commit", "-qm", "new unaccepted directory member")
        self.reject(pattern="identity")
        git(self.worktree, "rm", "helpers/added.cs")
        git(self.worktree, "commit", "-qm", "restore original helper inventory")
        self.worker_head = git(self.worktree, "rev-parse", "HEAD")
        new = copy.deepcopy(self.new)
        new["consumes"]["T0"]["paths"] = ["extra.txt"]
        self.reject(new, "ownership")

    def test_real_new_epoch_seals_all_pins_preserves_history_and_omits_next_generation_extension(self):
        self.tasks["T2"] = self.new
        self.plan["tasks"] = list(self.tasks.values())
        self.save_plan()
        self.git("add", "docs")
        self.git("commit", "-qm", "current helper owner metadata")
        git(self.worktree, "rebase", self.git("rev-parse", "HEAD"))
        resumed = self.fake_launch(resume=True)
        self.assertEqual({"T1", "T0"}, {pin["task"] for pin in resumed["dependency_pins"]})
        self.assertEqual(["source.txt", "extra.txt"], resumed["dependency_pins"][0]["paths"])
        self.assertEqual(2, len(resumed["dependency_pins"][1]["entries"]))
        self.assertEqual(2, len(resumed["resume_dependency_extensions"]["providers"]))
        self.assertEqual(self.first["claim"]["epoch"], resumed["resumed_from"])
        self.assertEqual(self.first["base"], resumed["previous_base"])
        self.assertEqual(self.first["worktree"], resumed["worktree"])
        self.assertGreater(resumed["claim"]["epoch"], self.first["claim"]["epoch"])
        self.original_is_intact()
        self.assertEqual(resumed, read_json(Path(resumed["prompt"]).parent / "request.json"))
        self.assertEqual(resumed, json.loads(self.board.claims()["T2"]["details"]))
        require_declared_closed(self.board, self.new, resumed)
        self.board.submit("T2", "worker-T2", resumed["claim"]["epoch"],
                          {"head": git(self.worktree, "rev-parse", "HEAD")})
        submitted = json.loads(self.board.claims()["T2"]["details"])
        self.assertEqual(resumed["dependency_pins"], submitted["dependency_pins"])
        next_run = Path(resumed["prompt"]).parent
        write_json(next_run / "exit.json", {"exit_code": 1, "timed_out": False,
                                            "base": resumed["base"], "worktree": resumed["worktree"]})
        previous = {name: (next_run / name).read_bytes() for name in self.old_bytes}
        self.board.recover("T2", "coordinator", "second substituted model stopped")
        again = self.fake_launch(resume=True)
        self.assertNotIn("resume_dependency_extensions", again)
        self.assertEqual({"T1", "T0"}, {pin["task"] for pin in again["dependency_pins"]})
        for name, data in previous.items():
            self.assertEqual(data, (next_run / name).read_bytes(), name)
        self.original_is_intact()

    def test_rejected_resume_makes_no_new_claim_directory_or_model_call(self):
        self.tasks["T2"] = copy.deepcopy(self.new)
        self.tasks["T2"]["write"].append("other.txt")
        self.plan["tasks"] = list(self.tasks.values())
        self.save_plan()
        self.git("add", "docs")
        self.git("commit", "-qm", "invalid product expansion")
        expected = self.run.parent / ("T2-" + str(self.old_claim["epoch"] + 1))
        with self.assertRaisesRegex(ValueError, "task or suite contract changed"):
            self.fake_launch(resume=True)
        self.assertFalse(expected.exists())
        self.assertEqual(self.old_claim, self.board.claims()["T2"])
        self.assertEqual(1, self.model.call_count)
        self.original_is_intact()
