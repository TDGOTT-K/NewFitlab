"""Quota regressions for Git's NUL-delimited ordinary and rename numstat records."""
from pathlib import Path
import json
import os
import runpy
import subprocess
import tempfile
import unittest
from unittest.mock import patch

budget = runpy.run_path(str(Path(__file__).resolve().parents[2] / "tools/check_budget.py"))
refs = runpy.run_path(str(Path(__file__).resolve().parents[2] / "tools/ci_pr_refs.py"))


class BudgetTests(unittest.TestCase):
    def test_queued_event_uses_tested_merge_base_and_keeps_ratchets(self):
        # The fixture and both quota helpers must run Git without runner-injected config.
        fixture_env = {
            name: value for name, value in os.environ.items()
            if name not in ("GIT_CONFIG_COUNT", "GIT_CONFIG_PARAMETERS")
            and not name.startswith(("GIT_CONFIG_KEY_", "GIT_CONFIG_VALUE_"))
        }
        with patch.dict(os.environ, fixture_env, clear=True), tempfile.TemporaryDirectory() as directory:
            def git(*args, input=None):
                return subprocess.check_output(
                    ["git", "-C", directory, "-c", "user.name=Test", "-c", "user.email=test@example.com", *args],
                    input=input, text=True, encoding="utf-8").strip()
            git("init", "-q")
            def commit(paths, *parents):
                git("read-tree", "--empty")
                for path, value in paths.items():
                    git("update-index", "--add", "--cacheinfo", "100644",
                        git("hash-object", "-w", "--stdin", input=value), path)
                tree = git("write-tree")
                return git("commit-tree", tree, "-m", "fixture", *(arg for p in parents for arg in ("-p", p)))
            base = commit({})
            main_files = {"src/main.cs": "p\n", "tests/unrelated.cs": "t\n" * 10}
            pr_files = {"src/feature.cs": "p\n", "tests/regression.cs": "t\n"}
            current, pr = commit(main_files, base), commit(pr_files, base)
            merge = commit({**main_files, **pr_files}, current, pr)
            git("update-ref", "HEAD", merge)
            event = {"pull_request": {"base": {"sha": base}, "head": {"sha": pr}}}
            with patch.dict(os.environ, GIT_DIR=str(Path(directory) / ".git"), GIT_WORK_TREE=directory), \
                    patch("builtins.print"):
                for event_base in (base, current):
                    event["pull_request"]["base"]["sha"] = event_base
                    pair = refs["comparison_refs"](event)
                    self.assertEqual({"base": current, "head": merge}, pair)
                self.assertTrue(budget["check"](base, set(), None, merge))
                self.assertEqual([], budget["check"](pair["base"], set(), None, pair["head"]))
                for before, after in ((2, 2), (2, 1)):
                    files = [str(Path(directory) / name) for name in ("base.json", "head.json")]
                    for file, count in zip(files, (before, after)):
                        Path(file).write_text(json.dumps({"verdicts": {"pass": count}}), encoding="utf-8")
                    self.assertEqual(after < before, bool(budget["check"](current, set(), files, merge)))
                for wrong in (base, current):
                    event["pull_request"]["head"]["sha"] = wrong
                    with self.assertRaises(ValueError):
                        refs["comparison_refs"](event)
                git("update-ref", "HEAD", pr)
                with self.assertRaises(ValueError):
                    refs["comparison_refs"](event)

    def test_documentation_and_test_fix_quotas(self):
        for paths, added, labels, body, expected in (
            (("docs/script-api/design.md",), True, set(), "", ()),
            (("docs/script-api/a.md", "docs/script-api/nested/b.md"), False, set(), "", ()),
            (("docs/script-api/a.md", "docs/other.md"), True, set(), "", ("Markdown", "documentation-only")),
            (("docs/other.md",), True, set(), "", ("Markdown", "documentation-only")),
            (("docs/script-api-other/a.md",), True, set(), "", ("Markdown", "documentation-only")),
            (("docs/requests/a.md", "docs/history/b.md", "evidence/c.md"), True, {"test-fix"}, "#548",
             ("forbidden path", "Markdown", "documentation-only")),
            (("tests/fix.cs",), True, {"test-fix"}, "Closes #548", ()),
            (("tests/fix.cs",), True, {"test-fix"}, "https://github.com/TDGOTT-K/NewFitlab/issues/548", ()),
            (("tests/fix.cs", "src/a.cs"), True, {"test-fix"}, "#548", ("test lines",)),
            (("tests/fix.cs",), True, set(), "#548", ("test lines",)),
            (("tests/fix.cs",), True, {"test-fix"}, "", ("test lines",)),
            (("tests/fix.cs",), True, {"test-fix"}, "https://github.com/a/b/pull/548", ("test lines",)),
            (("tests/fix.cs", "AGENTS.md", "cases/ref/a.json"), True, {"test-fix"}, "#548",
             ("test lines", "protected path", "reference files")),
        ):
            with self.subTest(paths=paths, labels=labels, body=body):
                raw = "".join(f"{5 if p.startswith('tests/') else 1}\t0\t{p}\0" for p in paths)
                with patch.dict(os.environ, GITHUB_EVENT_PATH="event.json"), \
                        patch.object(Path, "read_text", return_value=json.dumps({"pull_request": {"body": body}})), \
                        patch.dict(budget["check"].__globals__,
                                   git=lambda *args: raw if "--numstat" in args else (
                                       "\0".join(paths) if added else "")), \
                        patch("builtins.print"):
                    errors = budget["check"]("base", labels, None)
                self.assertEqual(set(expected), {e for e in expected if any(e in error for error in errors)})
                self.assertEqual(bool(expected), bool(errors))

    def test_test_fix_requires_pr_event_and_test_only_renames(self):
        change = budget["Change"]("tests/old.cs", "tests/new.cs", 5, 0)
        with patch.dict(os.environ, {}, clear=True):
            self.assertFalse(budget["test_fix_exempt"]([change], {"test-fix"}))
        with patch.dict(os.environ, GITHUB_EVENT_PATH="event.json"), \
                patch.object(Path, "read_text", return_value='{"pull_request":{"body":"#548"}}'):
            self.assertTrue(budget["test_fix_exempt"]([change], {"test-fix"}))
            for source in ("src/old.cs", "tests/fixtures/a.json"):
                self.assertFalse(budget["test_fix_exempt"]([change._replace(source=source)], {"test-fix"}))

    def test_rename_categories_and_exemption(self):
        for source, destination, production, test, removed, fails in (
            ("src/helper.cs", "tests/helper.cs", 0, 1, 0, True),
            ("tests/helper.cs", "src/helper.cs", 1, 0, 10, False),
            ("tests/old.cs", "tests/new.cs", 0, 1, 10, False),
            ("src/old.cs", "src/new.cs", 1, 0, 0, False),
        ):
            with self.subTest(source=source, destination=destination):
                raw = f"1\t10\t\0{source}\0{destination}\0"
                change, = budget["parse_numstat"](raw)
                self.assertEqual((source, destination, 1, 10), change)
                self.assertEqual(({"production": production, "test": test}, removed),
                                 budget["line_totals"]([change]))
                with patch.dict(budget["check"].__globals__, git=lambda *args: raw if "--numstat" in args else ""):
                    with patch("builtins.print"):
                        errors = budget["check"]("base", set(), None)
                self.assertEqual(fails, bool(errors))

    def test_ordinary_deletion_growth_and_binary(self):
        changes = list(budget["parse_numstat"](
            "3\t0\ttests/new.cs\0" + "0\t21\ttests/deleted.cs\0" + "-\t-\tcases/binary\0"))
        self.assertEqual(({"production": 0, "test": 3}, 21), budget["line_totals"](changes))


if __name__ == "__main__":
    unittest.main()
