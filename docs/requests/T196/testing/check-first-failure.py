"""Read-only verification of only the original T196 first-case failure and its lossless links."""
import hashlib
import json
from pathlib import Path

testing = Path("docs/requests/T196/testing")
leaf = testing / "runtime/c873c6fad51140c1afec87323e67080c"
run = testing / "first-runs/test-a6dadf41d9944d38a6e025b61d4efe58"
assert sum(p.stat().st_size for p in leaf.rglob("*") if p.is_file()) == 48408565
assert not (leaf / "capture-error.txt").exists() and not (leaf / "capture-incomplete.txt").exists()


def raw(name):
    return (leaf / name).read_bytes()


def read(name):
    return json.loads(raw(name))


def sha(value):
    return hashlib.sha256(value).hexdigest()


record_bytes = raw("records.json")
text = record_bytes.decode("utf-8")
decoder = json.JSONDecoder()
records, full_hashes = [], []
offset = 1
assert text[0] == "[" and text[-1] == "]"
while text[offset] != "]":
    start = offset
    record, offset = decoder.raw_decode(text, offset)
    records.append(record)
    full_hashes.append(sha(text[start:offset].encode("utf-8")))
    if text[offset] == ",":
        offset += 1
    else:
        assert text[offset] == "]"
index = read("record-index.json")
assert index["Path"] == "records.json" and index["Sha256"] == sha(record_bytes)
assert len(records) == len(index["Records"])
for i, entry in enumerate(index["Records"]):
    assert entry["Index"] == i and entry["Pointer"] == "/" + str(i)
    assert entry["Sha256"] == full_hashes[i]
    assert (entry["Table"], entry["Id"]) == (records[i]["Table"], records[i]["Id"])

link_count = 0


def links(value):
    global link_count
    if isinstance(value, dict):
        if value.get("Path") == "records.json":
            i = value["Index"]
            assert value["Pointer"] == "/" + str(i) and value["FileSha256"] == index["Sha256"]
            assert value["Sha256"] == full_hashes[i]
            assert (value["Table"], value["Id"]) == (records[i]["Table"], records[i]["Id"])
            link_count += 1
        else:
            for child in value.values():
                links(child)
    elif isinstance(value, list):
        for child in value:
            links(child)


identity = read("admitted-data-identity.json")
assert identity["Path"] == "admitted-data.json" and identity["Sha256"] == sha(raw(identity["Path"]))
data = read("admitted-data.json")
links(data)
assert len(data["Records"]) == len(records)
manifest = read("manifest.json")
file_count = 0
for entry in manifest["files"]:
    content = raw("input/" + entry["path"])
    assert len(content) == entry["bytes"] and sha(content) == entry["sha256"]
    blob = hashlib.sha1(b"blob " + str(len(content)).encode("ascii") + b"\0" + content).hexdigest()
    assert blob == entry["gitBlob"]
    file_count += 1
file_lines = {f["Path"]: raw("input/" + f["Path"]).decode("utf-8").splitlines()
              for f in data["Files"]}
source_count = 0
for record in records:
    for source in record["Sources"]:
        assert file_lines[source["File"]["Path"]][source["Line"] - 1] == source["RawLine"]
        assert json.loads(source["RawLine"])["_key"] == record["Id"]
        assert source["Raw"]["_key"] == record["Id"]
        source_count += 1
assert sha(raw("manifest.json")) == data["Binding"]["ManifestSha256"]
plan_identities = read("instance-plan-identities.json")
assert len(plan_identities) == 1 and plan_identities[0]["IdentityIndex"] == 0
plan_identity = plan_identities[0]
assert plan_identity["Sha256"] == sha(raw(plan_identity["Path"]))
plan = read(plan_identity["Path"])
assert plan["Data"] == identity and plan["InputSha256"] == sha(raw("request.json"))
links(plan)
assert read("application.json") is None and read("host.json") is None
public = read("public.json")
assert public["Failure"]["Code"] == "EVE_COMPILE_COVERAGE" and public["Snapshot"] is None
assert [e["Details"]["SkillTypeId"] for e in public["Analysis"]["Errors"]] == [3413, 3418, 3402]
assert all(e["Code"] == "SKILL_REQUIRED" for e in public["Analysis"]["Errors"])
receipt = json.loads((run / "result.json").read_bytes())
assert receipt["counts"][0]["total"] == "1" and receipt["counts"][0]["failed"] == "1"
assert receipt["source_before"] == receipt["source_after"]
assert receipt["binary_before"] == receipt["binary_after"]
assert not receipt.get("stop_reason") and not receipt["execution"]["timed_out"]
print(json.dumps({"read_only_capture_check": "PASS", "raw_files": file_count, "records": len(records),
                  "ordered_source_positions": source_count, "verified_links": link_count,
                  "plans": 1, "actual_application": None, "actual_host": None,
                  "capture_error": False, "quota_or_cancel_exercised": False}))
