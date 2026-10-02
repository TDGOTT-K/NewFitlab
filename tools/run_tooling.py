"""Run a bounded discovered unittest suite and preserve actual execution counts."""
import json
import sys
import unittest
from pathlib import Path

root = Path(__file__).resolve().parents[1]
suite = unittest.defaultTestLoader.discover(str(root / "tests/tooling"))
result = unittest.TextTestRunner(verbosity=2).run(suite)
counts = {"total": result.testsRun, "failures": len(result.failures), "errors": len(result.errors),
          "skipped": len(result.skipped)}
output = Path(sys.argv[1])
output.mkdir(parents=True, exist_ok=True)
(output / "python-tests.json").write_text(json.dumps(counts, indent=2) + "\n", encoding="utf-8")
raise SystemExit(0 if result.wasSuccessful() and result.testsRun >= 35 and not result.skipped else 1)
