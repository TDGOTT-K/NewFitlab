"""Audit four explicitly named original stop archives; no engine, parent scan or Data/Records reads."""
import argparse
import hashlib
import json
import struct
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
ARCHIVE = Path("C:/Users/23779/AppData/Local/Temp/NewFitlab-storage-recovery-20261007-0122/T191-testing-runtime")
FIXTURE = ROOT / "tests/fixtures/eve-static-data"
FIELDS = ("name", "effectCategoryID", "durationAttributeID", "rangeAttributeID")
parser = argparse.ArgumentParser()
parser.add_argument("--stopped", type=int, choices=(6441, 6442), default=6441)
parser.add_argument("--case", action="append", required=True, help="Exact field=archived-relative-case-name")
args = parser.parse_args()
cases = dict(value.split("=", 1) for value in args.case)
assert len(args.case) == len(cases) == 4 and set(cases) == set(FIELDS)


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


manifest_bytes = (FIXTURE / "manifest.json").read_bytes()
original = json.loads(manifest_bytes)
assert sha(manifest_bytes) == "7dadca45d331a82fec6390dd93c9bdaed9fe55c72892129bf988de8a35ec9646"
assert len(original["files"]) == 31
results = []
for field in FIELDS:
    name = cases[field]
    assert Path(name).name == name and name.startswith("stop-" + str(args.stopped) + "-" + field + "-")
    case = ARCHIVE / name
    assert (case / "original-manifest.json").read_bytes() == manifest_bytes
    derived_manifest = (case / "derived-manifest.json").read_bytes()
    entries = json.loads(derived_manifest)["files"]
    assert [e["path"] for e in entries] == [e["path"] for e in original["files"]]
    content = {}
    changed = []
    for entry, initial in zip(entries, original["files"]):
        path = entry["path"]
        base = (FIXTURE / "files" / path).read_bytes()
        assert (case / "original" / path).read_bytes() == base
        assert sha(base) == initial["sha256"]
        raw = (case / "derived" / path).read_bytes()
        assert len(raw) == entry["bytes"] and sha(raw) == entry["sha256"]
        assert hashlib.sha1(b"blob " + str(len(raw)).encode() + b"\0" + raw).hexdigest() == entry["gitBlob"]
        content[path] = raw
        if base != raw:
            changed.append(path)
        if not path.endswith(".jsonl"):
            if not path.endswith("provenance.json"):
                assert base == raw
            continue
        before, after = rows(base), rows(raw)
        assert len(before) == len(after)
        for left, right in zip(before, after):
            if path.endswith("eve-static-3503375/dogmaEffects.jsonl") and left["_key"] == args.stopped:
                left[field] = "ordinaryPropulsion" if field == "name" else 2 if field == "effectCategoryID" else 73
            if path.endswith("eve-static-3503375/typeDogma.jsonl") and left["_key"] == 447:
                attribute = [a for a in left["dogmaAttributes"] if a["attributeID"] == 1350]
                assert len(attribute) == 1
                attribute[0]["value"] = 0
            assert left == right, (field, path, left["_key"])
    assert sum(path.endswith(".jsonl") for path in changed) == 2
    for path, raw in content.items():
        if not path.endswith("provenance.json"):
            continue
        prefix = path[:path.rfind("/") + 1]
        siblings = [p for p in content if p.startswith(prefix) and p.endswith(".jsonl")]
        provenance = {"buildNumber": 3503375,
                      "originalArchiveSha256": "ae0c9a8f2b695f3d425fa32db3f6087e6c8e7094e016d9c7f78b147a30a182d2"}
        if len(siblings) == 1:
            provenance.update(ids=[row["_key"] for row in rows(content[siblings[0]])], sha256=sha(content[siblings[0]]))
        else:
            provenance["tables"] = {Path(p).stem: {"records": len(rows(content[p])), "sha256": sha(content[p])}
                                    for p in siblings}
        assert json.loads(raw) == provenance, path
    expected_manifest = json.loads(manifest_bytes)
    expected_manifest["files"] = entries
    material = "".join(e["path"] + "\0" + str(e["bytes"]) + "\0" + e["sha256"] + "\n"
                       for e in sorted(entries, key=lambda e: e["path"]))
    expected_manifest["subsetSha256"] = sha(material.encode())
    assert json.loads(derived_manifest) == expected_manifest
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
    store = case / "store"
    store_manifest_bytes = (store / "manifest.json").read_bytes()
    manifest = json.loads(store_manifest_bytes)
    index_bytes = (store / "index.json").read_bytes()
    index = json.loads(index_bytes)
    archive_bytes = (case / "store-input.zip").read_bytes()
    assert manifest["compilerVersion"] == "sde-index-v3"
    assert manifest["verification"] == "source_index_only" and not manifest["omittedEntries"]
    assert sha(index_bytes) == manifest["indexSha256"]
    assert sha((store / "coverage.json").read_bytes()) == manifest["coverageSha256"]
    assert set(index["tables"]) == set(manifest["tables"]) == set(union) and len(union) == 12
    with zipfile.ZipFile(case / "store-input.zip") as packed:
        assert {e.filename for e in packed.infolist()} == {t + ".jsonl" for t in union}
        expanded = sum(e.file_size for e in packed.infolist())
        for table, records in union.items():
            lines = [records[row_id] for row_id in sorted(records)]
            assert packed.read(table + ".jsonl").splitlines() == lines
            raw = (store / (table + ".jsonl")).read_bytes()
            assert raw == b"".join(line + b"\n" for line in lines)
            info = manifest["tables"][table]
            assert len(raw) == info["bytes"] and sha(raw) == info["sha256"]
            assert len(lines) == info["records"] == len(index["tables"][table])
            offset = 0
            for number, line in enumerate(lines, 1):
                assert index["tables"][table][str(json.loads(line)["_key"])] == {
                    "offset": offset, "bytes": len(line) + 1, "line": number}
                offset += len(line) + 1
    source = {"schemaVersion": 1, "dataset": "eve-online-sde", "buildNumber": 3503375,
              "releaseDate": "2026-09-10T11:09:04Z", "format": "jsonl-zip",
              "sourceUrl": "https://example.invalid/t191-original-record-union",
              "releaseMetadataUrl": "https://example.invalid/fixture", "bytes": len(archive_bytes),
              "sha256": sha(archive_bytes), "sha256Provenance": "Original31 or labelled variant.",
              "zipEntries": len(union), "expandedBytes": expanded}
    assert manifest["source"] == source
    physical = list(store.iterdir())
    assert len(physical) == 15 and all(p.is_file() for p in physical)
    union_rows = sum(map(len, union.values()))
    results.append({"field": field, "archive_case": name, "sealed_content_key": content_key(derived_manifest, content),
                    "binding_manifest_sha256": sha(derived_manifest),
                    "subset_sha256": json.loads(derived_manifest)["subsetSha256"], "changed_files": changed,
                    "raw31_bytes": sum(map(len, content.values())), "zip_sha256": sha(archive_bytes),
                    "zip_bytes": len(archive_bytes), "expanded_bytes": expanded, "union_rows": union_rows,
                    "old_import_upper_bytes": 8 * expanded + 1024 * union_rows + 131072,
                    "readonly_store_manifest_sha256": sha(store_manifest_bytes), "readonly_store_files": 15,
                    "readonly_store_bytes": sum(p.stat().st_size for p in physical),
                    "index_sha256": manifest["indexSha256"], "coverage_sha256": manifest["coverageSha256"],
                    "source_lock": source})
assert len({r["sealed_content_key"] for r in results}) == 4
print(json.dumps({"scope": "NONNATIVE exact four raw31 ordered union=ZIP=12tables/index/coverage; no Data/Records",
                  "cases": results, "limits": "No native PASS, parent scan or archive writes."}, indent=2))
