"""Exact original31 source copies and request-only natural combat-drone skill controls."""
import hashlib
import json
import subprocess
from pathlib import Path

OWN = Path(__file__).resolve().parent
ROOT = OWN.parents[4]
PIN = "dfd33b40a03f961def88ddb8b47175c750c81789"
RAW_PIN = "d45e7547f6daba2a9d94707ac30d85b2e60b59c8"
TEMPLATE = "6894f15ad5139566279b7325974977d4e39f77e7"
TEMPLATE_PREFIX = "docs/requests/T900/rolling-source-preflight/"


def sha(raw):
    return hashlib.sha256(raw).hexdigest()


def save(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes((json.dumps(value, indent=2, ensure_ascii=True) + "\n").encode("utf-8"))


def git_bytes(pin, path):
    return subprocess.check_output(["git", "show", pin + ":" + path], cwd=ROOT)


def identity(pin, path):
    record = subprocess.check_output(["git", "ls-tree", pin, "--", path], cwd=ROOT).decode().strip()
    metadata, literal = record.split("\t", 1)
    mode, kind, blob = metadata.split()
    assert literal == path and kind == "blob", record
    return {"commit": pin, "mode": mode, "blob": blob, "path": path}


def keep(run, relative, raw):
    destination = run / relative
    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_bytes(raw)
    return {"path": relative, "bytes": len(raw), "sha256": sha(raw)}


def create(run):
    manifest_path = "tests/fixtures/eve-static-data/manifest.json"
    manifest_raw = git_bytes(PIN, manifest_path)
    manifest = json.loads(manifest_raw)
    keep(run, "original/manifest.json", manifest_raw)
    files, occurrences = [], []
    for entry in manifest["files"]:
        path = entry["path"]
        provider = "tests/fixtures/eve-static-data/files/" + path
        raw = git_bytes(PIN, provider)
        assert len(raw) == entry["bytes"] and sha(raw) == entry["sha256"], provider
        record = {**keep(run, "original/files/" + path, raw), "origin": identity(PIN, provider),
                  "label": "ORIGINAL UNMODIFIED; NO SUPPLEMENT"}
        assert record["origin"]["blob"] == entry["gitBlob"], provider
        files.append(record)
        if not path.endswith(".jsonl"):
            continue
        for number, line in enumerate(raw.splitlines(keepends=True), 1):
            row = json.loads(line)
            occurrences.append({"file": record["path"], "line": number, "table": Path(path).stem,
                                "key": row["_key"], "raw_line_sha256": sha(line),
                                "raw_line": line.decode("utf-8"), "origin": record["origin"]})
    assert len(files) == 31
    save(run / "original-files.json", files)
    save(run / "original-occurrences.json", occurrences)
    save(run / "derived-source-manifest.json", {"fixture_commit": PIN, "raw_commit": RAW_PIN,
         "approval": "FEASIBILITY ONLY; NOT CAPTURE OR ACCEPTANCE", "original_files": 31,
         "original_manifest": identity(PIN, manifest_path), "original_manifest_sha256": sha(manifest_raw),
         "official_archive_sha256": manifest["officialArchiveSha256"], "files": files,
         "record_edits": [], "supplement": []})
    request_path = "tests/NEngine.Integration.Tests/Dogma/Fixtures/rifter-example-skills.request.json"
    request_raw = git_bytes(PIN, request_path)
    keep(run, "requests/original.json", request_raw)
    original = json.loads(request_raw)
    assert original["drones"] == []
    skill = next(json.loads(o["raw_line"]) for o in occurrences
                 if o["table"] == "typeDogma" and o["key"] == 24241)
    prerequisite = next(json.loads(o["raw_line"]) for o in occurrences
                        if o["table"] == "typeDogma" and o["key"] == 3436)
    attrs = {a["attributeID"]: a["value"] for a in skill["dogmaAttributes"]}
    assert attrs[182] == 3436 and attrs[277] == 1 and attrs[292] == 5
    required_ids = (182, 183, 184, 1285, 1289, 1290)
    assert not any(a["attributeID"] in required_ids for a in prerequisite["dogmaAttributes"])
    controls = []
    for name, level in (("baseline", None), ("natural-level1", 1), ("natural-level3", 3),
                        ("natural-level5", 5)):
        request = json.loads(request_raw)
        changes = []
        if level is not None:
            request["skills"]["24241"] = level
            request["skills"]["3436"] = 1
            changes = [{"path": "/skills/24241", "before": original["skills"].get("24241"),
                        "after": level}, {"path": "/skills/3436", "before": original["skills"].get("3436"),
                                          "after": 1}]
        encoded = request_raw if level is None else (json.dumps(request, separators=(",", ":")) + "\n").encode()
        assert request["items"] == original["items"] and request["drones"] == []
        assert all(request[k] == v for k, v in original.items() if k != "skills")
        controls.append({"id": name, "level": level, "request": keep(run, "requests/" + name + ".json", encoded),
                         "original": identity(PIN, request_path), "original_sha256": sha(request_raw),
                         "changes": changes, "original_skill": skill, "real_prerequisite": prerequisite,
                         "sde_edits": [], "label": "UNMODIFIED NATURAL SDE; REQUEST-ONLY SKILL EDITS"})
    save(run / "request-controls.json", controls)
    path = TEMPLATE_PREFIX + "run-6703c77fa2d94ea38391145b735b6d9d/identity-before.json"
    keep(run, "template/identity-before.json", git_bytes(TEMPLATE, path))
    save(run / "template/pins.json", {"template": TEMPLATE, "identity": identity(TEMPLATE, path),
         "dependency_graph": "Same existing SDK compiler/reference pack/Core DLL; no new package or restore."})
