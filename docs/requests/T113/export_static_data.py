"""One-time, fixed-object fixture export. Never reads the source working tree."""
import hashlib
import json
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[3]
REPO = "D:/AI/GPT6/N号引擎-维护-0.201-r45"
COMMIT = "d45e7547f6daba2a9d94707ac30d85b2e60b59c8"
LIST_HASH = "a02b4ecad466e3e80e7f40ab7d7e8474c55a508b5be21757fa34a8bf739310a6"
DEST = ROOT / "tests/fixtures/eve-static-data"


def git(*args):
    return subprocess.run(
        ["git", "-c", "safe.directory=" + REPO, "-C", REPO, *args],
        check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
    ).stdout


def sha(data):
    return hashlib.sha256(data).hexdigest()


def main():
    listing = (ROOT / "tests/NEngine.Integration.Tests/Dogma/Fixtures/native-graphs.json").read_bytes()
    assert sha(listing) == LIST_HASH
    frozen = json.loads(listing)
    assert frozen["sourceCommit"] == COMMIT
    assert len(frozen["sources"]) == 31
    files = []
    counts = {}
    fields = {}
    provenance = []
    for source in frozen["sources"]:
        path = source["path"]
        data = git("show", COMMIT + ":" + path)
        blob = git("rev-parse", COMMIT + ":" + path).decode("ascii").strip()
        assert (len(data), sha(data), blob) == (source["bytes"], source["sha256"], source["gitBlob"])
        assert hashlib.sha1(b"blob " + str(len(data)).encode() + b"\0" + data).hexdigest() == blob
        output = DEST / "files" / path
        output.parent.mkdir(parents=True, exist_ok=True)
        if output.exists():
            assert output.read_bytes() == data, "Existing fixture differs; do not overwrite it."
        else:
            output.write_bytes(data)
        files.append(source)
        if path.endswith(".jsonl"):
            table = "dogmaAttributes" if path.endswith("/attributes.jsonl") else Path(path).stem
            rows = [json.loads(line) for line in data.splitlines() if line.strip()]
            counts[table] = counts.get(table, 0) + len(rows)
            kinds = fields.setdefault(table, {})
            for row in rows:
                for key, value in row.items():
                    kinds.setdefault(key, set()).add(type(value).__name__)
        else:
            node = json.loads(data)
            provenance.append({"path": path, "keys": list(node), "source": node.get("source"),
                               "tables": node.get("tables"), "sha256": node.get("sha256")})
    subset = "".join(
        s["path"] + "\0" + str(s["bytes"]) + "\0" + s["sha256"] + "\n"
        for s in sorted(files, key=lambda item: item["path"])
    )
    manifest = {"format": "eve-static-data-subset-v1", "sourceCommit": COMMIT,
                "buildNumber": frozen["buildNumber"],
                "officialArchiveSha256": frozen["originalOfficialArchiveSha256"],
                "sourceManifestSha256": LIST_HASH, "subsetSha256": sha(subset.encode()), "files": files}
    DEST.mkdir(parents=True, exist_ok=True)
    encoded = (json.dumps(manifest, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    target = DEST / "manifest.json"
    if target.exists():
        assert target.read_bytes() == encoded, "Existing manifest differs; do not overwrite it."
    else:
        target.write_bytes(encoded)
    jsonl = [s for s in files if s["path"].endswith(".jsonl")]
    assert sum(s["bytes"] for s in files) == 6213998
    assert len(jsonl) == 26 and sum(s["bytes"] for s in jsonl) == 6202127
    print(json.dumps({"files": len(files), "bytes": 6213998, "jsonlFiles": len(jsonl),
                      "recordsBeforeMerge": counts, "subsetSha256": manifest["subsetSha256"],
                      "manifestSha256": sha(encoded), "provenanceSchema": provenance,
                      "coreFields": {t: {k: sorted(v) for k, v in fields[t].items()} for t in
                                     ["types", "groups", "categories", "dogmaAttributes", "dogmaEffects",
                                      "dogmaUnits", "typeDogma"]}}, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
