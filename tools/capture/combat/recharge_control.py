"""Retain #727's original paid-source control bytes; never synthesize or recapture reference answers.

python tools/capture/combat/recharge_control.py --source <original c1-combat-uwrqc5i1 directory>
The fixture is a capacitor payment/anchor control, not thermal/source-adapter admission coverage.
"""
import argparse
import gzip
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
NAME = "combat-heat-source-local-shield"
COMMIT = "53ac75391ce1673a2fb591e676a351d10ef51c26"
DLL = "fe4672ada4a18d0cbbf041cda47791221e0dac99036bb777fdf157eea14204e1"
HASHES = {
    "request.json": "5ec3b078f15a597ec981853209d144259aa2b33eca8da04bdf358ac90ba9b0f8",
    "setup.json": "4b4b0692ba7d79ab8b8721f6f4ea87367adc2c78f83da45e3fc541159688ee1a",
    "raw.json": "cdfaddcbd81ba72d64c9f4edd57bad3f5124d9e8e808745612c6d69b9090668d",
}


def save(path, data, validate):
    if validate:
        if path.read_bytes() != data:
            raise ValueError(f"Retained fixture changed: {path.name}")
    else:
        path.write_bytes(data)


def retain(source, validate):
    core = source / "adapter/bin/legacy-combat/release/NEngine.Core.dll"
    if hashlib.sha256(core.read_bytes()).hexdigest() != DLL:
        raise ValueError("Original native DLL fingerprint changed")
    originals = {name: (source / NAME / name).read_bytes() for name in HASHES}
    for name, data in originals.items():
        if hashlib.sha256(data).hexdigest() != HASHES[name]:
            raise ValueError(f"Original bytes changed: {name}")
    raw = json.loads(originals["raw.json"])
    paid = [e for e in raw["events"] if e["kind"] == "Activated"]
    if len(paid) != 75 or any(e["sourceId"] != "owner" or e["amount"] != 18 for e in paid):
        raise ValueError("Original 75-payment control changed")
    target = ROOT / "tests/fixtures/recharge-control" / NAME
    if not validate:
        target.mkdir(parents=True, exist_ok=True)
    for name, data in originals.items():
        # Preserve the full raw bytes, including original line endings; do not project new answers.
        # Compress even JSON/EFT inputs so Git's text normalization cannot alter their identities.
        save(target / (name + ".gz"), gzip.compress(data, mtime=0), validate)
    for name in ("owner.eft", "target.eft"):
        save(target / (name + ".gz"), gzip.compress((source / NAME / name).read_bytes(), mtime=0), validate)
    provenance = {"issue": 727, "sourceCommit": COMMIT, "coreDllSha256": DLL, "sha256": HASHES}
    save(target / "provenance.json", (json.dumps(provenance, indent=2) + "\n").encode("utf-8"), validate)
    print(f"Retained original {NAME}: {len(paid)} payments, {len(raw['frames'])} anchor observations")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, required=True)
    parser.add_argument("--validate", action="store_true", help="Compare retained bytes without rewriting")
    args = parser.parse_args()
    retain(args.source, args.validate)
