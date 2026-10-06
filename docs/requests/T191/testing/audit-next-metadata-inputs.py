"""Read archived raw31/manifest/ZIP only; bind selected content without engine execution or large writes."""
import argparse
import hashlib
import json
import struct
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
ARCHIVE = Path("C:/Users/23779/AppData/Local/Temp/NewFitlab-storage-recovery-20261007-0122/T191-testing-runtime")
FIXTURE = ROOT / "tests/fixtures/eve-static-data"
FIELDS = ("electronicChance", "propulsionChance", "disallowAutoRepeat", "isAssistance", "isWarpSafe", "isOffensive")
parser = argparse.ArgumentParser()
parser.add_argument("--last-five", action="store_true")
args = parser.parse_args()
if args.last_five:
    FIELDS = ("falloffAttributeID", "resistanceAttributeID", "fittingUsageChanceAttributeID", "group", "direct-skill")
MANIFEST = (FIXTURE / "manifest.json").read_bytes()
original = json.loads(MANIFEST)

def sha(raw):
    return hashlib.sha256(raw).hexdigest()

def rows(raw):
    return [json.loads(line) for line in raw.splitlines() if line.strip()]

def content_key(manifest, content):
    digest = hashlib.sha256()
    def add(raw):
        digest.update(struct.pack("<i", len(raw)))
        digest.update(raw)
    add(manifest)
    digest.update(struct.pack("<i", len(content)))
    for name, raw in sorted(content.items()):
        add(name.encode("utf-8"))
        add(raw)
    return digest.hexdigest()

assert sha(MANIFEST) == "7dadca45d331a82fec6390dd93c9bdaed9fe55c72892129bf988de8a35ec9646"
assert len(original["files"]) == 31
results = []
for field in FIELDS + ("name",):
    candidates = [p for p in ARCHIVE.glob("metadata-" + field + "-*") if (p / "derived-manifest.json").is_file()]
    assert candidates, field
    case = sorted(candidates)[0]
    assert (case / "original-manifest.json").read_bytes() == MANIFEST
    derived_manifest = (case / "derived-manifest.json").read_bytes()
    entries = json.loads(derived_manifest)["files"]
    for duplicate in candidates:
        assert (duplicate / "derived-manifest.json").read_bytes() == derived_manifest
        for entry in entries:
            raw = (duplicate / "derived" / entry["path"]).read_bytes()
            assert len(raw) == entry["bytes"] and sha(raw) == entry["sha256"]
    assert [e["path"] for e in entries] == [e["path"] for e in original["files"]]
    content = {}
    for entry, initial in zip(entries, original["files"]):
        path = entry["path"]
        base = (FIXTURE / "files" / path).read_bytes()
        assert (case / "original" / path).read_bytes() == base
        assert sha(base) == initial["sha256"]
        raw = (case / "derived" / path).read_bytes()
        assert len(raw) == entry["bytes"] and sha(raw) == entry["sha256"]
        assert hashlib.sha1(b"blob " + str(len(raw)).encode() + b"\0" + raw).hexdigest() == entry["gitBlob"]
        content[path] = raw
        if path.endswith(".jsonl"):
            before, after = rows(base), rows(raw)
            assert len(before) == len(after)
            for left, right in zip(before, after):
                if path.endswith("eve-static-3503375/dogmaEffects.jsonl") and left["_key"] == 5934:
                    if field == "name":
                        left[field] = "differentWarpSource"
                    elif field.endswith("ID"):
                        left[field] = 105
                    elif field not in ("group", "direct-skill"):
                        left[field] = field != "isOffensive"
                if field == "group" and path.endswith("eve-static-3503375/types.jsonl") and left["_key"] == 447:
                    left["groupID"] = 208
                if path.endswith("eve-static-3503375/typeDogma.jsonl") and left["_key"] == 447:
                    if field == "direct-skill":
                        remove = {182, 183, 184, 1285, 1289, 1290, 277, 278, 279, 1286, 1287, 1288}
                        left["dogmaAttributes"] = [a for a in left["dogmaAttributes"] if a["attributeID"] not in remove]
                    attr = [a for a in left["dogmaAttributes"] if a["attributeID"] == 1350]
                    assert len(attr) == 1
                    attr[0]["value"] = 0
                assert left == right, (field, path, left["_key"])
    key = content_key(derived_manifest, content)
    with zipfile.ZipFile(case / "store-input.zip") as packed:
        expanded = sum(e.file_size for e in packed.infolist())
        union_rows = sum(len(rows(packed.read(e))) for e in packed.infolist())
    cached = ROOT / "docs/requests/T191/testing/runtime/shared/stores" / key
    results.append({"field": field, "archive_case": str(case), "complete_raw_captures": len(candidates),
                    "sealed_content_key": key,
                    "binding_manifest_sha256": sha(derived_manifest),
                    "subset_sha256": json.loads(derived_manifest)["subsetSha256"],
                    "raw31_bytes": sum(map(len, content.values())),
                    "zip_sha256": sha((case / "store-input.zip").read_bytes()),
                    "zip_bytes": (case / "store-input.zip").stat().st_size,
                    "expanded_bytes": expanded, "union_rows": union_rows,
                    "import_upper_bytes": 8 * expanded + 1024 * union_rows + 131072,
                    "cache_present": (cached / "source-lock.json").is_file()})
    if field == "name":
        prior = json.loads((ROOT / "docs/requests/T191/testing/metadata-result.json").read_bytes())
        match = next(c for c in prior["cases_in_execution_order"] if c["sample"] == "metadata-name")
        assert match["sealed_content_key"] == key
assert len({r["sealed_content_key"] for r in results[:len(FIELDS)]}) == len(FIELDS)
print(json.dumps({"scope": "NONNATIVE archived raw31/manifest content audit; no engine or store writes",
                  "cases": results[:len(FIELDS)], "existing_name_calibration": results[-1],
                  "limits": "No native PASS inferred; fresh selector must independently check each complete key."},
                 indent=2))
