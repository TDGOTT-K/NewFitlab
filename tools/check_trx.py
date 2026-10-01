"""Fail when an executed test project has zero assertions recorded as tests, failures, or skips."""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "scripts"))
from workboard.evidence import trx_counts

counts, projects = trx_counts(sys.argv[1], allow_empty_projects="--filtered" in sys.argv)
if projects == 0 or counts["total"] == 0 or counts["passed"] != counts["total"]:
    raise SystemExit("Test evidence missing, empty, failed, or skipped: " + str(counts))
print({"projects": projects, **counts})
