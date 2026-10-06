"""Read one captured case; check full links and optional archived Data without writing expanded copies."""
import argparse
import hashlib
import json
from pathlib import Path

parser = argparse.ArgumentParser()
parser.add_argument("case", type=Path)
parser.add_argument("--archived-case", type=Path)
args = parser.parse_args()
case = args.case.resolve()
schema = json.loads((case / "native-evidence-schema.json").read_bytes())
assert schema["caseId"] == case.name
files = {}

def load(identity):
    path = (case / identity["File"]).resolve()
    raw = path.read_bytes()
    assert len(raw) == identity["Bytes"]
    assert hashlib.sha256(raw).hexdigest() == identity["Sha256"]
    files[path] = identity["Sha256"]
    return path, raw

record_path, record_bytes = load(schema["recordsFile"])
data_path, data_bytes = load(schema["dataFile"])
records = json.loads(record_bytes)
data = json.loads(data_bytes)
assert len(records) == len(schema["records"])
assert len({(r["Table"], r["Id"]) for r in records}) == len(records)
# A standalone C# record has the exact same bytes as its array element minus one two-space indent.
decoder = json.JSONDecoder()
text = record_bytes.decode("utf-8")
position = 1
digests = []
for record in records:
    while text[position] in " \r\n,":
        position += 1
    value, end = decoder.raw_decode(text, position)
    assert value == record
    standalone = text[position:end].replace("\n  ", "\n").encode("utf-8")
    digests.append(hashlib.sha256(standalone).hexdigest())
    position = end
for i, (record, entry) in enumerate(zip(records, schema["records"])):
    assert entry == {"index": i, "pointer": "/" + str(i), "table": record["Table"],
                     "id": record["Id"], "recordSha256": digests[i]}

record_links = 0
data_links = 0

def record_link(link, owner):
    if owner == data_path:
        assert "caseId" not in link
    else:
        assert link["caseId"] == case.name
    assert (owner.parent / link["file"]).resolve() == record_path
    assert link["fileSha256"] == schema["recordsFile"]["Sha256"]
    i = link["index"]
    assert type(i) is int and 0 <= i < len(records)
    record = records[i]
    assert link["pointer"] == "/" + str(i)
    assert (link["table"], link["id"]) == (record["Table"], record["Id"])
    assert link["recordSha256"] == digests[i]
    return record

def expand(value, owner):
    global record_links, data_links
    if isinstance(value, list):
        return [expand(child, owner) for child in value]
    if not isinstance(value, dict):
        return value
    if set(value) == {"$t191Record"}:
        record_links += 1
        return record_link(value["$t191Record"], owner)
    if set(value) == {"$t191Data"}:
        link = value["$t191Data"]
        assert link["caseId"] == case.name
        assert (owner.parent / link["file"]).resolve() == data_path
        assert link["fileSha256"] == schema["dataFile"]["Sha256"]
        data_links += 1
        return complete_data
    return {key: expand(child, owner) for key, child in value.items()}

complete_data = expand(data, data_path)
assert complete_data["Records"] == records
for path in sorted(case.glob("*.json")):
    if path.name.startswith("native-") or path.name in ("data-admission.json", "instance-admission.json"):
        if path.name != "native-evidence-schema.json":
            expand(json.loads(path.read_bytes()), path)

def ordered_equal(left, right):
    assert type(left) is type(right)
    if isinstance(left, dict):
        assert list(left) == list(right)
        for key in left:
            ordered_equal(left[key], right[key])
    elif isinstance(left, list):
        assert len(left) == len(right)
        for a, b in zip(left, right):
            ordered_equal(a, b)
    else:
        assert left == right

archived_match = None
if args.archived_case:
    archived = json.loads((args.archived_case / "data-admission.json").read_bytes())
    ordered_equal(complete_data, archived["Data"])
    archived_match = True

print(json.dumps({"case": str(case), "complete_records": len(records), "record_links": record_links,
                  "data_links": data_links, "records_file": schema["recordsFile"],
                  "data_file": schema["dataFile"], "all_record_standalone_hashes_equal": True,
                  "archived_data_all_fields_order_null_bitstrings_equal": archived_match,
                  "expanded_files_written": 0,
                  "scope": "Read-only reconstruction audit; runtime PASS is separately bound to native TRX"}, indent=2))
