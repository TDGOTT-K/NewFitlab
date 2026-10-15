"""Quota regressions for Git's NUL-delimited ordinary and rename numstat records."""
from pathlib import Path
import json
import os
import runpy
import unittest
from unittest.mock import patch

budget = runpy.run_path(str(Path(__file__).resolve().parents[2] / "tools/check_budget.py"))


class BudgetTests(unittest.TestCase):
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
