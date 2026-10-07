"""Byte-copy only; requires a real coordinator approval message for the formal capture."""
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
    capture.relative_to(root / ".tools/T155-capture")
    common = subprocess.check_output(["git", "rev-parse", "--git-common-dir"], cwd=root, text=True).strip()
    common_path = (root / common).resolve()
    with sqlite3.connect(common_path.as_uri() + "/workboard.sqlite3?mode=ro", uri=True) as database:
        row = database.execute("SELECT task, author, kind, body FROM messages WHERE seq=?",
                               (args.approval,)).fetchone()
    if row is None or row[:3] != ("T155", "coordinator", "decision"):
        raise ValueError("Approval must be an existing coordinator decision for T155.")
    ids = ("rifter-original", "caracal-original", "rifter-cycle-zero", "rifter-cycle-negative",
           "rifter-cycle-unit", "rifter-multiplier-negative", "rifter-charge-em-negative", "caracal-cycle-zero")
    receipt_data = json.loads((capture / "receipt.json").read_bytes())
    if tuple(receipt_data["Cases"]) != ids:
        raise ValueError("Formal capture must contain the exact eight cases in original order.")
    target = root / "tests/NEngine.Integration.Tests/NativeFitting/WeaponSourceReference"
    receipt = root / ".tools/T155-freeze-receipt.json"
    pairs = [(capture / case / "observed.json", target / (case + ".json")) for case in ids]
    pairs.append((capture / "identity.json", target / "identity.json"))
    if receipt.exists() or any(destination.exists() for _, destination in pairs):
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
    with receipt.open("x", encoding="utf-8") as stream:
        json.dump({"approval": args.approval, "decision": row[3], "capture": str(capture.relative_to(root)),
                   "files": files}, stream, ensure_ascii=False, indent=2)
    print(f"Mechanically froze {len(files)} complete objects, byte-identical to approved capture.")


if __name__ == "__main__":
    main()
