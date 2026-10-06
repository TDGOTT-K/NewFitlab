"""Build isolated natural input evidence from fixed original Git bytes; never edit provider files."""
import hashlib
import json
import subprocess
from pathlib import Path

OWN = Path(__file__).resolve().parent
ROOT = OWN.parents[4]
PIN = "91348d00addd96081930c5e1f23a3bea02920416"
TEMPLATE = "6894f15ad5139566279b7325974977d4e39f77e7"
TEMPLATE_FIXTURE = "7b773d4286adf03bffe733a382cbabbea79738c1"
RAW_PIN = "d45e7547f6daba2a9d94707ac30d85b2e60b59c8"
RAW_REPO = Path("D:/AI/GPT6/N号引擎-维护-0.201-r45")
TEMPLATE_PREFIX = "docs/requests/T900/rolling-source-preflight/"


def sha(raw):
    return hashlib.sha256(raw).hexdigest()


def save(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes((json.dumps(value, indent=2, ensure_ascii=True) + "\n").encode("utf-8"))


def git_bytes(pin, path, repo=ROOT):
    return subprocess.check_output(["git", "show", pin + ":" + path], cwd=repo)


def identity(pin, path, repo=ROOT):
    record = subprocess.check_output(["git", "ls-tree", pin, "--", path], cwd=repo).decode().strip()
    metadata, literal = record.split("\t", 1)
    mode, kind, blob = metadata.split()
    assert literal == path and kind == "blob", record
    return {"commit": pin, "mode": mode, "blob": blob, "path": path}


def keep(run, relative, raw):
    destination = run / relative
    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_bytes(raw)
    return {"path": relative, "bytes": len(raw), "sha256": sha(raw)}


def originals(run):
    manifest_path = "tests/fixtures/eve-static-data/manifest.json"
    raw = git_bytes(PIN, manifest_path)
    assert raw == git_bytes(TEMPLATE_FIXTURE, manifest_path)
    keep(run, "original/manifest.json", raw)
    manifest = json.loads(raw)
    inventory, occurrences, files = [], [], []
    for entry in manifest["files"]:
        path = entry["path"]
        provider = "tests/fixtures/eve-static-data/files/" + path
        content = git_bytes(PIN, provider)
        assert sha(content) == entry["sha256"] and len(content) == entry["bytes"], provider
        assert content == git_bytes(TEMPLATE_FIXTURE, provider), provider
        record = keep(run, "original/files/" + path, content)
        record["origin"] = identity(PIN, provider)
        assert record["origin"]["blob"] == entry["gitBlob"], provider
        inventory.append(record)
        files.append({**record, "label": "ORIGINAL UNCHANGED"})
        if path.endswith(".jsonl"):
            for line, raw_line in enumerate(content.splitlines(keepends=True), 1):
                row = json.loads(raw_line)
                table = Path(path).stem
                occurrences.append({"file": record["path"], "line": line, "table": table,
                                    "key": row["_key"], "raw_line_sha256": sha(raw_line),
                                    "raw_line": raw_line.decode("utf-8"), "origin": record["origin"]})
    assert len(inventory) == 31
    save(run / "original-files.json", inventory)
    save(run / "original-occurrences.json", occurrences)
    return raw, files, occurrences


def supplement(run):
    prefix = "tests/fixtures/cloaking-3503375-v3/"
    provenance = git_bytes(RAW_PIN, prefix + "provenance.json", RAW_REPO)
    origin_files = [keep(run, "originating/" + prefix + "provenance.json", provenance)]
    origin_files[0]["origin"] = identity(RAW_PIN, prefix + "provenance.json", RAW_REPO)
    selected = {"types": {11370}, "typeDogma": {11370}, "groups": {330},
                "dogmaEffects": {854, 5945}, "dogmaAttributes": {306, 3118}, "dogmaUnits": {3}}
    files, all_occurrences, selected_occurrences = [], [], []
    for table, wanted in selected.items():
        path = prefix + table + ".jsonl"
        raw = git_bytes(RAW_PIN, path, RAW_REPO)
        assert sha(raw) == json.loads(provenance)["tables"][table]["sha256"], path
        info = keep(run, "originating/" + path, raw)
        info["origin"] = identity(RAW_PIN, path, RAW_REPO)
        origin_files.append(info)
        kept = []
        for line, raw_line in enumerate(raw.splitlines(keepends=True), 1):
            row = json.loads(raw_line)
            occurrence = {"file": info["path"], "line": line, "table": table, "key": row["_key"],
                          "raw_line_sha256": sha(raw_line), "raw_line": raw_line.decode("utf-8"),
                          "origin": info["origin"], "selected": row["_key"] in wanted}
            all_occurrences.append(occurrence)
            if occurrence["selected"]:
                kept.append(raw_line)
                selected_occurrences.append({**occurrence, "derived_line": len(kept),
                                             "derived_file": "supplement/" + table + ".jsonl"})
        assert len(kept) == len(wanted), table
        files.append({**keep(run, "supplement/" + table + ".jsonl", b"".join(kept)),
                      "label": "EIGHT NATURAL UNMODIFIED RAW ROWS"})
    assert len(selected_occurrences) == 8
    save(run / "originating-files.json", origin_files)
    save(run / "originating-occurrences.json", all_occurrences)
    save(run / "supplement-occurrences.json", selected_occurrences)
    return files, selected_occurrences


def requests(run, original_occurrences):
    path = "tests/NEngine.Integration.Tests/Dogma/Fixtures/rifter-example-skills.request.json"
    raw = git_bytes(PIN, path)
    keep(run, "requests/original.json", raw)
    # Read the real prerequisite record; attributes180/181 are training attributes, not required-skill pairs.
    skill = next(json.loads(o["raw_line"]) for o in original_occurrences
                 if o["table"] == "typeDogma" and o["key"] == 11579)
    prerequisite = next(json.loads(o["raw_line"]) for o in original_occurrences
                        if o["table"] == "typeDogma" and o["key"] == 3426)
    attributes = {a["attributeID"]: a["value"] for a in skill["dogmaAttributes"]}
    assert attributes[182] == 3426 and attributes[277] == 4
    assert not any(a["attributeID"] in (182, 183, 184, 1285, 1289, 1290)
                   for a in prerequisite["dogmaAttributes"])
    controls = []
    for name, count in (("natural-no-target", 0), ("natural-single", 1), ("natural-two-targets", 2)):
        request = json.loads(raw)
        before_items, before_skills = request["items"], request["skills"].copy()
        request["id"] = "cloaking-848-" + name
        request["skills"]["11579"] = 3
        request["skills"]["3426"] = 4
        request["items"] = [{"mutation": None, "id": "cloak" + str(i + 1), "typeId": 11370,
                             "chargeTypeId": None, "slotIndex": i, "online": False,
                             "active": False, "overheated": False} for i in range(count)]
        encoded = (json.dumps(request, ensure_ascii=False, separators=(",", ":")) + "\n").encode()
        record = keep(run, "requests/" + name + ".json", encoded)
        controls.append({"id": name, "label": "NATURAL ORIGINAL SDE; REQUEST-ONLY VARIANT",
                         "request": record, "original": identity(PIN, path), "original_sha256": sha(raw),
                         "changes": [{"path": "/id", "before": json.loads(raw)["id"],
                                      "after": request["id"]},
                                     {"path": "/items", "before": before_items, "after": request["items"]},
                                     {"path": "/skills", "before": before_skills, "after": request["skills"]}],
                         "source_prerequisite": skill, "prerequisite_record": prerequisite,
                         "sde_record_edits": []})
    save(run / "request-controls.json", controls)


def create(run):
    manifest_raw, files, occurrences = originals(run)
    extra_files, selected = supplement(run)
    for new in selected:
        assert not any(o["table"] == new["table"] and o["key"] == new["key"] for o in occurrences)
    save(run / "derived-source-manifest.json", {"format": "bounded-natural-source-investigation-v1",
         "approval": "NOT APPROVED; NOT CAPTURE OR ACCEPTANCE", "fixture_commit": PIN,
         "raw_commit": RAW_PIN, "original_manifest_sha256": sha(manifest_raw),
         "official_archive_sha256": json.loads(manifest_raw)["officialArchiveSha256"],
         "altered_original_rows": [], "files": files + extra_files, "supplement": selected})
    requests(run, occurrences)
    for name in ("Public1851.cs", "run_preflight.py"):
        path = TEMPLATE_PREFIX + name
        content = git_bytes(TEMPLATE, path)
        keep(run, "template/" + name, content)
    template_identity = TEMPLATE_PREFIX + "run-6703c77fa2d94ea38391145b735b6d9d/identity-before.json"
    keep(run, "template/identity-before.json", git_bytes(TEMPLATE, template_identity))
    save(run / "template/pins.json", {"template_commit": TEMPLATE, "fixture_commit": TEMPLATE_FIXTURE,
         "files": [identity(TEMPLATE, TEMPLATE_PREFIX + name) for name in ("Public1851.cs", "run_preflight.py")],
         "observer_change": "Effect848/case names and derived source files only; original public API observer."})
