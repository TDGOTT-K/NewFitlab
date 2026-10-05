import json
from unittest.mock import patch

from support import BoardCase
from workboard.candidates import clear_change, invalidate, publish, worker_control
from workboard.dependencies import resolve, same_product_contract, states, validate_contracts
from workboard.planning import work_options


class ConstructionTests(BoardCase):
    def setUp(self):
        super().setUp()
        self.tasks["T1"]["outputs"] = ["source.txt"]
        self.tasks["T2"].update(depends=["T1"], outputs=["second.txt"], consumes={
            "T1": {"paths": ["source.txt"], "allow_candidate": True}})

    def commit(self, path, text):
        (self.root / path).write_text(text, encoding="utf-8")
        self.git("add", path)
        self.git("commit", "-qm", path)
        return self.git("rev-parse", "HEAD")

    def checkpoint(self):
        token = self.board.claim(self.plan, self.tasks, "T1", "worker")
        base = self.git("rev-parse", "HEAD")
        head = self.commit("source.txt", "candidate implementation")
        self.board.submit("T1", "worker", token["epoch"], {"head": head, "base": base})
        return token

    def publish(self, task="T1"):
        with patch("workboard.development.inspect_development", side_effect=[
                {"current": True, "kind": "build"}, {"current": True, "kind": "test"}]):
            return publish(self.board, self.tasks, task, "reviewer", ["build", "test"], "interface reviewed")

    def test_stable_accepted_artifact_unlocks_even_when_reading_and_suite_evidence_stale(self):
        self.finish()
        self.commit("card.md", "new reading instructions")
        self.assertFalse(self.board.accepted(self.tasks, self.plan)["T1"]["current"])
        self.assertEqual(["T2"], self.board.ready(self.plan, self.tasks))
        pin = resolve(self.board, self.tasks["T2"], {})["pins"][0]
        self.assertEqual("accepted_artifacts", pin["kind"])
        self.commit("source.txt", "actual changed input")
        self.assertNotIn("T2", self.board.ready(self.plan, self.tasks))

    def test_uncommitted_consumed_artifact_changes_block_even_with_same_head(self):
        self.finish()
        (self.root / "source.txt").write_text("dirty", encoding="utf-8")
        self.assertFalse(resolve(self.board, self.tasks["T2"], {})["ready"])

    def test_directory_pin_detects_added_and_deleted_files(self):
        (self.root / "material").mkdir()
        self.commit("material/a.txt", "a")
        self.tasks["T1"]["write"] = ["material/"]
        self.tasks["T2"]["consumes"]["T1"]["paths"] = ["material/"]
        self.finish()
        self.assertTrue(resolve(self.board, self.tasks["T2"], {})["ready"])
        (self.root / "material/new.txt").write_text("untracked", encoding="utf-8")
        self.assertFalse(resolve(self.board, self.tasks["T2"], {})["ready"])
        (self.root / "material/new.txt").unlink()
        (self.root / "material/a.txt").unlink()
        self.assertFalse(resolve(self.board, self.tasks["T2"], {})["ready"])

    def test_reviewed_candidate_allows_start_but_never_final_acceptance_or_second_layer(self):
        self.checkpoint()
        self.assertNotIn("T2", self.board.ready(self.plan, self.tasks))
        self.publish()
        self.assertEqual(["T2"], self.board.ready(self.plan, self.tasks))
        token = self.board.claim(self.plan, self.tasks, "T2", "consumer")
        base = self.git("rev-parse", "HEAD")
        head = self.commit("second.txt", "consumer implementation")
        self.board.submit("T2", "consumer", token["epoch"], {"head": head, "base": base})
        with self.assertRaisesRegex(ValueError, "dependency must be accepted"):
            self.board.accept(self.tasks["T2"], "reviewer", [])
        with self.assertRaisesRegex(ValueError, "dependency must be accepted"):
            self.publish("T2")
        self.board.accept(self.tasks["T1"], "reviewer", [])
        self.board.accept(self.tasks["T2"], "reviewer", [])
        self.assertEqual("accepted", self.board.claims()["T2"]["state"])

    def test_candidate_opt_out_and_failed_development_receipts_remain_blocked(self):
        self.checkpoint()
        for result in ({"current": False, "kind": "test"}, {"current": True, "kind": "build"}):
            with patch("workboard.development.inspect_development", return_value=result):
                with self.assertRaisesRegex(ValueError, "typed dev-build"):
                    publish(self.board, self.tasks, "T1", "reviewer", ["receipt"], "reviewed")
        self.publish()
        self.tasks["T2"]["consumes"]["T1"]["allow_candidate"] = False
        self.assertNotIn("T2", self.board.ready(self.plan, self.tasks))

    def test_consumer_can_evolve_approved_shared_wiring_but_not_unrelated_upstream_change(self):
        self.finish()
        self.tasks["T2"]["write"].append("source.txt")
        token = self.board.claim(self.plan, self.tasks, "T2", "consumer")
        base = self.git("rev-parse", "HEAD")
        head = self.commit("source.txt", "new host wiring")
        self.board.submit("T2", "consumer", token["epoch"], {"head": head, "base": base})
        self.tasks["T2"]["outputs"] = ["source.txt"]
        self.board.accept(self.tasks["T2"], "reviewer", [])
        self.assertEqual("accepted", self.board.claims()["T2"]["state"])
        self.commit("source.txt", "unreviewed later wiring")
        with self.assertRaisesRegex(ValueError, "differs"):
            self.board.accept(self.tasks["T2"], "reviewer", [])

    def test_published_checkpoint_releases_shared_writes_without_redispatching_itself(self):
        self.checkpoint()
        self.tasks["T2"]["write"].append("source.txt")
        self.assertEqual([], self.board.ready(self.plan, self.tasks))
        self.publish()
        self.assertEqual(["T2"], self.board.ready(self.plan, self.tasks))
        construction = states(self.board, self.tasks, {})
        options = work_options(self.plan, self.tasks, self.board.claims(), {},
                               construction=construction, checkpoints=["T1"])
        self.assertEqual(["T2"], options["parallel_batch"])
        self.plan["execution_enabled"] = False
        self.assertEqual([], self.board.ready(self.plan, self.tasks))

    def test_scoped_repair_fences_only_affected_consumers_and_blocks_new_starts(self):
        self.finish()
        self.tasks["T3"] = {**self.tasks["T2"], "id": "T3", "depends": [], "consumes": {}, "write": ["third.txt"]}
        token = self.board.claim(self.plan, self.tasks, "T2", "consumer")
        self.board.claim(self.plan, self.tasks, "T3", "independent")
        change = invalidate(self.board, self.tasks, "T1", "reviewer", ["source.txt"], "units corrected")
        self.assertEqual(["T2"], change["affected"])
        self.assertEqual("stop", worker_control(self.board, "T2")["action"])
        self.assertEqual("continue", worker_control(self.board, "T3")["action"])
        with self.assertRaisesRegex(ValueError, "dependency changed"):
            self.board.submit("T2", "consumer", token["epoch"], {"head": self.git("rev-parse", "HEAD")})
        self.assertFalse(resolve(self.board, self.tasks["T2"], {})["ready"])
        with self.assertRaisesRegex(ValueError, "replacement"):
            clear_change(self.board, change["change"], "reviewer", "not fixed yet")
        self.board.accept(self.tasks["T1"], "reviewer", [])
        clear_change(self.board, change["change"], "reviewer", "reviewed no semantic change needed")
        self.assertEqual("stop", worker_control(self.board, "T2")["action"])
        self.board.recover("T2", "coordinator", "fake worker stopped, checkout inspected")
        self.board.claim(self.plan, self.tasks, "T2", "resumed")
        self.assertEqual("continue", worker_control(self.board, "T2")["action"])

    def test_repair_propagates_through_accepted_intermediate_dependencies(self):
        self.finish()
        self.commit("second.txt", "intermediate")
        self.finish("T2")
        self.tasks["T3"] = {**self.tasks["T2"], "id": "T3", "depends": ["T2"], "write": ["third.txt"],
                            "consumes": {"T2": {"paths": ["second.txt"], "allow_candidate": True}}}
        self.board.claim(self.plan, self.tasks, "T3", "worker3")
        change = invalidate(self.board, self.tasks, "T1", "reviewer", ["source.txt"], "shared contract change")
        self.assertEqual(["T3"], change["affected"])
        self.assertFalse(resolve(self.board, self.tasks["T3"], {})["ready"])

    def test_unrelated_provider_paths_do_not_hold_consumer(self):
        self.tasks["T1"]["write"].append("unrelated.txt")
        self.finish()
        self.board.claim(self.plan, self.tasks, "T2", "consumer")
        change = invalidate(self.board, self.tasks, "T1", "reviewer", ["unrelated.txt"], "unrelated fix")
        self.assertEqual([], change["affected"])
        self.assertEqual("continue", worker_control(self.board, "T2")["action"])

    def test_closed_repair_does_not_revalidate_old_transitive_acceptance(self):
        self.finish()
        self.commit("second.txt", "intermediate")
        self.finish("T2")
        downstream = {**self.tasks["T2"], "id": "T3", "depends": ["T2"],
                      "consumes": {"T2": {"paths": ["second.txt"], "allow_candidate": True}}}
        self.tasks["T3"] = downstream
        change = invalidate(self.board, self.tasks, "T1", "reviewer", ["source.txt"], "semantics reconsidered")
        self.board.accept(self.tasks["T1"], "reviewer", [])
        clear_change(self.board, change["change"], "reviewer", "upstream revalidated")
        self.assertFalse(resolve(self.board, downstream, {})["ready"])
        self.board.accept(self.tasks["T2"], "reviewer", [])
        self.assertTrue(resolve(self.board, downstream, {})["ready"])

    def test_shared_wiring_evolution_cannot_hide_untracked_consumed_inputs(self):
        (self.root / "material").mkdir()
        self.commit("material/a.txt", "provider")
        self.tasks["T1"]["write"] = ["material/"]
        self.tasks["T1"]["outputs"] = ["material/a.txt"]
        self.tasks["T2"]["consumes"]["T1"]["paths"] = ["material/"]
        self.tasks["T2"]["write"] = ["material/"]
        self.tasks["T2"]["outputs"] = ["material/a.txt"]
        self.finish()
        token = self.board.claim(self.plan, self.tasks, "T2", "consumer")
        base = self.git("rev-parse", "HEAD")
        head = self.commit("material/a.txt", "new wiring")
        self.board.submit("T2", "consumer", token["epoch"], {"head": head, "base": base})
        (self.root / "material/untracked.txt").write_text("not reviewed", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "dependency must be accepted"):
            self.board.accept(self.tasks["T2"], "reviewer", [])

    def test_schema_requires_real_dependency_and_provider_paths(self):
        validate_contracts(self.tasks)
        self.tasks["T2"]["consumes"]["T1"]["paths"] = ["card.md"]
        with self.assertRaisesRegex(ValueError, "provider"):
            validate_contracts(self.tasks)
        self.assertTrue(same_product_contract({"write": ["a"]}, {"write": ["a"], "work_kind": "reference"}))
        self.assertFalse(same_product_contract({"write": ["a"]}, {"write": ["b"]}))
