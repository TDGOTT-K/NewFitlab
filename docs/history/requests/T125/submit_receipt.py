"""Preserve all original launch fields and add the explicit worker submission identity."""
import hashlib
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
BASE = "1926410235b170e9c6c72227fde77576b874f50b"
EVIDENCE = ["build-a90a8f177f5a", "dotnet-3b8eef913d14"]


def git(*args):
    return subprocess.check_output(["git", "-C", str(ROOT), *args], text=True).strip()


def main():
    common = Path(git("rev-parse", "--git-common-dir"))
    if not common.is_absolute():
        common = (ROOT / common).resolve()
    run = common / "workboard-runs/T125-1"
    original = json.loads((run / "request.json").read_bytes())
    assert original["task"] == "T125" and original["base"] == BASE
    assert Path(original["worktree"]).resolve() == ROOT
    assert git("branch", "--show-current") == original["branch"] == "codex/t125-1"
    assert original["claim"] == {"task": "T125", "owner": "worker-T125", "epoch": 1}
    head = git("rev-parse", "HEAD")
    assert head != BASE
    subprocess.run(["git", "-C", str(ROOT), "merge-base", "--is-ancestor", BASE, head], check=True)
    evidence = EVIDENCE + [sys.argv[1]]
    receipts = []
    for name in evidence:
        path = ROOT / "evidence" / name / "result.json"
        data = path.read_bytes()
        result = json.loads(data)
        assert result["passed"]
        receipts.append({"path": path.relative_to(ROOT).as_posix(),
                         "sha256": hashlib.sha256(data).hexdigest()})
    payload = {**original, "head": head, "submission": {
        "commits": git("rev-list", "--reverse", BASE + ".." + head).splitlines(),
        "readCoordinatorDecisions": [int(n) for n in sys.argv[2:]], "evidence": receipts,
        "inventorySha256": hashlib.sha256((ROOT / "docs/requests/T125/effects-inventory.json").read_bytes())
        .hexdigest(),
        "scope": "docs/requests/T125 only; generated suite evidence kept untracked",
        "openIssues": "No Effects acceptance; adapters and whole-graph consumer remain gated",
    }}
    assert all(payload[key] == value for key, value in original.items())
    target = run / "submit.json"
    data = (json.dumps(payload, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    target.write_bytes(data)
    print(json.dumps({"path": str(target), "head": head, "base": original["base"],
                      "worktree": original["worktree"], "preservedLaunchFields": len(original),
                      "sha256": hashlib.sha256(data).hexdigest()}, ensure_ascii=False))


if __name__ == "__main__":
    main()
