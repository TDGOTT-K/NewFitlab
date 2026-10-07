"""Raw frozen oracle provenance. No DetMath equivalence or cross-machine claim is inferred."""
import argparse
import hashlib
import json
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RAW = ROOT / "oracle/raw"
COMMIT = "d45e7547f6daba2a9d94707ac30d85b2e60b59c8"


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def sources():
    return {p.relative_to(RAW).as_posix(): digest(p) for p in sorted((RAW / "src").rglob("*"))
            if p.is_file() and not {"bin", "obj"}.intersection(p.relative_to(RAW / "src").parts)}


def verify():
    manifest = json.loads((RAW / "ORACLE.json").read_text(encoding="utf-8"))
    if manifest["commit"] != COMMIT or manifest["detMathPatched"]:
        raise ValueError("wrong frozen oracle identity")
    if manifest["source_files"] != sources():
        raise ValueError("oracle source files changed")
    for name, expected in manifest["outputs"].items():
        if digest(RAW / name) != expected:
            raise ValueError("oracle output changed: " + name)
    return manifest


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("command", choices=["write", "check"])
    parser.add_argument("--source")
    args = parser.parse_args()
    if args.command == "write":
        manifest = {"commit": COMMIT, "sourceRepository": args.source, "detMathPatched": False,
                    "scope": "Windows raw reference; patched math and cross-platform equivalence unverified",
                    "sdk": subprocess.check_output(["dotnet", "--version"], text=True).strip(),
                    "source_files": sources(),
                    "outputs": {p.relative_to(RAW).as_posix(): digest(p) for p in sorted((RAW / "bin").glob("*"))
                                if p.is_file()}}
        manifest["outputs"]["export.tar"] = digest(RAW / "export.tar")
        (RAW / "ORACLE.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    result = verify()
    print(json.dumps({"commit": result["commit"], "sdk": result["sdk"],
                      "source_files": len(result["source_files"]), "detMathPatched": False}))


if __name__ == "__main__":
    main()
