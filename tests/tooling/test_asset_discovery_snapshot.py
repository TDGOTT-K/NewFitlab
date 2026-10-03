import os
import subprocess
import sys
from pathlib import Path
from unittest.mock import patch

from support import Board, BoardCase
from workboard import model
from workboard.coordinator import coordinator_packet
from workboard.dispatch import launch
from workboard.evidence import catalog, inspect, run_suite
from workboard.model import AssetDiscovery, fingerprint, load_plan, machine_files, packet, write_json


class AssetDiscoverySnapshotTests(BoardCase):
    scope = "tests/NEngine.Tests/Fixtures/Native/"

    def fixture(self, name, data=b"fixture"):
        path = self.root / self.scope / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
        return path

    def configure(self):
        (self.root / ".gitignore").write_text("evidence/\n**/bin/\n", encoding="utf-8")
        self.fixture("graph.json")
        self.fixture("bin/seed.bin")
        self.tasks["T1"]["machine_read"] = [self.scope]
        self.tasks["T1"]["read"] = ["card.md", self.scope]
        self.tasks["T2"]["machine_read"] = [self.scope + "absent.json"]
        self.save_plan()
        write_json(self.root / "docs/plan/coordinator.json", {
            "requires_original_preparer": False, "read": ["card.md"], "role_card": "card.md",
            "read_budget_bytes": 10000, "first_wave_priority": ["T1", "T2"]
        })

    def spec(self, inputs):
        return {"inputs": inputs, "command": [sys.executable, "-c", "assert 2 + 2 == 4"],
                "timeout_seconds": 10}

    def link_directory(self, path, target):
        if os.name == "nt":
            subprocess.run(["cmd", "/c", "mklink", "/J", str(path), str(target)], check=True,
                           capture_output=True)
        else:
            path.symlink_to(target, target_is_directory=True)

    def unlink_directory(self, path):
        os.rmdir(path) if os.name == "nt" else path.unlink()

    def accept_first(self):
        self.tasks["T2"].pop("machine_read", None)
        self.save_plan()
        self.git("add", ".gitignore", "docs/plan", self.scope)
        self.git("commit", "-qm", "pin fixture base")
        token = self.board.claim(self.plan, self.tasks, "T1", "worker")
        base = self.git("rev-parse", "HEAD")
        (self.root / "source.txt").write_bytes(b"integrated")
        self.git("add", "source.txt")
        self.git("commit", "-qm", "worker artifact")
        self.board.submit("T1", "worker", token["epoch"], {"base": base, "head": self.git("rev-parse", "HEAD")})
        self.board.accept(self.tasks["T1"], "reviewer", [])

    def test_all_fields_match_default_and_each_declaration_and_git_list_are_discovered_once(self):
        self.configure()
        tracked = self.fixture("tracked.json")
        self.git("add", self.scope + "tracked.json")
        tracked.unlink()
        scopes = [["source.txt"], ["tests/"], [self.scope], ["missing.txt"], []]
        assets = [{"path": "oracle/missing/", "exclude_dirs": []}]
        expected = [fingerprint(self.root, s, assets) for s in scopes]
        packets = {k: packet(self.root, t) for k, t in self.tasks.items()}
        with patch("workboard.model.files", wraps=model.files) as lists, \
                patch("workboard.model._discover_machine", wraps=model._discover_machine) as discoveries:
            with AssetDiscovery(self.root) as snapshot:
                load_plan(self.root, discovery=snapshot)
                self.assertEqual(expected, [fingerprint(self.root, s, assets, discovery=snapshot) for s in scopes])
                actual = {k: packet(self.root, t, discovery=snapshot) for k, t in self.tasks.items()}
                self.assertEqual(packets, actual)
                self.assertEqual(1, lists.call_count)
                self.assertEqual(2, discoveries.call_count)
            with AssetDiscovery(self.root) as snapshot:
                self.assertEqual(expected, [fingerprint(self.root, s, assets, discovery=snapshot) for s in scopes])
                self.assertEqual(2, lists.call_count)
                self.assertEqual(4, discoveries.call_count)
        self.assertEqual("MISSING", expected[1]["files"][self.scope + "tracked.json"])
        self.assertIn(self.scope + "bin/seed.bin", expected[1]["files"])
        self.assertEqual([self.scope + "absent.json"], packets["T2"]["missing_machine_files"])

    def test_content_bytes_are_read_each_time_even_with_original_mtime_and_active_names(self):
        self.configure()
        source = self.root / "source.txt"
        original = Path.read_bytes
        reads = []

        def observe(path):
            reads.append(path)
            return original(path)

        with AssetDiscovery(self.root) as snapshot, patch.object(Path, "read_bytes", observe):
            first = fingerprint(self.root, ["source.txt"], discovery=snapshot)
            saved = source.stat()
            source.write_bytes(b"altered!")
            os.utime(source, ns=(saved.st_atime_ns, saved.st_mtime_ns))
            second = fingerprint(self.root, ["source.txt"], discovery=snapshot)
            self.assertNotEqual(first, second)
            self.assertEqual(2, reads.count(source))
        self.assertEqual(second, fingerprint(self.root, ["source.txt"]))

    def test_next_response_rediscovers_added_deleted_missing_and_changed_configuration(self):
        self.configure()

        def response():
            with AssetDiscovery(self.root) as snapshot:
                return (fingerprint(self.root, ["tests/"], discovery=snapshot),
                        {k: packet(self.root, t, discovery=snapshot) for k, t in self.tasks.items()})

        previous = response()
        additions = [self.fixture("new.json"), self.fixture("bin/new.bin"), self.fixture("absent.json")]
        current = response()
        self.assertNotEqual(previous, current)
        self.assertEqual([], current[1]["T2"]["missing_machine_files"])
        for path in additions:
            path.unlink()
        self.assertEqual(previous, response())
        self.tasks["T1"]["machine_read"] = [self.scope + "graph.json"]
        self.save_plan()
        current = response()
        self.assertNotEqual(previous, current)
        self.assertNotIn(self.scope + "bin/seed.bin", current[0]["files"])
        self.fixture("graph.json").unlink()
        self.assertEqual([self.scope + "graph.json"], response()[1]["T1"]["missing_machine_files"])
        self.tasks["T1"]["machine_read"] = [self.scope + "missing/"]
        self.save_plan()
        self.assertEqual([self.scope + "missing/"], response()[1]["T1"]["missing_machine_dirs"])

    def test_root_lifetime_required_and_changed_declarations_cannot_reuse_admission(self):
        self.configure()
        with AssetDiscovery(self.root) as snapshot:
            task = self.tasks["T2"]
            packet(self.root, task, discovery=snapshot)
            with self.assertRaisesRegex(ValueError, "missing machine material file"):
                self.board.input_stamp(task, discovery=snapshot)
            with self.assertRaisesRegex(ValueError, "workspace root"):
                fingerprint(self.root.parent, [], discovery=snapshot)
            changed = {**task, "machine_read": [self.scope + "bin/seed.bin"]}
            actual = packet(self.root, changed, discovery=snapshot)
            self.assertEqual([self.scope + "bin/seed.bin"], actual["machine_files"])
            changed["card"] = self.scope + "bin/seed.bin"
            with self.assertRaisesRegex(ValueError, "task card cannot"):
                packet(self.root, changed, discovery=snapshot)
            for value in (None, [1], ["../outside.json"], ["tests/fixtures/data./x.json"], ["docs/x.json"]):
                with self.subTest(value=value), self.assertRaises(ValueError):
                    packet(self.root, {**task, "machine_read": value}, discovery=snapshot)
            for budget in (1, 300001):
                with self.subTest(budget=budget), self.assertRaises(ValueError):
                    packet(self.root, {**task, "read_budget_bytes": budget}, discovery=snapshot)
        with self.assertRaisesRegex(ValueError, "active operation"):
            packet(self.root, self.tasks["T1"], discovery=snapshot)
        with self.assertRaisesRegex(ValueError, "cannot be reopened"):
            with snapshot:
                self.fail("closed snapshot was reopened")

    def test_platform_identity_and_real_link_or_reparse_rejection(self):
        self.configure()
        task = self.tasks["T1"]
        self.fixture("GRAPH.JSON", b"case neighbor")
        with AssetDiscovery(self.root) as snapshot:
            self.assertEqual(packet(self.root, task), packet(self.root, task, discovery=snapshot))
            alias = {**task, "machine_read": [self.scope + "GRAPH.JSON"]}
            self.assertEqual(packet(self.root, alias), packet(self.root, alias, discovery=snapshot))
        linked = self.root / self.scope / "link"
        destination = self.root / "docs"
        if os.name == "nt":
            subprocess.run(["cmd", "/c", "mklink", "/J", str(linked), str(destination)], check=True,
                           capture_output=True)
        else:
            linked.symlink_to(destination, target_is_directory=True)
        try:
            with AssetDiscovery(self.root) as snapshot:
                with self.assertRaisesRegex(ValueError, "linked machine material"):
                    packet(self.root, task, discovery=snapshot)
        finally:
            if os.name == "nt":
                os.rmdir(linked)
            else:
                linked.unlink()

    def test_coordinator_and_all_packets_share_discovery_and_next_response_is_fresh(self):
        self.configure()
        self.accept_first()
        self.save_plan()
        for name, inputs in (("one", ["source.txt"]), ("two", ["tests/"])):
            self.plan["suites"][name] = self.spec(inputs)
            self.assertTrue(run_suite(self.root, name, self.plan["suites"][name])["passed"])
        default_packets = {k: packet(self.root, t) for k, t in self.tasks.items()}
        default_accepted = self.board.accepted(self.tasks, self.plan)
        with patch("workboard.model.files", wraps=model.files) as lists, \
                patch("workboard.model._discover_machine", wraps=model._discover_machine) as discoveries:
            with AssetDiscovery(self.root) as snapshot:
                evidence = catalog(self.root, self.plan["suites"], discovery=snapshot)
                actual = {k: packet(self.root, t, discovery=snapshot) for k, t in self.tasks.items()}
                first = coordinator_packet(self.root, self.plan, self.tasks, self.board,
                                           evidence=evidence, discovery=snapshot)
                self.assertEqual(default_packets, actual)
                self.assertEqual(default_accepted, self.board.accepted(self.tasks, self.plan,
                                 evidence=evidence, discovery=snapshot))
                self.assertEqual(1, lists.call_count)
                self.assertEqual(2, discoveries.call_count)
            source = self.root / "source.txt"
            saved = source.stat()
            source.write_bytes(b"corrupted!")
            os.utime(source, ns=(saved.st_atime_ns, saved.st_mtime_ns))
            second = coordinator_packet(self.root, self.plan, self.tasks, self.board)
            self.assertEqual(2, lists.call_count)
            self.assertEqual(4, discoveries.call_count)
        self.assertEqual(["T2"], first["ready"])
        self.assertEqual(["T2"], second["ready"])
        self.assertIn("T1", second["revalidation_required"])
        self.assertTrue(first["evidence"]["one"]["current"])
        self.assertFalse(second["evidence"]["one"]["current"])

    def test_catalog_keeps_scope_memo_and_checks_every_real_artifact_and_default_call(self):
        self.configure()
        suites = {"one": self.spec(["source.txt"]), "two": self.spec(["tests/"])}
        receipts = [run_suite(self.root, name, suites[name]) for name in ("one", "one", "two")]
        self.assertTrue(all(r["passed"] for r in receipts))
        with AssetDiscovery(self.root) as snapshot, \
                patch("workboard.evidence.fingerprint", wraps=fingerprint) as hashes:
            first = catalog(self.root, suites, discovery=snapshot)
            self.assertEqual(2, hashes.call_count)
            damaged = self.root / next(iter(receipts[1]["artifacts"]))
            original = damaged.read_bytes()
            saved = damaged.stat()
            damaged.write_bytes(b"altered proof")
            os.utime(damaged, ns=(saved.st_atime_ns, saved.st_mtime_ns))
            second = {e["id"]: e for e in catalog(self.root, suites, discovery=snapshot)}
            self.assertEqual(4, hashes.call_count)
            self.assertTrue(second[receipts[0]["id"]]["current"])
            self.assertFalse(second[receipts[1]["id"]]["current"])
            damaged.unlink()
            self.assertFalse(inspect(self.root, receipts[1], suites)["current"])
            damaged.write_bytes(original)
        self.assertEqual(first, catalog(self.root, suites))
        binary = self.root / self.scope / "bin/seed.bin"
        saved = binary.stat()
        binary.write_bytes(b"changed")
        os.utime(binary, ns=(saved.st_atime_ns, saved.st_mtime_ns))
        after = {e["suite"]: e for e in catalog(self.root, suites)}
        self.assertTrue(after["one"]["current"])
        self.assertFalse(after["two"]["current"])

    def test_snapshot_hashing_releases_sqlite_read_lock_before_real_other_writer(self):
        self.configure()
        self.accept_first()
        other = Board(self.root)
        other.db.execute("PRAGMA busy_timeout=100")
        original = self.board.input_stamp
        writes = []

        def during_hash(task, **kwargs):
            other.message(task["id"], "other", "handoff", "real commit during snapshot hash")
            seq = other.inbox()[-1]["seq"]
            other.checkpoint_coordinator("other", seq, "read lock released")
            writes.append(seq)
            return original(task, **kwargs)

        try:
            with AssetDiscovery(self.root) as snapshot, patch.object(self.board, "input_stamp", during_hash):
                self.assertTrue(self.board.accepted(self.tasks, discovery=snapshot)["T1"]["current"])
            self.assertEqual([1], writes)
            self.assertEqual(1, self.board.coordinator_state()["cursor"])
        finally:
            other.close()

    def test_claim_launch_and_accept_recheck_actual_machine_and_dependency_state_after_read(self):
        self.configure()
        self.accept_first()
        self.tasks["T2"]["depends"] = ["T1"]
        self.save_plan()
        self.git("add", "docs/plan/tasks.json")
        self.git("commit", "-qm", "pin dependency declaration")
        with AssetDiscovery(self.root) as snapshot:
            previous = self.board.accepted(self.tasks, self.plan, discovery=snapshot)
            self.assertTrue(previous["T1"]["current"])
            self.assertEqual(["T2"], self.board.ready(self.plan, self.tasks, accepted=previous))
            missing = self.root / self.scope / "bin/seed.bin"
            missing.unlink()
            with self.assertRaisesRegex(ValueError, "gated, dependent"):
                self.board.claim(self.plan, self.tasks, "T2", "new-worker")
            with self.assertRaises(ValueError):
                launch(self.root, self.plan, self.tasks, self.board, "T2")
            self.assertNotIn("T2", self.board.claims())
            self.assertFalse((self.root / ".worktrees").exists())
            self.tasks["T1"]["machine_read"] = [self.scope + "bin/seed.bin"]
            with self.assertRaisesRegex(ValueError, "missing machine material"):
                self.board.accept(self.tasks["T1"], "reviewer", [])
            self.assertFalse(self.board.accepted(self.tasks, self.plan)["T1"]["current"])

    def test_active_snapshot_rechecks_real_parent_junction_before_every_consumer(self):
        self.configure()
        task = self.tasks["T1"]
        parent = self.root / self.scope / "bin"
        parked = self.root / "parked"
        consumers = [lambda d: packet(self.root, task, discovery=d),
                     lambda d: fingerprint(self.root, [self.scope], discovery=d),
                     lambda d: self.board.input_stamp(task, discovery=d)]
        with AssetDiscovery(self.root) as snapshot, \
                patch("workboard.model.files", wraps=model.files) as lists, \
                patch("workboard.model._discover_machine", wraps=model._discover_machine) as discoveries:
            for consume in consumers:
                consume(snapshot)
            counts = (lists.call_count, discoveries.call_count)
            self.assertEqual((1, 2), counts)
            parent.rename(parked)
            self.link_directory(parent, parked)
            try:
                for consume in consumers:
                    with self.subTest(consume=consume), self.assertRaisesRegex(ValueError, "linked machine material"):
                        consume(snapshot)
                self.assertEqual(counts, (lists.call_count, discoveries.call_count))
                for consume in consumers:
                    with self.subTest(default=consume), self.assertRaisesRegex(ValueError, "linked machine material"):
                        consume(None)
            finally:
                self.unlink_directory(parent)
                parked.rename(parent)

    def test_active_snapshot_rechecks_declaration_types_and_actual_card_identity(self):
        self.configure()
        card = self.root / "cards/graph.json"
        card.parent.mkdir()
        card.write_bytes(b"human card")
        task = {**self.tasks["T1"], "card": "cards/graph.json"}
        self.tasks["T1"] = task
        self.save_plan()
        with AssetDiscovery(self.root) as snapshot:
            packet(self.root, task, discovery=snapshot)
            parked = self.root / "parked-cards"
            card.parent.rename(parked)
            self.link_directory(card.parent, self.root / self.scope)
            try:
                for discovery in (snapshot, None):
                    with self.assertRaisesRegex(ValueError, "task card cannot"):
                        packet(self.root, task, discovery=discovery)
            finally:
                self.unlink_directory(card.parent)
                parked.rename(card.parent)
            for scope in (self.scope + "new-dir/", self.scope + "new-file.json"):
                changed = {**task, "machine_read": [scope]}
                target = self.root / scope
                target.mkdir() if scope.endswith("/") else target.write_bytes(b"valid machine file")
                before = packet(self.root, changed, discovery=snapshot)
                parked = self.root / "parked-type"
                target.rename(parked)
                target.write_bytes(b"wrong directory type") if scope.endswith("/") else target.mkdir()
                try:
                    for discovery in (snapshot, None):
                        with self.assertRaisesRegex(ValueError, "missing machine material"):
                            packet(self.root, changed, discovery=discovery)
                        with self.assertRaisesRegex(ValueError, "missing machine material"):
                            machine_files(self.root, changed, discovery=discovery)
                finally:
                    target.unlink() if scope.endswith("/") else target.rmdir()
                    parked.rename(target)
                self.assertEqual(before, packet(self.root, changed, discovery=snapshot))
                target.rmdir() if scope.endswith("/") else target.unlink()
                missing = packet(self.root, changed, discovery=snapshot)
                key = "missing_machine_dirs" if scope.endswith("/") else "missing_machine_files"
                self.assertEqual([scope], missing[key])
                with self.assertRaisesRegex(ValueError, "missing machine material"):
                    machine_files(self.root, changed, discovery=snapshot)

    def test_directory_declared_tracked_name_keeps_default_missing_when_replaced_by_directory(self):
        self.configure()
        target = self.fixture("tracked.json")
        self.git("add", self.scope + "tracked.json")
        task = self.tasks["T1"]
        for discover_before in (False, True):
            with AssetDiscovery(self.root) as snapshot:
                if discover_before:
                    packet(self.root, task, discovery=snapshot)
                target.unlink()
                target.mkdir()
                try:
                    expected = packet(self.root, task)
                    self.assertIn(self.scope + "tracked.json", expected["missing_machine_files"])
                    self.assertEqual(expected, packet(self.root, task, discovery=snapshot))
                    expected_hash = fingerprint(self.root, [self.scope])
                    self.assertEqual("MISSING", expected_hash["files"][self.scope + "tracked.json"])
                    self.assertEqual(expected_hash, fingerprint(self.root, [self.scope], discovery=snapshot))
                    for discovery in (None, snapshot):
                        with self.assertRaisesRegex(ValueError, "missing machine material file"):
                            self.board.input_stamp(task, discovery=discovery)
                finally:
                    target.rmdir()
                    target.write_bytes(b"fixture")
