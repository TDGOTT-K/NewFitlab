"""Seal/check complete raw and patched assets before/after the bounded numeric run."""
import hashlib
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
SEAL = ROOT / ".tools/T128-reference-seal.json"


def snapshot():
    result = {}
    for variant in ("raw", "patched"):
        base = ROOT / "oracle" / variant
        manifest_bytes = (base / "ORACLE.json").read_bytes()
        manifest = json.loads(manifest_bytes)
        assert manifest["commit"] == "d45e7547f6daba2a9d94707ac30d85b2e60b59c8"
        assert manifest["sdk"] == "10.0.401"
        assert manifest["detMathPatched"] == (variant == "patched")
        expected = manifest["source_files"] | manifest["outputs"]
        assert "bin/NEngine.Core.dll" in expected
        expected["ORACLE.json"] = hashlib.sha256(manifest_bytes).hexdigest()
        for name, digest in expected.items():
            path = base / name
            value = path.read_bytes()
            assert hashlib.sha256(value).hexdigest() == digest, str(path)
            result[path.relative_to(ROOT).as_posix()] = {"bytes": len(value), "sha256": digest}
    return result


if __name__ == "__main__":
    current = snapshot()
    if sys.argv[1:] == ["seal"]:
        assert not SEAL.exists(), "Do not replace a pre-numeric seal"
        SEAL.write_text(json.dumps(current, indent=2) + "\n", encoding="utf-8")
    else:
        assert sys.argv[1:] == ["check"]
        assert current == json.loads(SEAL.read_text(encoding="utf-8")), "Reference assets changed"
    print(json.dumps({"assets": len(current), "seal": str(SEAL), "verified": True}))
