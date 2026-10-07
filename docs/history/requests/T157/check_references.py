"""Read-only check against the original launch preflight; never create a reference baseline."""
import hashlib
import json
import subprocess
from pathlib import Path


def main():
    root = Path(__file__).resolve().parents[3]
    common = subprocess.check_output(["git", "rev-parse", "--git-common-dir"], cwd=root, text=True).strip()
    launch = (root / common).resolve() / "workboard-runs/T157-1"
    request = json.loads((launch / "request.json").read_bytes())
    preflight_path = launch / "preflight/result.json"
    preflight = json.loads(preflight_path.read_bytes())
    if request["model"] != "gpt-6.1-sol" or request["claim"] != {
            "task": "T157", "owner": "worker-T157", "epoch": 1}:
        raise ValueError("Unexpected original launch identity.")
    if not preflight["passed"] or Path(preflight["root"]).resolve() != root:
        raise ValueError("Original preflight must pass and belong to this worktree.")
    expected = preflight["references"]["files"]
    actual = {}
    for kind in ("raw", "patched"):
        for path in (root / "oracle" / kind).rglob("*"):
            if not path.is_file():
                continue
            relative = path.relative_to(root).as_posix()
            if relative.startswith(f"oracle/{kind}/src/") and any(
                    part in ("bin", "obj") for part in path.relative_to(root / "oracle" / kind / "src").parts):
                continue
            actual[relative] = hashlib.sha256(path.read_bytes()).hexdigest()
    if len(expected) != 1081 or actual != expected:
        raise ValueError("Original 1081 reference paths or SHA256 changed.")
    print(json.dumps({"baseline": str(preflight_path), "baseline_sha256": hashlib.sha256(
        preflight_path.read_bytes()).hexdigest(), "files": len(actual), "unchanged": True}))


if __name__ == "__main__":
    main()
