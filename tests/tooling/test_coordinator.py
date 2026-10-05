import copy
import hashlib
import json
import contextlib
import importlib.util
import io
import subprocess
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

from support import BoardCase, Board, REPO
from workboard.coordinator import _construction_brief, coordinator_packet
from workboard.dependencies import resolve
from workboard.dispatch import launch
from workboard.integration import review_packet
from workboard.model import read_json, write_json
from workboard.planning import work_options
from workboard.report import dispatch_plan


class CoordinatorTests(BoardCase):
    def setup_coordinator(self):
        self.save_plan()
        write_json(self.root / "docs/plan/coordinator.json", {
            "requires_original_preparer": False, "read": ["card.md"], "role_card": "card.md",
            "read_budget_bytes": 10000, "first_wave_priority": ["T1", "T2"]
        })

    def worker_submission(self, forbidden=False):
        base = self.git("rev-parse", "HEAD")
        token = self.board.claim(self.plan, self.tasks, "T1", "worker")
        self.git("checkout", "-qb", "worker")
        (self.root / "source.txt").write_text("value = 2\n", encoding="utf-8")
        self.git("add", "source.txt")
        if forbidden:
            (self.root / "card.md").write_text("altered task", encoding="utf-8")
            self.git("add", "card.md")
        self.git("commit", "-qm", "worker changes")
        worker = self.git("rev-parse", "HEAD")
        self.board.submit("T1", "worker", token["epoch"], {"base": base, "head": worker})
        self.git("checkout", "-q", "--detach", base)
        (self.root / "second.txt").write_text("unrelated mainline", encoding="utf-8")
        self.git("add", "second.txt")
        self.git("commit", "-qm", "independent work")
        self.git("cherry-pick", worker)
        return worker, self.git("rev-parse", "HEAD")

    def test_cherry_pick_accepts_exact_outputs_without_same_commit_identity(self):
        worker, integrated = self.worker_submission()
        self.assertNotEqual(worker, integrated)
        self.board.accept(self.tasks["T1"], "coordinator", [], integrated)
        self.assertTrue(self.board.accepted(self.tasks)["T1"]["current"])
        details = json.loads(self.board.claims()["T1"]["details"])
        self.assertEqual(worker, details["integration"]["worker_head"])
        self.assertEqual(integrated, details["integration"]["integrated_head"])

    def test_whitespace_changed_during_integration_is_not_patch_equivalence(self):
        self.worker_submission()
        (self.root / "source.txt").write_text(" value = 2\n", encoding="utf-8")
        self.git("add", "source.txt")
        self.git("commit", "-qm", "different indentation")
        with self.assertRaisesRegex(ValueError, "differs"):
            self.board.accept(self.tasks["T1"], "coordinator", [], self.git("rev-parse", "HEAD"))

    def test_uncommitted_mainline_change_cannot_be_accepted_as_integrated(self):
        _, integrated = self.worker_submission()
        (self.root / "source.txt").write_text("uncommitted change", encoding="utf-8")
        with self.assertRaises(subprocess.CalledProcessError):
            self.board.accept(self.tasks["T1"], "coordinator", [], integrated)

    def test_integrated_forbidden_path_is_still_rejected(self):
        _, integrated = self.worker_submission(forbidden=True)
        review = review_packet(self.root, self.tasks["T1"], self.board.claims()["T1"])
        self.assertIn("card.md", review["outside_scope"])
        with self.assertRaisesRegex(ValueError, "protected paths"):
            self.board.accept(self.tasks["T1"], "coordinator", [], integrated)

    def test_new_coordinator_restores_cursor_note_and_bounded_unread_page(self):
        self.setup_coordinator()
        for i in range(25):
            self.board.message("T1", "worker", "question", "x" * 700 + str(i))
        packet = coordinator_packet(self.root, self.plan, self.tasks, self.board)
        self.assertEqual(20, len(packet["messages"]["items"]))
        self.assertTrue(packet["messages"]["has_more"])
        self.assertTrue(packet["messages"]["items"][0]["body_truncated"])
        self.board.checkpoint_coordinator("old", 20, "review T1 after resolving its API question")
        other = Board(self.root)
        try:
            resumed = coordinator_packet(self.root, self.plan, self.tasks, other)
            self.assertEqual(20, resumed["saved_context"]["cursor"])
            self.assertEqual(5, len(resumed["messages"]["items"]))
            self.assertFalse(resumed["messages"]["has_more"])
            self.assertFalse(resumed["requires_original_preparer"])
            self.assertIn("review T1", resumed["saved_context"]["note"])
        finally:
            other.close()

    def test_checkpoint_cannot_acknowledge_nonexistent_messages(self):
        with self.assertRaises(ValueError):
            self.board.checkpoint_coordinator("new", 1, "not actually read")
        with self.assertRaises(ValueError):
            self.board.checkpoint_coordinator("new", 0, "x" * 4001)

    def large_construction(self):
        entries = ["100644 blob " + "a" * 40 + "\tMixedTail/.bundle/member-%04d.bin" % i
                   for i in range(3677)]
        pin = {"task": "T168", "kind": "candidate", "head": "b" * 40,
               "candidate": "checkpoint-168", "paths": ["MixedTail/.bundle/"], "entries": entries}
        return {key: {"pins": [pin], "ready": True, "provisional": True, "reasons": []}
                for key in ("T2", "T3", "T4")}

    def test_coordinator_bounds_large_pins_after_full_scheduling_without_mutation(self):
        self.setup_coordinator()
        self.tasks["T1"]["gate"] = "client_approval"
        for key in ("T3", "T4"):
            self.tasks[key] = {**self.tasks["T2"], "id": key, "write": [key + ".txt"]}
        construction = self.large_construction()
        construction["T3"].update(ready=False, reasons=[{"kind": "dependency_repair", "task": "T168"}])
        before = copy.deepcopy(construction)
        self.plan["suites"] = {"probe": {"inputs": ["source.txt"]}}
        evidence = [{"id": "old", "suite": "probe", "current": False, "path": "evidence/old/result.json"}]
        for i in range(25):
            self.board.message("T1", "worker", "question", "x" * 700 + str(i))
        self.board.checkpoint_coordinator("coordinator", 3, "continue from the saved cursor")
        with patch("workboard.coordinator.states", return_value=construction), \
                patch("workboard.coordinator.work_options", wraps=work_options) as planning, \
                patch.object(self.board, "ready", wraps=self.board.ready) as ready:
            result = coordinator_packet(self.root, self.plan, self.tasks, self.board, evidence=evidence)
        self.assertIs(construction, ready.call_args.kwargs["construction"])
        self.assertIs(construction, planning.call_args.args[5])
        self.assertEqual(before, construction)
        expected = work_options(self.plan, self.tasks, {}, {}, ["T1", "T2"], construction, [])
        actual = result["work_options"]
        self.assertEqual({k: v for k, v in expected.items() if k != "construction"},
                         {k: v for k, v in actual.items() if k != "construction"})
        self.assertEqual(["T2", "T4"], result["ready"])
        self.assertEqual(result["ready"], result["after_start_authorization"])
        self.assertEqual([{"id": "T1", "gate": "client_approval"}], result["gated"])
        self.assertEqual({"current": False, "receipts": []}, result["evidence"]["probe"])
        self.assertEqual(3, result["saved_context"]["cursor"])
        self.assertEqual(20, len(result["messages"]["items"]))
        self.assertTrue(result["messages"]["has_more"])
        self.assertEqual(23, result["messages"]["next_cursor"])
        self.assertTrue(result["messages"]["items"][0]["body_truncated"])
        for key, state in actual["construction"].items():
            for field in ("ready", "provisional", "reasons"):
                self.assertEqual(before[key][field], state[field])
            brief = state["pins"][0]
            original = before[key]["pins"][0]
            self.assertNotIn("entries", brief)
            self.assertEqual(3677, brief["entry_count"])
            self.assertEqual({k: v for k, v in original.items() if k != "entries"},
                             {k: v for k, v in brief.items() if k not in ("entry_count", "entries_sha256")})
        self.assertLess(len(json.dumps(result)), 20000)

    def test_pin_digest_covers_mode_object_and_path_at_first_middle_last_positions(self):
        construction = self.large_construction()
        pin = construction["T2"]["pins"][0]
        expected = hashlib.sha256(json.dumps(
            pin["entries"], ensure_ascii=False, separators=(",", ":")).encode("utf-8")).hexdigest()
        original = _construction_brief(construction)["T2"]["pins"][0]["entries_sha256"]
        self.assertEqual(expected, original)
        self.assertEqual(original, _construction_brief(copy.deepcopy(construction))["T2"]["pins"][0][
            "entries_sha256"])
        for position in (0, len(pin["entries"]) // 2, len(pin["entries"]) - 1):
            metadata, name = pin["entries"][position].split("\t", 1)
            mode, kind, object_id = metadata.split(" ")
            variants = ["100755 " + kind + " " + object_id + "\t" + name,
                        mode + " " + kind + " " + "c" * 40 + "\t" + name,
                        metadata + "\t" + name + ".renamed"]
            for entry in variants:
                with self.subTest(position=position, entry=entry):
                    changed = copy.deepcopy(construction)
                    changed["T2"]["pins"][0]["entries"][position] = entry
                    digest = _construction_brief(changed)["T2"]["pins"][0]["entries_sha256"]
                    self.assertNotEqual(original, digest)
        before = copy.deepcopy(construction)
        _construction_brief(construction)
        self.assertEqual(before, construction)

    def test_coordinator_brief_never_replaces_pins_sealed_into_launch_request(self):
        self.tasks["T2"].update(depends=["T1"], consumes={
            "T1": {"paths": ["source.txt"], "allow_candidate": True}})
        self.setup_coordinator()
        self.git("add", "docs")
        self.git("commit", "-qm", "coordinator fixture")
        self.finish()
        full = resolve(self.board, self.tasks["T2"], {})["pins"]
        result = coordinator_packet(self.root, self.plan, self.tasks, self.board)
        brief = result["work_options"]["construction"]["T2"]["pins"][0]
        self.assertNotIn("entries", brief)
        self.assertIsNone(brief["candidate"])
        self.assertEqual(len(full[0]["entries"]), brief["entry_count"])
        proxy = SimpleNamespace(Popen=lambda *a, **k: SimpleNamespace(pid=112233),
                                STDOUT=subprocess.STDOUT,
                                CREATE_NO_WINDOW=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        with patch("workboard.dispatch.subprocess", proxy):
            request = launch(self.root, self.plan, self.tasks, self.board, "T2")
        self.assertEqual(full, request["dependency_pins"])
        self.assertEqual(full, json.loads(self.board.claims()["T2"]["details"])["dependency_pins"])
        saved = read_json(Path(request["prompt"]).parent / "request.json")
        self.assertEqual(full, saved["dependency_pins"])
        self.assertNotIn("entry_count", saved["dependency_pins"][0])
        self.assertIn("entries", saved["dependency_pins"][0])

    def test_enabled_response_reuses_ready_but_next_response_sees_new_claim(self):
        self.setup_coordinator()
        with patch.object(self.board, "ready", wraps=self.board.ready) as calls:
            first = coordinator_packet(self.root, self.plan, self.tasks, self.board)
            self.assertEqual(1, calls.call_count)
            self.assertEqual(["T1", "T2"], first["ready"])
            self.assertEqual(first["ready"], first["after_start_authorization"])
            self.board.claim(self.plan, self.tasks, "T1", "worker")
            calls.reset_mock()
            second = coordinator_packet(self.root, self.plan, self.tasks, self.board)
            self.assertEqual(1, calls.call_count)
            self.assertEqual(["T2"], second["ready"])
            self.assertEqual(second["ready"], second["after_start_authorization"])

    def test_disabled_response_separately_checks_current_and_authorized_ready(self):
        self.setup_coordinator()
        self.plan["execution_enabled"] = False
        with patch.object(self.board, "ready", wraps=self.board.ready) as calls:
            result = coordinator_packet(self.root, self.plan, self.tasks, self.board)
            self.assertEqual(2, calls.call_count)
        self.assertEqual([], result["ready"])
        self.assertEqual(["T1", "T2"], result["after_start_authorization"])

    def test_dispatch_respects_remaining_slots_and_coordinator_priority(self):
        self.setup_coordinator()
        write_json(self.root / "docs/plan/coordinator.json", {"first_wave_priority": ["T2", "T1"]})
        self.plan["max_workers"] = 1
        self.assertEqual(["T2"], [x["task"] for x in dispatch_plan(self.root, self.plan, self.tasks, self.board)])
        self.board.claim(self.plan, self.tasks, "T1", "worker")
        self.assertEqual([], dispatch_plan(self.root, self.plan, self.tasks, self.board))

    def test_compact_packet_enforces_its_own_read_budget(self):
        self.setup_coordinator()
        (self.root / "card.md").write_text("x" * 10001, encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "read packet too large"):
            coordinator_packet(self.root, self.plan, self.tasks, self.board)

    def test_handoff_gate_supports_execution_stage_without_launching_workers(self):
        self.setup_coordinator()
        preparations = []
        for task_id in ("T010", "T020", "T030", "T040"):
            self.tasks[task_id] = {**self.tasks["T1"], "id": task_id, "kind": "preparation"}
            preparations.append({"id": task_id, "state": "implemented"})
        self.plan["tasks"] = list(self.tasks.values())
        self.plan["suites"] = {"probe": {"inputs": ["source.txt"]}}
        for task in self.plan["tasks"]:
            task["suites"] = ["probe"]
            task["outputs"] = ["source.txt"]
            if task["kind"] == "execution":
                task["write"] = task["write"] + ["docs/requests/" + task["id"] + "/"]
        self.save_plan()
        write_json(self.root / "LEDGER.json", {"mode": "execution", "preparation": preparations})
        write_json(self.root / "docs/plan/requirements.json", {
            "scope_version": 1, "capabilities": [
                {"id": "R%02d" % i, "state": "not_accepted", "preparatory_tasks": ["T1"], "product_evidence": []}
                for i in range(1, 28)]
        })
        spec = importlib.util.spec_from_file_location("handoff_probe", REPO / "tools/check_handoff.py")
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
        module.ROOT = self.root
        with contextlib.redirect_stdout(io.StringIO()) as output:
            module.main()
        self.assertTrue(json.loads(output.getvalue())["execution_enabled"])
        self.assertEqual({}, self.board.claims())
