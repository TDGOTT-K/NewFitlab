"""Dependency races and retained-checkout reconciliation use temporary Git repositories, never models."""
import json
import subprocess
import sys
import threading
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

from support import BoardCase
from workboard.candidates import clear_change, invalidate, publish, worker_control
from workboard.development import dev_build, dev_test, inspect_development
from workboard.dependencies import holds, resolve
from workboard.dispatch import launch
from workboard.evidence import run_suite
from workboard.model import read_json, write_json
from workboard.store import Board


class DependencyRecoveryTests(BoardCase):
    def setUp(self):
        super().setUp()
        self.tasks["T1"]["outputs"] = ["source.txt"]
        self.tasks["T2"]["outputs"] = ["second.txt"]

    def pin_source(self):
        self.tasks["T2"].update(depends=["T1"], consumes={
            "T1": {"paths": ["source.txt"], "allow_candidate": False}})

    def test_mixed_pinned_and_legacy_dependencies_both_hold_running_consumers(self):
        self.finish("T1")
        (self.root / "second.txt").write_text("legacy output", encoding="utf-8")
        self.git("add", "second.txt")
        self.git("commit", "-qm", "legacy output")
        self.finish("T2")
        self.tasks["T3"] = {**self.tasks["T1"], "id": "T3", "depends": ["T1", "T2"],
                            "write": ["third.txt"], "outputs": ["third.txt"], "consumes": {
                                "T1": {"paths": ["source.txt"], "allow_candidate": False}}}
        token = self.board.claim(self.plan, self.tasks, "T3", "mixed-worker")
        details = json.loads(self.board.claims()["T3"]["details"])
        self.assertEqual(["T1"], [pin["task"] for pin in details["dependency_pins"]])
        result = invalidate(self.board, self.tasks, "T2", "reviewer", ["second.txt"], "legacy contract fix")
        self.assertEqual(["T3"], result["affected"])
        self.assertEqual(1, len(holds(self.board, "T3", token["epoch"])))
        self.assertEqual("stop", worker_control(self.board, "T3")["action"])
        with self.assertRaisesRegex(ValueError, "dependency changed"):
            self.board.submit("T3", "mixed-worker", token["epoch"], {"head": self.git("rev-parse", "HEAD")})

    def test_invalidation_serializes_with_concurrent_claim_before_impact_snapshot(self):
        self.finish("T1")
        self.pin_source()
        begin, attempting, done = threading.Event(), threading.Event(), threading.Event()
        outcome = []

        def competing_claim():
            second = Board(self.root, self.board.path)
            try:
                if not begin.wait(5):
                    outcome.append("never signalled")
                    return
                attempting.set()
                try:
                    second.claim(self.plan, self.tasks, "T2", "concurrent-worker")
                    outcome.append("claimed")
                except ValueError as error:
                    outcome.append(str(error))
            except BaseException as error:
                outcome.append(error)
            finally:
                second.close()
                done.set()

        original = self.board.claims

        def impact_snapshot():
            snapshot = original()
            self.assertTrue(self.board.db.in_transaction, "impact scan must hold the claim write lock")
            begin.set()
            self.assertTrue(attempting.wait(5))
            self.assertFalse(done.wait(0.15), "claim must wait until invalidation records its repair")
            return snapshot

        thread = threading.Thread(target=competing_claim)
        thread.start()
        try:
            with patch.object(self.board, "claims", side_effect=impact_snapshot):
                result = invalidate(self.board, self.tasks, "T1", "reviewer", ["source.txt"], "repair race")
        finally:
            begin.set()
            thread.join(timeout=5)
        self.assertFalse(thread.is_alive())
        self.assertEqual([], result["affected"])
        self.assertEqual(1, len(outcome))
        self.assertIn("dependent", outcome[0])
        self.assertNotIn("T2", self.board.claims())
        self.assertFalse(resolve(self.board, self.tasks["T2"], {})["ready"])

    def test_open_repair_blocks_legacy_new_claim_and_held_epoch_recovery(self):
        self.finish("T1")
        self.tasks["T2"]["depends"] = ["T1"]
        token = self.board.claim(self.plan, self.tasks, "T2", "legacy-worker")
        invalidate(self.board, self.tasks, "T1", "reviewer", ["source.txt"], "known defect before edits")
        self.board.recover("T2", "coordinator", "fixture worker stopped and retained tree inspected")
        accepted = self.board.accepted(self.tasks, self.plan)
        self.assertTrue(accepted["T1"]["current"], "no bytes changed yet; repair itself must block")
        self.assertFalse(resolve(self.board, self.tasks["T2"], accepted)["ready"])
        with self.assertRaisesRegex(ValueError, "dependent"):
            self.board.claim(self.plan, self.tasks, "T2", "new-epoch-worker")
        with self.assertRaisesRegex(ValueError, "stale claim"):
            self.board.submit("T2", "legacy-worker", token["epoch"], {"head": self.git("rev-parse", "HEAD")})

    def fake_launch(self, resume=False):
        import subprocess
        proxy = SimpleNamespace(Popen=lambda *args, **kwargs: SimpleNamespace(pid=112233),
                                STDOUT=subprocess.STDOUT,
                                CREATE_NO_WINDOW=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        with patch("workboard.dispatch.subprocess", proxy):
            return launch(self.root, self.plan, self.tasks, self.board, "T2", resume=resume)

    def stop_request(self, request):
        run = Path(request["prompt"]).parent
        write_json(run / "exit.json", {"exit_code": 1, "timed_out": False,
                                       "worktree": request["worktree"], "base": request["base"],
                                       "dependency_hold": "fixture stopped", "model_started": False})
        return run, {name: (run / name).read_bytes() for name in ("request.json", "exit.json", "prompt.txt")}

    def worker_commit(self, worktree):
        (worktree / "second.txt").write_text("retained worker implementation", encoding="utf-8")
        from workboard.model import git
        git(worktree, "add", "second.txt")
        git(worktree, "commit", "-qm", "consumer implementation")
        return git(worktree, "rev-parse", "HEAD")

    def test_rebase_dependency_repair_resumes_original_tree_and_accepts_scoped_worker_output(self):
        from workboard.model import git
        self.finish("T1")
        self.pin_source()
        original = self.fake_launch()
        worktree = Path(original["worktree"])
        worker_head = self.worker_commit(worktree)
        old_run, old_bytes = self.stop_request(original)
        change = invalidate(self.board, self.tasks, "T1", "reviewer", ["source.txt"], "dependency fixed")
        (self.root / "source.txt").write_text("reviewed corrected dependency", encoding="utf-8")
        self.git("add", "source.txt")
        self.git("commit", "-qm", "provider repair on main")
        repaired_main = self.git("rev-parse", "HEAD")
        self.board.accept(self.tasks["T1"], "reviewer", [])
        clear_change(self.board, change["change"], "reviewer", "replacement accepted on main")
        self.board.recover("T2", "coordinator", "fixture stopped; rebase retained source onto reviewed main")
        with self.assertRaisesRegex(ValueError, "reconciliation"):
            self.fake_launch(resume=True)
        self.assertEqual("released", self.board.claims()["T2"]["state"])
        git(worktree, "rebase", repaired_main)
        rebased_head = git(worktree, "rev-parse", "HEAD")
        self.assertNotEqual(worker_head, rebased_head)
        resumed = self.fake_launch(resume=True)
        self.assertEqual(original["worktree"], resumed["worktree"])
        self.assertEqual(original["branch"], resumed["branch"])
        self.assertEqual(original["base"], resumed["previous_base"])
        self.assertEqual(repaired_main, resumed["base"])
        self.assertEqual(original["claim"]["epoch"], resumed["resumed_from"])
        self.assertEqual(original["claim"]["epoch"], resumed["checkout_epoch"])
        self.assertEqual("continue", worker_control(self.board, "T2")["action"])
        self.assertEqual("retained worker implementation", (worktree / "second.txt").read_text())
        self.assertNotEqual(original["dependency_pins"], resumed["dependency_pins"])
        self.board.submit("T2", resumed["claim"]["owner"], resumed["claim"]["epoch"], {"head": rebased_head})
        self.git("cherry-pick", rebased_head)
        self.board.accept(self.tasks["T2"], "reviewer", [], self.git("rev-parse", "HEAD"))
        self.assertEqual("accepted", self.board.claims()["T2"]["state"])
        for name, contents in old_bytes.items():
            self.assertEqual(contents, (old_run / name).read_bytes(), name)
        self.assertEqual(original, read_json(old_run / "request.json"))

    def test_resume_without_main_changes_retains_original_base_and_draft(self):
        self.finish("T1")
        self.pin_source()
        original = self.fake_launch()
        draft = Path(original["worktree"]) / "second.txt"
        draft.write_text("uncommitted draft preserved", encoding="utf-8")
        old_run, old_bytes = self.stop_request(original)
        self.board.recover("T2", "coordinator", "fixture stopped with original draft inspected")
        resumed = self.fake_launch(resume=True)
        self.assertEqual(original["base"], resumed["base"])
        self.assertEqual(original["base"], resumed["previous_base"])
        self.assertEqual("uncommitted draft preserved", draft.read_text())
        for name, contents in old_bytes.items():
            self.assertEqual(contents, (old_run / name).read_bytes(), name)

    def test_shared_pinned_source_edits_resume_but_new_provider_base_requires_rebase(self):
        from workboard.model import git
        self.finish("T1")
        self.pin_source()
        self.tasks["T2"]["write"].append("source.txt")
        original = self.fake_launch()
        request = original
        worktree = Path(original["worktree"])
        shared = worktree / "source.txt"
        for mode in ("committed", "dirty"):
            with self.subTest(mode=mode):
                contents = "consumer shared source " + mode
                shared.write_text(contents, encoding="utf-8")
                if mode == "committed":
                    git(worktree, "add", "source.txt")
                    git(worktree, "commit", "-qm", "authorized consumer shared source edit")
                old_run, old_bytes = self.stop_request(request)
                self.board.recover("T2", "coordinator", "fixture stopped; own shared source edits inspected")
                request = self.fake_launch(resume=True)
                self.assertEqual(original["worktree"], request["worktree"])
                self.assertEqual(original["branch"], request["branch"])
                self.assertEqual(original["base"], request["base"])
                self.assertEqual(original["dependency_pins"], request["dependency_pins"])
                self.assertEqual(contents, shared.read_text())
                self.assertEqual(mode == "dirty", bool(git(worktree, "diff", "--name-only", "HEAD")))
                for name, data in old_bytes.items():
                    self.assertEqual(data, (old_run / name).read_bytes(), name)
        old_run, old_bytes = self.stop_request(request)
        self.board.recover("T2", "coordinator", "fixture stopped before upstream replacement")
        (self.root / "source.txt").write_text("upstream replacement baseline", encoding="utf-8")
        self.git("add", "source.txt")
        self.git("commit", "-qm", "reviewed upstream replacement")
        self.board.accept(self.tasks["T1"], "reviewer", [])
        with self.assertRaisesRegex(ValueError, "dependency reconciliation"):
            self.fake_launch(resume=True)
        self.assertEqual("released", self.board.claims()["T2"]["state"])
        self.assertEqual("consumer shared source dirty", shared.read_text())
        for name, data in old_bytes.items():
            self.assertEqual(data, (old_run / name).read_bytes(), name)

    def test_typed_proofs_publish_candidate_and_close_real_consumer_acceptance(self):
        project = "tests/Checkpoint/Checkpoint.csproj"
        directory = self.root / "tests/Checkpoint"
        directory.mkdir(parents=True)
        (directory / "Checkpoint.csproj").write_text("<Project />", encoding="utf-8")
        (directory / "CheckpointTests.cs").write_text("class CheckpointTests {}", encoding="utf-8")
        (directory / "packages.lock.json").write_text("{}", encoding="utf-8")
        write_json(self.root / "global.json", {"sdk": {"version": "10.0.401"}})
        self.git("add", "tests", "global.json")
        self.git("commit", "-qm", "typed development fixture")
        token = self.board.claim(self.plan, self.tasks, "T1", "producer")
        base = self.git("rev-parse", "HEAD")
        (self.root / "source.txt").write_text("reviewed candidate output", encoding="utf-8")
        self.git("add", "source.txt")
        self.git("commit", "-qm", "producer checkpoint")
        head = self.git("rev-parse", "HEAD")
        self.board.submit("T1", "producer", token["epoch"], {"head": head, "base": base})
        sdk = self.root / ".tools/dotnet/dotnet.exe"
        sdk.parent.mkdir(parents=True)
        sdk.write_bytes(b"dotnet subprocess substitute")
        calls = []

        def sdk_version(command, **kwargs):
            self.assertEqual([str(sdk), "--version"], command)
            return subprocess.CompletedProcess(command, 0, stdout="10.0.401\n", stderr="")

        def dotnet_execute(command, root, log, timeout, **kwargs):
            self.assertEqual(str(sdk), command[0])
            self.assertEqual(project, command[2])
            self.assertIsNotNone(kwargs["slot"])
            calls.append(command[1])
            log.write_bytes((command[1] + " fixture executed\n").encode("utf-8"))
            if command[1] == "test":
                report = ('<TestRun><ResultSummary><Counters total="2" passed="2" failed="0" '
                          'notExecuted="0" /></ResultSummary></TestRun>')
                (log.parent / "checkpoint.trx").write_text(report, encoding="utf-8")
            return {"exit_code": 0, "timed_out": False, "seconds": 0.01}

        with patch.dict("os.environ", {"NENGINE_DOTNET_ROOT": str(sdk.parent)}), \
                patch("workboard.environment.subprocess", SimpleNamespace(run=sdk_version)), \
                patch("workboard.probes.execute", side_effect=dotnet_execute):
            build = dev_build(self.root, project)
            test = dev_test(self.root, project, "FullyQualifiedName~CheckpointTests")
        self.assertEqual(["build", "test"], calls)
        for result in (build, test):
            self.assertTrue(result["passed"])
            self.assertFalse(result["acceptance_evidence"])
            self.assertEqual(result["source_before"], result["source_after"])
            self.assertTrue(inspect_development(self.root, result["receipt"])["current"])
        self.assertEqual(2, test["tests"]["passed"])
        candidate = publish(self.board, self.tasks, "T1", "reviewer",
                            [build["receipt"], test["receipt"]], "producer interface reviewed")
        self.assertEqual(head, candidate["head"])
        self.assertEqual({"build", "test"}, {check["kind"] for check in candidate["checks"]})
        self.pin_source()
        self.tasks["T2"]["consumes"]["T1"]["allow_candidate"] = True
        consumer = self.board.claim(self.plan, self.tasks, "T2", "consumer")
        pins = json.loads(self.board.claims()["T2"]["details"])["dependency_pins"]
        self.assertEqual("candidate", pins[0]["kind"])
        self.assertEqual(candidate["id"], pins[0]["candidate"])
        consumer_base = self.git("rev-parse", "HEAD")
        (self.root / "second.txt").write_text("consumer implementation", encoding="utf-8")
        self.git("add", "second.txt")
        self.git("commit", "-qm", "consumer checkpoint")
        self.board.submit("T2", "consumer", consumer["epoch"],
                          {"head": self.git("rev-parse", "HEAD"), "base": consumer_base})
        with self.assertRaisesRegex(ValueError, "dependency must be accepted"):
            self.board.accept(self.tasks["T2"], "reviewer", [])
        self.assertEqual("submitted", self.board.claims()["T2"]["state"])
        self.board.accept(self.tasks["T1"], "reviewer", [])
        self.board.accept(self.tasks["T2"], "reviewer", [])
        self.assertEqual("accepted", self.board.claims()["T2"]["state"])
        self.assertEqual([], json.loads(self.board.db.execute(
            "SELECT evidence FROM acceptances WHERE task='T1'").fetchone()[0]))

    def test_verified_preparation_without_sql_acceptance_allows_legacy_final_acceptance(self):
        prep = {**self.tasks["T1"], "id": "T0", "kind": "preparation", "write": [],
                "outputs": [], "suites": ["prep"]}
        self.tasks["T0"] = prep
        self.tasks["T2"]["depends"] = ["T0"]
        self.plan["tasks"] = list(self.tasks.values())
        spec = {"inputs": ["source.txt"], "command": [sys.executable, "-c", "assert 2 + 2 == 4"],
                "timeout_seconds": 10}
        self.plan["suites"] = {"prep": spec}
        self.save_plan()
        write_json(self.root / "LEDGER.json", {"preparation": [{"id": "T0", "state": "verified"}]})
        self.git("add", "docs", "LEDGER.json")
        self.git("commit", "-qm", "verified preparation declaration")
        evidence = run_suite(self.root, "prep", spec)
        self.assertTrue(evidence["passed"])
        self.assertIsNone(self.board.db.execute("SELECT 1 FROM acceptances WHERE task='T0'").fetchone())
        accepted = self.board.claim_acceptances(self.plan, self.tasks, "T2")
        self.assertTrue(accepted["T0"]["current"])
        token = self.board.claim(self.plan, self.tasks, "T2", "legacy-consumer")
        base = self.git("rev-parse", "HEAD")
        (self.root / "second.txt").write_text("legacy consumer output", encoding="utf-8")
        self.git("add", "second.txt")
        self.git("commit", "-qm", "legacy consumer implementation")
        self.board.submit("T2", "legacy-consumer", token["epoch"],
                          {"head": self.git("rev-parse", "HEAD"), "base": base})
        self.board.accept(self.tasks["T2"], "reviewer", [])
        self.assertEqual("accepted", self.board.claims()["T2"]["state"])
