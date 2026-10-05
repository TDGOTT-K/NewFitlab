import json
import sys
from pathlib import Path
from unittest.mock import patch

from support import BoardCase
from workboard.development import dev_build, dev_test, inspect_development
from workboard.model import read_json, write_json
from workboard.probes import run_probe


class DevelopmentChecksTests(BoardCase):
    def setUp(self):
        super().setUp()
        self.project = "tests/Small Project/Small.csproj"
        self.source = "src/Engine/Value.cs"
        for name, contents in {
            self.project: '<Project Sdk="Microsoft.NET.Sdk" />',
            "tests/Small Project/packages.lock.json": "{}",
            "tests/Small Project/ValueTests.cs": "class ValueTests {}",
            self.source: "class Value {}",
            "build/BannedSymbols.txt": "forbidden",
            "api/Kernel.txt": "public API",
            "global.json": '{"sdk":{"version":"10.0.401"}}',
            "Directory.Build.props": "<Project />",
        }.items():
            self.put(name, contents)
        self.calls = []
        self.report = (1, 1, 0, 0)
        self.mutate = None
        self.exit_code = 0
        self.timed_out = False
        self.sdk = self.root / "sdk/dotnet.exe"
        self.sdk_patch = patch("workboard.probes.sdk_executable", return_value=(self.sdk, "10.0.401"))
        self.execute_patch = patch("workboard.probes.execute", side_effect=self.execute)
        self.sdk_patch.start()
        self.execute_patch.start()
        self.addCleanup(self.sdk_patch.stop)
        self.addCleanup(self.execute_patch.stop)

    def put(self, name, contents):
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(contents, encoding="utf-8")
        return path

    def execute(self, command, root, log, timeout, **kwargs):
        self.calls.append((command, timeout, kwargs))
        log.write_bytes(b"bounded development fixture\n")
        if "test" in command and self.report is not None:
            total, passed, failed, skipped = self.report
            text = ('<TestRun><ResultSummary><Counters total="{}" passed="{}" '
                    'failed="{}" notExecuted="{}" /></ResultSummary></TestRun>')
            (log.parent / "tests.trx").write_text(text.format(total, passed, failed, skipped), encoding="utf-8")
        if self.mutate:
            self.mutate()
        return {"exit_code": self.exit_code, "timed_out": self.timed_out, "seconds": 0.01}

    def build(self):
        return dev_build(self.root, self.project)

    def test_receipts_contain_full_proof_and_reinspect_without_sdk_process(self):
        build = self.build()
        test = dev_test(self.root, self.project, "FullyQualifiedName~ValueTests")
        for result, kind in ((build, "build"), (test, "test")):
            with self.subTest(kind=kind):
                self.assertTrue(result["passed"])
                self.assertFalse(result["acceptance_evidence"])
                self.assertEqual(result["source_before"], result["source_after"])
                self.assertIn(self.source, result["source_before"]["files"])
                self.assertEqual(64, len(result["artifacts"]["output.log"]))
                self.assertEqual(self.project, result["inputs"]["project"])
                with patch("workboard.probes.sdk_executable", side_effect=AssertionError("must be read only")):
                    status = inspect_development(self.root, result["receipt"])
                self.assertTrue(status["current"], status)
                self.assertTrue(status["passed"])
                self.assertEqual(kind, status["kind"])
                self.assertEqual(result["source_before"], status["source"])
                self.assertEqual(self.git("rev-parse", "HEAD"), status["head"])
        self.assertEqual({"total": 1, "passed": 1, "failed": 0, "notExecuted": 0}, test["tests"])
        self.assertIn("tests.trx", test["artifacts"])

    def test_projects_and_filters_reject_whole_or_empty_checks_before_execution(self):
        for project in ("NEngine.sln", "NEngine.slnx", "", "../escape.csproj", str(self.root / self.project)):
            with self.subTest(project=project), self.assertRaises(ValueError):
                dev_build(self.root, project)
        for expression in ("", "   ", "*", "FullyQualifiedName~", "Name="):
            with self.subTest(filter=expression), self.assertRaises(ValueError):
                dev_test(self.root, self.project, expression)
        self.assertEqual([], self.calls)

    def test_shell_characters_spaces_and_msbuild_options_are_independent_argv(self):
        expression = 'FullyQualifiedName~ValueTests|Name="a & b; $(touch pwned)"'
        result = dev_test(self.root, self.project, expression, timeout=19)
        command, timeout, kwargs = self.calls[0]
        self.assertEqual(str(self.sdk), command[0])
        self.assertEqual(self.project, command[2])
        self.assertEqual(expression, command[command.index("--filter") + 1])
        self.assertIn("-m:1", command)
        self.assertIn("-p:UseSharedCompilation=false", command)
        self.assertIn("-nodeReuse:false", command)
        self.assertEqual(19, timeout)
        self.assertIsNotNone(kwargs["slot"])
        self.assertNotIn("shell", kwargs)
        self.assertEqual(expression, result["inputs"]["filter"])
        self.assertFalse((self.root / "pwned").exists())

    def test_real_process_receives_probe_arguments_literally(self):
        arg = 'literal space & ; $(nothing) "quote"'
        with patch("workboard.probes.execute", wraps=__import__("workboard.processes", fromlist=["execute"]).execute):
            result = run_probe(self.root, [sys.executable, "-c", "import sys; print(repr(sys.argv[1]))", arg], 10)
        self.assertTrue(result["passed"])
        text = (Path(result["receipt"]).parent / "output.log").read_text(encoding="utf-8")
        self.assertEqual(repr(arg), text.strip())

    def test_no_trx_empty_tests_skips_and_failures_do_not_pass(self):
        for report in (None, (0, 0, 0, 0), (1, 0, 0, 1), (1, 0, 1, 0)):
            with self.subTest(report=report):
                self.report = report
                result = dev_test(self.root, self.project, "ValueTests")
                status = inspect_development(self.root, result["receipt"])
                self.assertFalse(result["passed"])
                self.assertFalse(status["passed"])
                self.assertFalse(status["current"])
                self.assertIn("failed", status["reasons"])

    def test_failed_execution_and_timeout_cannot_establish_current_build(self):
        for code, timeout in ((7, False), (0, True)):
            with self.subTest(code=code, timeout=timeout):
                self.exit_code, self.timed_out = code, timeout
                result = self.build()
                self.assertFalse(result["passed"])
                self.assertFalse(inspect_development(self.root, result["receipt"])["current"])

    def test_empty_report_cannot_be_hidden_behind_another_passing_report(self):
        def add_empty():
            output = Path(self.calls[-1][0][-1])
            (output / "empty.trx").write_text(
                '<TestRun><ResultSummary><Counters total="0" passed="0" failed="0" notExecuted="0" />'
                '</ResultSummary></TestRun>', encoding="utf-8")
        self.mutate = add_empty
        result = dev_test(self.root, self.project, "ValueTests")
        self.assertEqual(1, result["tests"]["passed"])
        self.assertFalse(result["passed"])
        self.assertIn("zero tests", result["test_report_error"])
        self.assertFalse(inspect_development(self.root, result["receipt"])["current"])

    def test_old_and_malformed_receipts_are_never_current_development_proofs(self):
        legacy = run_probe(self.root, [sys.executable, "ignored fixture"], 10)
        self.assertTrue(legacy["passed"])
        status = inspect_development(self.root, legacy["receipt"])
        self.assertFalse(status["current"])
        self.assertIn("not_development_proof", status["reasons"])
        fake = self.put("artifacts/probes/fake/result.json", json.dumps({
            "kind": "development_build", "development_schema": 1, "passed": True,
            "head": self.git("rev-parse", "HEAD"), "acceptance_evidence": False,
        }))
        self.assertFalse(inspect_development(self.root, fake)["current"])
        fake.write_text("{bad JSON", encoding="utf-8")
        self.assertFalse(inspect_development(self.root, fake)["current"])

    def test_source_modification_addition_and_deletion_invalidate(self):
        changes = (
            lambda: self.put(self.source, "class Changed {}"),
            lambda: self.put("src/New/NeverPreviouslyScanned.cs", "class New {}"),
            lambda: (self.root / "api/Kernel.txt").unlink(),
        )
        for change in changes:
            with self.subTest(change=change):
                result = self.build()
                change()
                status = inspect_development(self.root, result["receipt"])
                self.assertFalse(status["current"])
                self.assertIn("source_changed", status["reasons"])

    def test_added_compile_configuration_and_lock_are_discovered(self):
        for name in ("new/Directory.Build.targets", "new/packages.lock.json", "Directory.Packages.props"):
            with self.subTest(name=name):
                result = self.build()
                self.put(name, "new compile input")
                status = inspect_development(self.root, result["receipt"])
                self.assertFalse(status["current"])
                self.assertIn("source_changed", status["reasons"])

    def test_selected_project_outside_standard_roots_is_scanned(self):
        project = "docs/requests/Bounded/Probe.csproj"
        self.put(project, "<Project />")
        code = self.put("docs/requests/Bounded/Probe.cs", "class Probe {}")
        result = dev_build(self.root, project)
        code.write_text("class Changed {}", encoding="utf-8")
        self.assertIn("source_changed", inspect_development(self.root, result["receipt"])["reasons"])

    def test_source_change_during_execution_fails_even_if_command_passes(self):
        self.mutate = lambda: self.put("src/AddedDuringRun.cs", "class DuringRun {}")
        result = self.build()
        status = inspect_development(self.root, result["receipt"])
        self.assertFalse(result["passed"])
        self.assertFalse(status["current"])
        self.assertIn("source_changed_during_run", status["reasons"])

    def test_documents_task_board_and_output_changes_do_not_invalidate(self):
        result = self.build()
        for name in ("AGENTS.md", "docs/WORKFLOW.md", "docs/plan/tasks.json", "LEDGER.json", "src/Notes.md",
                     "src/Engine/bin/new.dll", "src/Engine/obj/new.cs", "evidence/new/trx.trx"):
            self.put(name, "documentation or cached output")
        self.git("add", "AGENTS.md", "docs", "LEDGER.json")
        self.git("commit", "-qm", "governance change only")
        self.assertNotEqual(result["head"], self.git("rev-parse", "HEAD"))
        self.assertTrue(inspect_development(self.root, result["receipt"])["current"])

    def test_artifact_damage_removal_and_added_reports_invalidate(self):
        for operation in ("damage", "trx_damage", "remove", "add"):
            with self.subTest(operation=operation):
                result = dev_test(self.root, self.project, "ValueTests")
                directory = Path(result["receipt"]).parent
                if operation == "damage":
                    (directory / "output.log").write_bytes(b"changed")
                elif operation == "trx_damage":
                    report = directory / "tests.trx"
                    report.write_bytes(report.read_bytes() + b"\n")
                elif operation == "remove":
                    (directory / "tests.trx").unlink()
                else:
                    (directory / "extra.trx").write_bytes((directory / "tests.trx").read_bytes())
                status = inspect_development(self.root, result["receipt"])
                self.assertFalse(status["current"])
                self.assertIn("artifact_missing_or_changed", status["reasons"])

    def test_original_input_command_and_filter_changes_invalidate(self):
        for field in ("project", "filter", "command", "executable"):
            with self.subTest(field=field):
                result = dev_test(self.root, self.project, "ValueTests")
                value = read_json(result["receipt"])
                if field == "project":
                    value["inputs"][field] = "src/missing.csproj"
                elif field == "filter":
                    value["inputs"][field] = "OtherTests"
                elif field == "executable":
                    value["command"][0] = str(self.root / "other-sdk/dotnet.exe")
                else:
                    value[field].append("-p:Unexpected=true")
                write_json(result["receipt"], value)
                self.assertFalse(inspect_development(self.root, result["receipt"])["current"])

    def test_execution_exception_preserves_typed_failed_receipt(self):
        with patch("workboard.probes.execute", side_effect=RuntimeError("fixture execution failure")):
            with self.assertRaisesRegex(RuntimeError, "fixture execution failure"):
                self.build()
        paths = list((self.root / "artifacts/probes").glob("*/result.json"))
        self.assertEqual(1, len(paths))
        value = read_json(paths[0])
        self.assertEqual("development_build", value["kind"])
        self.assertFalse(value["passed"])
        status = inspect_development(self.root, paths[0])
        self.assertEqual("build", status["kind"])
        self.assertFalse(status["current"])

    def test_sdk_resolution_failure_preserves_typed_failed_receipt(self):
        with patch("workboard.probes.sdk_executable", side_effect=ValueError("pinned SDK unavailable")):
            with self.assertRaisesRegex(ValueError, "pinned SDK unavailable"):
                self.build()
        path, = (self.root / "artifacts/probes").glob("*/result.json")
        value = read_json(path)
        self.assertEqual("development_build", value["kind"])
        self.assertFalse(value["passed"])
        self.assertFalse(inspect_development(self.root, path)["current"])
