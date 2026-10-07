"""One-shot mechanical copy of coordinator-approved round1; never runs an engine."""
import hashlib
import json
from pathlib import Path


def main():
    root = Path(__file__).resolve().parents[3]
    capture = root / ".tools/T148-probe/round1"
    target = root / "tests/NEngine.Integration.Tests/NativeFitting/SkillReference"
    cases = ("original", "omitted", "zero", "trained-low", "zero-low", "trained-first")
    fields = ("Actual", "Admission", "Control", "Sources", "Compile")
    outputs = [target / (case + ".json") for case in cases] + [target / "identity.json"]
    receipt = root / ".tools/T148-freeze-receipt.json"
    if receipt.exists() or any(path.exists() for path in outputs):
        raise FileExistsError("Frozen expectations already exist; refusing every overwrite.")
    receipts = []
    for case in cases:
        result = {}
        for field in fields:
            source = capture / case / (field.lower() + ".json")
            data = source.read_bytes()
            result[field] = json.loads(data)
            receipts.append({"path": str(source.relative_to(root)), "bytes": len(data),
                             "sha256": hashlib.sha256(data).hexdigest()})
        destination = target / (case + ".json")
        destination.write_bytes((json.dumps(result, ensure_ascii=False, indent=2) + "\n").encode("utf-8"))
    identity = (capture / "identity.json").read_bytes()
    (target / "identity.json").write_bytes(identity)
    for path in outputs:
        receipts.append({"frozen": str(path.relative_to(root)), "bytes": path.stat().st_size,
                         "sha256": hashlib.sha256(path.read_bytes()).hexdigest()})
    with receipt.open("x", encoding="utf-8") as stream:
        json.dump({"approval": 851, "capture": str(capture.relative_to(root)), "files": receipts},
                  stream, ensure_ascii=False, indent=2)
    print(f"Mechanically froze {len(outputs)} files from approved round1; no numeric computation.")


if __name__ == "__main__":
    main()
