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
parser.add_argument("--remaining-stores", action="store_true")
args = parser.parse_args()
if args.last_five:
    FIELDS = ("falloffAttributeID", "resistanceAttributeID", "fittingUsageChanceAttributeID", "group", "direct-skill")
if args.remaining_stores:
    FIELDS = ("group", "direct-skill")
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
for field in FIELDS + (() if args.remaining_stores else ("name",)):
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
    store_audit = None
    with zipfile.ZipFile(case / "store-input.zip") as packed:
        expanded = sum(e.file_size for e in packed.infolist())
        union_rows = sum(len(rows(packed.read(e))) for e in packed.infolist())
        if args.remaining_stores:
            union = {}
            for path, raw in content.items():
                if not path.endswith(".jsonl"):
                    continue
                table = Path(path).stem
                table = "dogmaAttributes" if table == "attributes" else table
                records = union.setdefault(table, {})
                for line in raw.splitlines():
                    if not line.strip():
                        continue
                    row_id = json.loads(line)["_key"]
                    if row_id in records:
                        assert json.loads(records[row_id]) == json.loads(line)
                    else:
                        records[row_id] = line
            assert {e.filename for e in packed.infolist()} == {t + ".jsonl" for t in union}
            for table, records in union.items():
                expected = [records[row_id] for row_id in sorted(records)]
                assert packed.read(table + ".jsonl").splitlines() == expected
            store = case / "store"
            manifest = json.loads((store / "manifest.json").read_bytes())
            index = json.loads((store / "index.json").read_bytes())
            assert manifest["compilerVersion"] == "sde-index-v3"
            assert manifest["verification"] == "source_index_only" and not manifest["omittedEntries"]
            assert manifest["source"]["sha256"] == sha((case / "store-input.zip").read_bytes())
            assert manifest["source"]["expandedBytes"] == expanded
            assert manifest["source"]["bytes"] == (case / "store-input.zip").stat().st_size
            assert sha((store / "index.json").read_bytes()) == manifest["indexSha256"]
            assert sha((store / "coverage.json").read_bytes()) == manifest["coverageSha256"]
            assert set(index["tables"]) == set(manifest["tables"])
            for table, info in manifest["tables"].items():
                raw = (store / (table + ".jsonl")).read_bytes()
                source_lines = [line for line in packed.read(table + ".jsonl").splitlines() if line.strip()]
                assert raw == b"".join(line + b"\n" for line in source_lines)
                assert len(raw) == info["bytes"] and sha(raw) == info["sha256"]
                assert len(source_lines) == info["records"] == len(index["tables"][table])
                offset = 0
                for number, line in enumerate(source_lines, 1):
                    row_id = str(json.loads(line)["_key"])
                    span = index["tables"][table][row_id]
                    assert span == {"offset": offset, "bytes": len(line) + 1, "line": number}
                    offset += len(line) + 1
            store_audit = {"directory": str(store), "manifest_sha256": sha((store / "manifest.json").read_bytes()),
                           "physical_files": len(list(store.iterdir())),
                           "physical_bytes": sum(p.stat().st_size for p in store.iterdir() if p.is_file()),
                           "index_sha256": manifest["indexSha256"], "coverage_sha256": manifest["coverageSha256"],
                           "scope": "Raw31 ordered union=ZIP=store bytes; fullSHA/all index spans. Read-only, no Data."}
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
                    "cache_present": (cached / "source-lock.json").is_file(), "existing_archive_store": store_audit})
    if field == "name":
        prior = json.loads((ROOT / "docs/requests/T191/testing/metadata-result.json").read_bytes())
        match = next(c for c in prior["cases_in_execution_order"] if c["sample"] == "metadata-name")
        assert match["sealed_content_key"] == key
assert len({r["sealed_content_key"] for r in results[:len(FIELDS)]}) == len(FIELDS)
print(json.dumps({"scope": "NONNATIVE archived raw31/manifest content audit; no engine or store writes",
                  "cases": results[:len(FIELDS)],
                  "existing_name_calibration": None if args.remaining_stores else results[-1],
                  "limits": "No native PASS inferred; fresh selector must independently check each complete key."},
                 indent=2))
