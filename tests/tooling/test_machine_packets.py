import stat
import sys
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

from support import BoardCase
from workboard.evidence import inspect, run_suite
from workboard.model import fingerprint, load_plan, packet
from workboard.report import dispatch_plan


class MachinePacketTests(BoardCase):
    scope = "tests/NEngine.Tests/Fixtures/Native/"

    def fixture(self, name="graph.json", data=b'{"native":true}', scope=None):
        name = (scope or self.scope) + name
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
        return name

    def declare(self, scopes=None, read=False):
        task = self.tasks["T1"]
        task["machine_read"] = scopes if scopes is not None else [self.scope]
        if read:
            task["read"].append(self.scope)
        return task

    def accept_fixture(self, proof=False, ignored=False):
        name = self.fixture()
        task = self.declare()
        if ignored:
            ignored_scope = self.scope + "bin/"
            (self.root / ".gitignore").write_text("evidence/\n.worktrees/\n" + ignored_scope, encoding="utf-8")
            self.fixture("bin/seed.bin", b"pinned ignored fixture")
        self.git("add", ".gitignore", self.scope)
        self.git("commit", "-qm", "pin read-only fixture")
        base = self.git("rev-parse", "HEAD")
        if proof:
            code = "from pathlib import Path; assert Path(" + repr(name) + ").read_bytes() == b'{\"native\":true}'"
            if ignored:
                code += "; assert Path(" + repr(self.scope + "bin/seed.bin")
                code += ").read_bytes() == b'pinned ignored fixture'"
            spec = {"inputs": ["tests/"], "command": [sys.executable, "-c", code], "timeout_seconds": 10}
            self.plan["suites"]["probe"] = spec
            task["suites"] = ["probe"]
        self.save_plan()
        token = self.board.claim(self.plan, self.tasks, "T1", "worker")
        (self.root / "source.txt").write_text("integrated worker output", encoding="utf-8")
        self.git("add", "source.txt")
        self.git("commit", "-qm", "worker output")
        head = self.git("rev-parse", "HEAD")
        receipt = run_suite(self.root, "probe", spec) if proof else None
        if receipt:
            self.assertTrue(receipt["passed"])
        self.board.submit("T1", "worker", token["epoch"], {"base": base, "head": head})
        self.board.accept(task, "reviewer", [receipt["id"]] if receipt else [])
        self.assertTrue(self.board.accepted(self.tasks, self.plan)["T1"]["current"])
        return task, receipt

    def test_megabyte_fixture_is_measured_outside_model_body(self):
        payload = b'{"data":"' + b"x" * (2 * 1024 * 1024) + b'"}\n'
        name = self.fixture(data=payload)
        note = self.fixture("notes.md", b"required human explanation")
        task = self.declare([name], read=True)
        task["read_budget_bytes"] = 100
        result = packet(self.root, task)
        self.assertEqual(["card.md", note], result["files"])
        self.assertEqual([name], result["machine_files"])
        self.assertEqual(len(payload), result["machine_bytes"])
        self.assertGreater(result["machine_bytes"], 1_000_000)
        self.assertEqual(sum((self.root / p).stat().st_size for p in result["files"]), result["bytes"])
        self.assertLessEqual(result["bytes"], result["limit_bytes"])

    def test_machine_only_input_is_included_without_read_or_write_scope(self):
        name = self.fixture(scope="tests/fixtures/native/")
        task = self.declare([name])
        result = packet(self.root, task)
        self.assertEqual(["card.md"], result["files"])
        self.assertEqual([name], result["machine_files"])
        self.assertEqual((self.root / name).stat().st_size, result["machine_bytes"])

    def test_undeclared_large_fixture_is_still_model_body(self):
        name = self.fixture(data=b"x" * (1024 * 1024))
        task = self.tasks["T1"]
        task["read"].append(self.scope)
        with self.assertRaisesRegex(ValueError, "read packet too large"):
            packet(self.root, task)
        task["machine_read"] = [name]
        self.fixture("undeclared.bin", b"x" * (1024 * 1024))
        with self.assertRaisesRegex(ValueError, "read packet too large"):
            packet(self.root, task)

    def test_machine_declaration_does_not_relax_body_or_absolute_budget(self):
        name = self.fixture(data=b"x" * (1024 * 1024))
        task = self.declare([name])
        task["read_budget_bytes"] = 1
        with self.assertRaisesRegex(ValueError, "read packet too large"):
            packet(self.root, task)
        task["read_budget_bytes"] = 300001
        self.save_plan()
        with self.assertRaisesRegex(ValueError, "conservative context budget"):
            load_plan(self.root)
        with self.assertRaisesRegex(ValueError, "conservative context budget"):
            packet(self.root, task)

    def test_default_task_preserves_model_packet_and_input_stamp(self):
        task = self.tasks["T1"]
        result = packet(self.root, task)
        self.assertEqual(["card.md"], result["files"])
        self.assertEqual((self.root / "card.md").stat().st_size, result["bytes"])
        self.assertEqual([], result["machine_files"])
        self.assertEqual(0, result["machine_bytes"])
        expected = fingerprint(self.root, task["read"] + task["write"] + [task["card"]])
        self.assertEqual(expected, self.board.input_stamp(task))
        task["machine_read"] = []
        self.assertEqual(expected, self.board.input_stamp(task))

    def test_directory_expands_ignored_binary_and_nested_jsonl(self):
        ignored = self.scope + "bin/"
        (self.root / ".gitignore").write_text("evidence/\n.worktrees/\n" + ignored, encoding="utf-8")
        names = [self.fixture("bin/trace.bin", b"\x00\x01\x02"), self.fixture("nested/rows.jsonl", b'{"_key":1}\n')]
        result = packet(self.root, self.declare(read=True))
        self.assertEqual(sorted(names), result["machine_files"])
        self.assertEqual(sum((self.root / p).stat().st_size for p in names), result["machine_bytes"])
        self.assertEqual(["card.md"], result["files"])

    def test_invalid_machine_fields_and_locations_are_rejected_on_load(self):
        invalid = [None, "tests/fixtures/a.json", {"file": "a.json"}, [1], [""], ["../outside.json"],
                   ["/outside.json"], ["C:/outside.json"], ["tests/fixtures/../outside.json"],
                   ["tests\\fixtures\\a.json"], ["docs/contract.json"], ["src/rules.json"],
                   ["tests/Data/a.json"], ["tests/fixtures"], ["tests/fixtures/./a.json"],
                   ["tests/fixtures/.. /.. /docs/contract.json"], ["tests/fixtures/data./a.json"],
                   ["tests/fixtures/graph.json "]]
        for value in invalid:
            with self.subTest(value=value):
                task = self.declare(value)
                task["machine_read"] = value
                self.save_plan()
                with self.assertRaises(ValueError):
                    load_plan(self.root)
                with self.assertRaises(ValueError):
                    packet(self.root, task)

    def test_source_and_document_files_cannot_receive_machine_exemption(self):
        for suffix in ("cs", "py", "ps1", "md"):
            with self.subTest(suffix=suffix):
                name = self.fixture("source." + suffix, b"required source or document")
                task = self.declare([name])
                self.save_plan()
                with self.assertRaisesRegex(ValueError, "json/jsonl/bin"):
                    load_plan(self.root)
                with self.assertRaisesRegex(ValueError, "json/jsonl/bin"):
                    packet(self.root, task)

    def test_directory_cannot_silently_exempt_source_or_document(self):
        self.fixture()
        task = self.declare(read=True)
        self.fixture("hidden.md", b"required specification")
        self.save_plan()
        with self.assertRaisesRegex(ValueError, "json/jsonl/bin"):
            load_plan(self.root)
        with self.assertRaisesRegex(ValueError, "json/jsonl/bin"):
            packet(self.root, task)

    def test_missing_machine_inputs_are_reported_and_do_not_block_dispatch(self):
        for scopes in ([self.scope], [self.scope + "missing.json"]):
            with self.subTest(scopes=scopes):
                task = self.declare(scopes)
                self.save_plan()
                _, tasks = load_plan(self.root)
                self.assertEqual(scopes, tasks["T1"]["machine_read"])
                result = packet(self.root, task)
                self.assertEqual(["card.md"], result["files"])
                self.assertEqual(0, result["machine_bytes"])
                self.assertEqual(scopes if scopes[0].endswith("/") else [], result["missing_machine_dirs"])
                self.assertEqual(scopes if not scopes[0].endswith("/") else [], result["missing_machine_files"])
                self.assertEqual(2, len(dispatch_plan(self.root, self.plan, self.tasks, self.board)))
                with self.assertRaisesRegex(ValueError, "missing machine material"):
                    self.board.input_stamp(task)

    def test_planned_eight_graph_inputs_must_exist_before_acceptance(self):
        names = [self.scope + hull + "-" + skills + suffix
                 for hull in ("rifter", "caracal-heavy") for skills in ("default", "all5")
                 for suffix in ("-snapshot.json", "-request.json")]
        task = self.declare(names)
        self.tasks = {"T103": {**task, "id": "T103"}}
        self.plan["tasks"] = list(self.tasks.values())
        task = self.tasks["T103"]
        self.save_plan()
        plan, tasks = load_plan(self.root)
        result = packet(self.root, tasks["T103"])
        self.assertEqual(sorted(names), result["missing_machine_files"])
        self.assertEqual(1, len(dispatch_plan(self.root, plan, tasks, self.board)))
        token = self.board.claim(plan, tasks, "T103", "worker")
        base = self.git("rev-parse", "HEAD")
        (self.root / "source.txt").write_text("completed source work", encoding="utf-8")
        self.git("add", "source.txt")
        self.git("commit", "-qm", "worker output before graph production")
        self.board.submit("T103", "worker", token["epoch"], {"base": base, "head": self.git("rev-parse", "HEAD")})
        with self.assertRaisesRegex(ValueError, "missing machine material"):
            self.board.accept(task, "reviewer", [])
        self.assertEqual({}, self.board.accepted(tasks))
        self.assertEqual("submitted", self.board.claims()["T103"]["state"])
        for name in names:
            self.fixture(name[len(self.scope):])
        self.board.accept(task, "reviewer", [])
        self.assertTrue(self.board.accepted(tasks)["T103"]["current"])
        (self.root / names[0]).unlink()
        self.assertFalse(self.board.accepted(tasks)["T103"]["current"])

    def test_json_task_card_cannot_be_exempted_as_machine_material(self):
        card = self.fixture("card.json", b'{"instructions":"must read"}')
        task = self.tasks["T1"]
        task["card"] = card
        task["read"] = [card]
        for scopes in ([card], [self.scope]):
            with self.subTest(scopes=scopes):
                task["machine_read"] = scopes
                self.save_plan()
                with self.assertRaisesRegex(ValueError, "task card cannot"):
                    load_plan(self.root)
                with self.assertRaisesRegex(ValueError, "task card cannot"):
                    packet(self.root, task)

    def test_machine_name_comparison_respects_platform_file_identity(self):
        name = self.fixture()
        task = self.declare([name], read=True)
        if Path("graph.json") == Path("GRAPH.JSON"):
            task["machine_read"] = [self.scope + "GRAPH.JSON"]
            self.assertEqual(["card.md"], packet(self.root, task)["files"])
        else:
            distinct = self.fixture("GRAPH.JSON", b'{"distinct":true}')
            self.assertEqual(["card.md", distinct], packet(self.root, task)["files"])

    def test_machine_directory_does_not_exempt_distinct_case_neighbor(self):
        name = self.fixture()
        task = self.declare(read=True)
        if Path("Native") == Path("native"):
            task["machine_read"] = [self.scope.replace("Native", "native")]
            self.assertEqual(["card.md"], packet(self.root, task)["files"])
        else:
            neighbor = self.scope.replace("Native", "native")
            distinct = self.fixture("large.json", b"x" * (1024 * 1024), neighbor)
            task["read_budget_bytes"] = 2_000_000
            result = packet(self.root, task)
            self.assertEqual([name], result["machine_files"])
            self.assertIn(distinct, result["files"])
            task["read_budget_bytes"] = 10000
            with self.assertRaisesRegex(ValueError, "read packet too large"):
                packet(self.root, task)

    def test_windows_alias_segments_cannot_exempt_existing_documents(self):
        self.save_plan()
        (self.root / "docs/contract.json").write_text('{"required":"policy"}', encoding="utf-8")
        for name in ("tests/fixtures/.. /.. /docs/contract.json", "tests/fixtures/data./contract.json"):
            with self.subTest(name=name):
                task = self.declare([name])
                self.save_plan()
                with patch.object(Path, "read_bytes", side_effect=AssertionError("document bytes read")):
                    with self.assertRaisesRegex(ValueError, "unsafe machine material path"):
                        load_plan(self.root)
                    with self.assertRaisesRegex(ValueError, "unsafe machine material path"):
                        self.board.input_stamp(task)

    def test_link_or_reparse_point_is_rejected_before_traversal(self):
        name = self.fixture("linked/graph.json")
        linked = self.root / self.scope / "linked"
        task = self.declare()
        original_stat, original_children = Path.lstat, Path.iterdir
        for mode, flags in ((stat.S_IFLNK, 0), (stat.S_IFDIR, 0x400)):
            with self.subTest(mode=mode, flags=flags):
                def attributes(path, *args, **kwargs):
                    if path == linked:
                        return SimpleNamespace(st_mode=mode, st_file_attributes=flags)
                    return original_stat(path, *args, **kwargs)

                def children(path):
                    self.assertNotEqual(linked, path, "must not traverse a linked directory")
                    return original_children(path)

                with patch.object(Path, "lstat", attributes), patch.object(Path, "iterdir", children):
                    with self.assertRaisesRegex(ValueError, "linked machine material"):
                        packet(self.root, task)
                    task["machine_read"] = [name]
                    with self.assertRaisesRegex(ValueError, "linked machine material"):
                        packet(self.root, task)
                task["machine_read"] = [self.scope]

    def test_resolved_escape_is_rejected_before_reading_bytes(self):
        name = self.fixture()
        task = self.declare([name])
        target = self.root / name
        original = Path.resolve

        def resolved(path, *args, **kwargs):
            return self.root.parent / "outside.json" if path == target else original(path, *args, **kwargs)

        with patch.object(Path, "resolve", resolved), patch.object(Path, "read_bytes", side_effect=AssertionError):
            with self.assertRaisesRegex(ValueError, "escapes workspace"):
                packet(self.root, task)

    def test_read_only_machine_modification_addition_and_deletion_invalidate_acceptance(self):
        task, _ = self.accept_fixture()
        name = self.scope + "graph.json"
        path = self.root / name
        original = path.read_bytes()
        self.assertNotIn(name, task["read"] + task["write"])
        path.write_bytes(b'{"native":false}')
        self.assertFalse(self.board.accepted(self.tasks)["T1"]["current"])
        path.write_bytes(original)
        self.assertTrue(self.board.accepted(self.tasks)["T1"]["current"])
        added = self.fixture("added.bin", b"new machine input")
        self.assertFalse(self.board.accepted(self.tasks)["T1"]["current"])
        (self.root / added).unlink()
        self.assertTrue(self.board.accepted(self.tasks)["T1"]["current"])
        path.unlink()
        self.assertFalse(self.board.accepted(self.tasks)["T1"]["current"])

    def test_ignored_machine_changes_invalidate_parent_suite_and_cannot_reaccept_old_proof(self):
        task, receipt = self.accept_fixture(proof=True, ignored=True)
        suites = self.plan["suites"]
        path = self.root / self.scope / "bin/seed.bin"
        original = path.read_bytes()
        added = self.root / self.scope / "bin/added.bin"
        operations = [(lambda: path.write_bytes(b"changed ignored input"), lambda: path.write_bytes(original)),
                      (lambda: self.fixture("bin/added.bin", b"new ignored input"), added.unlink),
                      (path.unlink, lambda: path.write_bytes(original))]
        self.assertEqual(["tests/"], suites["probe"]["inputs"])
        for mutate, restore in operations:
            with self.subTest(operation=mutate):
                mutate()
                self.assertIn("source_changed", inspect(self.root, receipt, suites)["reasons"])
                self.assertFalse(self.board.accepted(self.tasks)["T1"]["current"])
                self.board.accept(task, "reviewer", [receipt["id"]])
                self.assertFalse(self.board.accepted(self.tasks, self.plan)["T1"]["current"])
                restore()
                self.assertTrue(inspect(self.root, receipt, suites)["current"])
                self.board.accept(task, "reviewer", [receipt["id"]])
                self.assertTrue(self.board.accepted(self.tasks, self.plan)["T1"]["current"])

    def test_undeclared_ignored_build_outputs_keep_original_exclusion(self):
        name = self.fixture()
        self.declare([name])
        self.save_plan()
        ordinary = "tests/NEngine.Tests/bin/ordinary.bin"
        unmarked = self.scope + "bin/unmarked.bin"
        (self.root / ".gitignore").write_text("evidence/\n**/bin/\n", encoding="utf-8")
        before = fingerprint(self.root, ["tests/"])
        for output in (ordinary, unmarked):
            path = self.root / output
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(b"temporary unmarked build output")
        self.assertEqual(before, fingerprint(self.root, ["tests/"]))

    def test_machine_scope_contract_change_invalidates_acceptance(self):
        task, _ = self.accept_fixture()
        task["machine_read"].append(self.scope + "graph.json")
        self.assertFalse(self.board.accepted(self.tasks)["T1"]["current"])

    def test_machine_changes_invalidate_real_evidence_and_accepted_proof(self):
        _, receipt = self.accept_fixture(proof=True)
        suites = self.plan["suites"]
        path = self.root / self.scope / "graph.json"
        original = path.read_bytes()
        self.assertTrue(inspect(self.root, receipt, suites)["current"])
        path.write_bytes(b'{"native":false}')
        self.assertIn("source_changed", inspect(self.root, receipt, suites)["reasons"])
        self.assertFalse(self.board.accepted(self.tasks, self.plan)["T1"]["current"])
        path.write_bytes(original)
        self.assertTrue(inspect(self.root, receipt, suites)["current"])
        added = self.fixture("added.json", b'{"new":true}')
        self.assertFalse(inspect(self.root, receipt, suites)["current"])
        self.assertFalse(self.board.accepted(self.tasks, self.plan)["T1"]["current"])
        (self.root / added).unlink()
        path.unlink()
        self.assertFalse(inspect(self.root, receipt, suites)["current"])
        self.assertFalse(self.board.accepted(self.tasks, self.plan)["T1"]["current"])
