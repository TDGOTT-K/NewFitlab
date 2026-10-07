"""Mechanical freezing of a coordinator-approved capture; never invokes an engine."""
import argparse
import hashlib
import json
from pathlib import Path


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("capture")
    parser.add_argument("--approval", type=int, required=True)
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[3]
    capture = (root / args.capture).resolve()
    target = root / "tests/NEngine.Integration.Tests/NativeFitting/SkillHostReference"
    receipt = root / ".tools/T149-freeze-receipt.json"
    cases = json.loads((capture / "receipt.json").read_bytes())["Cases"]
    ids = ("skill-bad-pair", "skill-unsupported-pair", "skill-state-after", "skill-state-before",
           "skill-occupied", "skill-offline-rig", "skill-declaration", "skill-adapter",
           "skill-structure-after", "skill-structure-before")
    if tuple(c["Id"] for c in cases) != ids:
        raise ValueError("Capture does not contain the ten contract candidates in original order.")
    names = [c["Id"] + ".json" for c in cases] + ["identity.json"]
    if receipt.exists() or any((target / name).exists() for name in names):
        raise FileExistsError("Existing frozen output/receipt; refusing every overwrite.")
    for c in cases:
        json.loads((capture / c["Id"] / "observed.json").read_bytes())
    json.loads((capture / "identity.json").read_bytes())
    files = []
    for c in cases:
        source = capture / c["Id"] / "observed.json"
        destination = target / (c["Id"] + ".json")
        copy(source, destination, root, files)
    copy(capture / "identity.json", target / "identity.json", root, files)
    with receipt.open("x", encoding="utf-8") as stream:
        json.dump({"approval": args.approval, "capture": str(capture.relative_to(root)), "files": files},
                  stream, ensure_ascii=False, indent=2)
    print(f"Mechanically froze {len(names)} whole objects, byte-identical to approved capture.")


def copy(source, destination, root, files):
    data = source.read_bytes()
    with destination.open("xb") as stream:
        stream.write(data)
    files.append({"source": str(source.relative_to(root)), "frozen": str(destination.relative_to(root)),
                  "bytes": len(data), "sha256": hashlib.sha256(data).hexdigest()})


if __name__ == "__main__":
    main()
