"""Run only the assigned request-directory regressions under the existing probe gate."""
import hashlib
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[5]
sys.path.insert(0, str(ROOT / "scripts"))
from workboard.model import git
from workboard.probes import run_probe


def snapshot():
    names = git(ROOT, "ls-files", "--", "scripts/workboard/*.py").splitlines()
    names += ["tools/check_handoff.py", "tests/tooling/test_handoff_request_scope.py", "docs/plan/tasks.json"]
    result = {}
    for name in sorted(names):
        data = (ROOT / name).read_bytes()
        result[name] = {"size": len(data), "sha256": hashlib.sha256(data).hexdigest()}
    return {"head": git(ROOT, "rev-parse", "HEAD"), "files": result}


if __name__ == "__main__":
    python = "C:/Main/IT/Python/3.9/python.exe"
    result = run_probe(ROOT, [python, "-B", "-m", "unittest", "discover", "-s", "tests/tooling",
                              "-p", "test_handoff_request_scope.py", "-v"], timeout=120,
                       source_snapshot=snapshot,
                       metadata={"purpose": "T900 request-directory targeted regressions",
                                 "python_sha256": hashlib.sha256(Path(python).read_bytes()).hexdigest()})
    print(json.dumps(result, indent=2))
    raise SystemExit(0 if result["passed"] else 1)
