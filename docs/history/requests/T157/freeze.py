"""Copy only the formal bytes explicitly approved by the coordinator; never overwrite."""
import argparse
import hashlib
import json
import sqlite3
import subprocess
from pathlib import Path


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("capture")
    parser.add_argument("--approval", required=True, type=int)
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[3]
    capture = (root / args.capture).resolve()
    capture.relative_to(root / ".tools/T157-capture")
    common = subprocess.check_output(["git", "rev-parse", "--git-common-dir"], cwd=root, text=True).strip()
    with sqlite3.connect((root / common).resolve().as_uri() + "/workboard.sqlite3?mode=ro", uri=True) as db:
        row = db.execute("SELECT task, author, kind, body FROM messages WHERE seq=?", (args.approval,)).fetchone()
    if row is None or row[:3] != ("T157", "coordinator", "decision"):
        raise ValueError("Approval must be an existing coordinator decision for T157.")
    if args.capture.replace("\\", "/") not in row[3] or "冻结" not in row[3]:
        raise ValueError("Decision must explicitly identify the formal capture and freezing.")
    ids = ("rifter-original", "caracal-original", "caracal-skill-damage-negative",
           "rifter-tracking-zero", "caracal-explosion-radius-zero")
    receipt = json.loads((capture / "receipt.json").read_bytes())
    if tuple(receipt["Cases"]) != ids or not receipt["OriginalsUnchanged"]:
        raise ValueError("Formal capture must contain the exact five cases in original order.")
    target = root / "tests/NEngine.Integration.Tests/NativeFitting/FinalWeaponReference"
    output = root / ".tools/T157-freeze-receipt.json"
    pairs = [(capture / case / "observed.json", target / (case + ".json")) for case in ids]
    pairs.append((capture / "identity.json", target / "identity.json"))
    if output.exists() or any(destination.exists() for _, destination in pairs):
        raise FileExistsError("Frozen output or receipt exists; refusing every overwrite.")
    material = [(source, destination, source.read_bytes()) for source, destination in pairs]
    for _, _, data in material:
        json.loads(data)
    files = []
    for source, destination, data in material:
        with destination.open("xb") as stream:
            stream.write(data)
        files.append({"source": str(source.relative_to(root)), "frozen": str(destination.relative_to(root)),
                      "bytes": len(data), "sha256": hashlib.sha256(data).hexdigest()})
    with output.open("x", encoding="utf-8") as stream:
        json.dump({"approval": args.approval, "decision": row[3], "capture": args.capture,
                   "files": files}, stream, ensure_ascii=False, indent=2)
    print(f"Mechanically froze {len(files)} objects byte-identical to the approved formal capture.")


if __name__ == "__main__":
    main()
