"""Quota regressions for Git's NUL-delimited ordinary and rename numstat records."""
from pathlib import Path
import runpy
import unittest
from unittest.mock import patch

budget = runpy.run_path(str(Path(__file__).resolve().parents[2] / "tools/check_budget.py"))


class BudgetTests(unittest.TestCase):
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
