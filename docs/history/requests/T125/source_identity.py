"""Hash-only verification; frozen source body is never printed or interpreted outside approved windows."""
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
CARRIER = ROOT / "docs/requests/T900/native-application-sources"


def sha(data):
    return hashlib.sha256(data).hexdigest()


def main():
    manifest = json.loads((CARRIER / "manifest.json").read_bytes())
    assert manifest["sourceCommit"] == "d45e7547f6daba2a9d94707ac30d85b2e60b59c8"
    entry = manifest["files"][0]
    # Only hashes and pre-approved windows; no full frozen file is sent to the model.
    original = (ROOT / "oracle/raw/src" / entry["Source"]).read_bytes()
    assert sha(original) == entry["SourceSha256"]
    blob = hashlib.sha1(b"blob " + str(len(original)).encode() + b"\0" + original).hexdigest()
    assert blob == entry["GitBlob"]
    carrier = (ROOT / entry["Path"]).read_bytes()
    assert len(carrier) == entry["Bytes"] and sha(carrier) == entry["Sha256"]
    lines = original.splitlines(keepends=True)
    extracted = b"# " + entry["Source"].encode() + b" @ " + manifest["sourceCommit"].encode() + b"\n"
    for window in entry["Ranges"]:
        data = b"".join(lines[window["First"] - 1:window["Last"]])
        assert len(data) == window["Bytes"] and sha(data) == window["Sha256"]
        extracted += f'# lines {window["First"]}-{window["Last"]}\n'.encode() + data
    assert extracted == carrier
    patched = json.loads((ROOT / "oracle/patched/ORACLE.json").read_bytes())
    assert len(patched["source_files"]) == 542
    assert not patched["blocking_remaining"]
    assert len(patched["copied_math"]) == 12
    raw = json.loads((ROOT / "oracle/raw/ORACLE.json").read_bytes())
    source_count = len(patched["source_files"])
    output_count = len(patched["outputs"])
    asset_count = source_count + output_count + len(raw["source_files"]) + len(raw["outputs"]) + 2
    assert asset_count == 1081
    print(json.dumps({"carrier": entry, "verified": True, "patchedSourceFiles": source_count,
                      "patchedOutputFiles": output_count, "rawPatchedAssets": asset_count}, indent=2))


if __name__ == "__main__":
    main()
