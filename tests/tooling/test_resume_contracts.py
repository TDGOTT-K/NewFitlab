"""Source-only resume extensions preserve frozen contracts, receipts and retained checkouts."""
import copy
import json
import subprocess
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import Mock, patch

from support import BoardCase
from workboard.dispatch import launch
from workboard.model import read_json, write_json
from workboard.resume_contracts import suite_source_extensions


def suite():
    return {"inputs": ["src/", "tools/check_source.py"], "asset_inputs": [
                {"path": "oracle/patched/src/", "exclude_dirs": ["bin", "obj"]},
                {"path": "oracle/patched/bin/", "exclude_dirs": []}],
            "command": ["pwsh", "-NoProfile", "-File", "ne.ps1", "test", "-Results", "{out}"],
            "timeout_seconds": 900, "min_tests": 128, "min_projects": 3,
            "assertions": {"bitwise": True, "skip_allowed": False}}


def extended(old):
    new = copy.deepcopy(old)
    inputs = ["tools/reference_source_policy.py", "scripts/workboard/reference_bundle.py"]
    assets = [{"path": "tests/reference/Approved/.bundle/", "exclude_dirs": []}]
    new["inputs"][1:1] = inputs
    new["asset_inputs"].extend(assets)
    return new, {"dotnet": {"inputs": inputs, "asset_inputs": assets}}


class ResumeContractTests(unittest.TestCase):
    def setUp(self):
        self.old = {"dotnet": suite()}

    def reject(self, new):
        with self.assertRaisesRegex(ValueError, "suite contract changed"):
            suite_source_extensions(self.old, new)

    def test_identical_contract_needs_no_extension_record(self):
        self.assertEqual({}, suite_source_extensions(self.old, copy.deepcopy(self.old)))
        self.assertEqual({}, suite_source_extensions({}, {}))

    def test_source_additions_are_reported_without_mutating_either_contract(self):
        new, expected = extended(self.old["dotnet"])
        current = {"dotnet": new}
        snapshots = copy.deepcopy((self.old, current))
        self.assertEqual(expected, suite_source_extensions(self.old, current))
        self.assertEqual(snapshots, (self.old, current))

    def test_fingerprint_source_order_and_object_key_order_do_not_change_coverage(self):
        new = copy.deepcopy(self.old)
        new["dotnet"]["inputs"].reverse()
        new["dotnet"]["asset_inputs"].reverse()
        new["dotnet"]["asset_inputs"][0] = {"exclude_dirs": [], "path": "oracle/patched/bin/"}
        self.assertEqual({}, suite_source_extensions(self.old, new))

    def test_optional_assets_can_be_added_but_existing_empty_field_cannot_be_deleted(self):
        old = {"dotnet": {"inputs": ["src/"], "command": ["test"]}}
        assets = [{"path": "reference/", "exclude_dirs": []}]
        new = {"dotnet": {**old["dotnet"], "asset_inputs": assets}}
        self.assertEqual({"dotnet": {"asset_inputs": assets}}, suite_source_extensions(old, new))
        old["dotnet"]["asset_inputs"] = []
        with self.assertRaisesRegex(ValueError, "suite contract changed"):
            suite_source_extensions(old, {"dotnet": {"inputs": ["src/"], "command": ["test"]}})

    def test_every_non_source_value_is_frozen_even_when_sources_expand(self):
        replacements = {"command": ["test", "--skip"], "timeout_seconds": 901,
                        "min_tests": 127, "min_projects": 2,
                        "assertions": {"bitwise": False, "skip_allowed": False}}
        for field, value in replacements.items():
            with self.subTest(field=field):
                new, _ = extended(self.old["dotnet"])
                new[field] = value
                self.reject({"dotnet": new})
        for field in replacements:
            with self.subTest(deleted=field):
                new = copy.deepcopy(self.old)
                del new["dotnet"][field]
                self.reject(new)
        new = copy.deepcopy(self.old)
        new["dotnet"]["min_python_tests"] = 1
        self.reject(new)

    def test_equal_python_numbers_cannot_change_json_contract_types(self):
        for field, value in (("timeout_seconds", 900.0), ("min_projects", 3.0)):
            with self.subTest(field=field):
                new = copy.deepcopy(self.old)
                new["dotnet"][field] = value
                self.reject(new)
        new = copy.deepcopy(self.old)
        new["dotnet"]["assertions"]["bitwise"] = 1
        self.reject(new)

    def test_suite_names_cannot_be_added_deleted_or_renamed(self):
        for new in ({}, {**self.old, "other": suite()}, {"renamed": suite()}):
            with self.subTest(suites=list(new)):
                self.reject(new)

    def test_old_input_entries_cannot_be_removed_replaced_or_narrowed(self):
        for values in (["src/"], ["src/file.cs", "tools/check_source.py"], ["src/", "other.py"]):
            with self.subTest(inputs=values):
                new, _ = extended(self.old["dotnet"])
                new["inputs"] = values + ["added.py"]
                self.reject({"dotnet": new})
        new = copy.deepcopy(self.old)
        del new["dotnet"]["inputs"]
        self.reject(new)

    def test_duplicate_old_inputs_cannot_disappear(self):
        self.old["dotnet"]["inputs"].append("src/")
        self.reject({"dotnet": suite()})

    def test_old_asset_selector_and_each_exclusion_must_remain_exact(self):
        for field, value in (("path", "other/"), ("exclude_dirs", []),
                             ("exclude_dirs", ["bin", "obj", "generated"]),
                             ("exclude_dirs", ["obj", "bin"])):
            with self.subTest(field=field, value=value):
                new, _ = extended(self.old["dotnet"])
                new["asset_inputs"][0][field] = value
                self.reject({"dotnet": new})
        new = copy.deepcopy(self.old)
        new["dotnet"]["asset_inputs"].pop()
        self.reject(new)
        del new["dotnet"]["asset_inputs"]
        self.reject(new)

    def test_appending_existing_asset_path_cannot_change_its_exclusions(self):
        new = copy.deepcopy(self.old)
        new["dotnet"]["asset_inputs"].append({"path": "oracle/patched/src/", "exclude_dirs": []})
        self.reject(new)

    def test_source_fields_must_remain_lists(self):
        for field in ("inputs", "asset_inputs"):
            for value in (None, {}, "src/"):
                with self.subTest(field=field, value=value):
                    new = copy.deepcopy(self.old)
                    new["dotnet"][field] = value
                    self.reject(new)


class ResumeSourceLaunchTests(BoardCase):
    def setUp(self):
        super().setUp()
        self.tasks["T1"]["suites"] = ["dotnet"]
        self.plan["suites"] = {"dotnet": suite()}
        self.model = Mock(return_value=SimpleNamespace(pid=112233))
        self.proxy = SimpleNamespace(Popen=self.model, STDOUT=subprocess.STDOUT,
                                     CREATE_NO_WINDOW=getattr(subprocess, "CREATE_NO_WINDOW", 0))

    def fake_launch(self, resume=False):
        with patch("workboard.dispatch.subprocess", self.proxy):
            return launch(self.root, self.plan, self.tasks, self.board, "T1", resume=resume)

    def stopped_request(self, exit_code=0):
        launched = self.fake_launch()
        run = Path(launched["prompt"]).parent
        first = read_json(run / "request.json")
        draft = Path(first["worktree"]) / "source.txt"
        draft.write_text("preserved draft", encoding="utf-8")
        write_json(run / "exit.json", {"exit_code": exit_code, "timed_out": False,
                                       "worktree": first["worktree"], "base": first["base"]})
        self.board.recover("T1", "coordinator", "fixture wrapper never started")
        original = {name: (run / name).read_bytes() for name in ("request.json", "exit.json", "prompt.txt")}
        return first, run, original

    def assert_original(self, first, run, original):
        for name, data in original.items():
            self.assertEqual(data, (run / name).read_bytes(), name)
        self.assertEqual("preserved draft", (Path(first["worktree"]) / "source.txt").read_text())

    def test_resume_records_only_this_generations_extensions_and_preserves_history(self):
        first, run, original = self.stopped_request()
        new, expected = extended(first["suite_specs"]["dotnet"])
        self.plan["suites"]["dotnet"] = new
        resumed = self.fake_launch(resume=True)
        self.assertEqual(expected, resumed["resume_source_extensions"])
        self.assertEqual({"dotnet": new}, resumed["suite_specs"])
        for field in ("worktree", "branch", "base", "git_dir", "checkout_epoch"):
            self.assertEqual(first[field], resumed[field])
        self.assertEqual(first["base"], resumed["previous_base"])
        self.assertEqual(first["claim"]["epoch"], resumed["resumed_from"])
        self.assert_original(first, run, original)
        resumed_run = Path(resumed["prompt"]).parent
        self.assertEqual(resumed, read_json(resumed_run / "request.json"))
        self.assertEqual(resumed, json.loads(self.board.claims()["T1"]["details"]))
        write_json(resumed_run / "exit.json", {"exit_code": 1, "timed_out": False,
                                               "worktree": resumed["worktree"], "base": resumed["base"]})
        old_failure = {name: (resumed_run / name).read_bytes() for name in ("request.json", "exit.json")}
        self.board.recover("T1", "coordinator", "second fixture wrapper never started")
        again = self.fake_launch(resume=True)
        self.assertNotIn("resume_source_extensions", again)
        self.assertEqual(resumed["claim"]["epoch"], again["resumed_from"])
        self.assertEqual(resumed["base"], again["previous_base"])
        for name, data in old_failure.items():
            self.assertEqual(data, (resumed_run / name).read_bytes(), name)
        self.assert_original(first, run, original)
        self.assertEqual(3, self.model.call_count)

    def test_rejected_changes_make_no_new_claim_or_request_and_keep_old_failure(self):
        first, run, original = self.stopped_request(exit_code=1)
        recovered = dict(self.board.claims()["T1"])
        next_run = run.parent / ("T1-" + str(recovered["epoch"] + 1))
        old_suites = copy.deepcopy(self.plan["suites"])
        changes = [{"timeout_seconds": 901}, {"command": ["test", "--skip"]},
                   {"min_tests": 127}, {"min_projects": 2}, {"inputs": ["src/file.cs"]},
                   {"asset_inputs": [{"path": "oracle/patched/src/", "exclude_dirs": []}]}]
        for change in changes:
            with self.subTest(change=change):
                new, _ = extended(old_suites["dotnet"])
                self.plan["suites"] = {"dotnet": {**new, **change}}
                with self.assertRaisesRegex(ValueError, "suite contract changed"):
                    self.fake_launch(resume=True)
                self.assertEqual(1, self.model.call_count)
                self.assertEqual(recovered, self.board.claims()["T1"])
                self.assertFalse(next_run.exists())
                self.assert_original(first, run, original)

    def test_task_product_change_still_refuses_source_only_extension(self):
        first, run, original = self.stopped_request()
        new, _ = extended(first["suite_specs"]["dotnet"])
        self.plan["suites"]["dotnet"] = new
        self.tasks["T1"]["write"].append("other.txt")
        with self.assertRaisesRegex(ValueError, "task or suite contract changed"):
            self.fake_launch(resume=True)
        self.assertEqual(1, self.model.call_count)
        self.assertEqual("released", self.board.claims()["T1"]["state"])
        self.assert_original(first, run, original)


if __name__ == "__main__":
    unittest.main()
