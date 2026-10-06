"""Read one archived case; measure lossless logical projection without native/store execution or large writes."""
import argparse
import hashlib
import json
from pathlib import Path

parser = argparse.ArgumentParser()
parser.add_argument("case")
args = parser.parse_args()
case = Path(args.case)

def encoded(value):
    return json.dumps(value, ensure_ascii=True, indent=2, separators=(",", ": ")).encode("utf-8")

source = json.loads((case / "data-admission.json").read_bytes())
data = source["Data"]
records = data["Records"]
positions = {(record["Table"], record["Id"]): index for index, record in enumerate(records)}
assert len(positions) == len(records)
record_digests = [hashlib.sha256(encoded(record)).hexdigest() for record in records]
records_bytes = encoded(records)
records_sha = hashlib.sha256(records_bytes).hexdigest()
record_fields = set(records[0])
references = 0

def project(value):
    global references
    if isinstance(value, dict):
        if set(value) == record_fields and "Table" in value and "Sources" in value:
            index = positions[(value["Table"], value["Id"])]
            assert value == records[index]
            references += 1
            return {"$t191Record": {"caseId": case.name, "file": "native-records.json",
                    "fileSha256": records_sha, "index": index, "pointer": "/" + str(index),
                    "table": value["Table"], "id": value["Id"], "recordSha256": record_digests[index]}}
        return {key: project(child) for key, child in value.items()}
    if isinstance(value, list):
        return [project(child) for child in value]
    return value

def expand(value):
    if isinstance(value, dict):
        if set(value) == {"$t191Record"}:
            link = value["$t191Record"]
            index = link["index"]
            assert link["caseId"] == case.name and link["fileSha256"] == records_sha
            assert link["pointer"] == "/" + str(index)
            record = records[index]
            assert (link["table"], link["id"]) == (record["Table"], record["Id"])
            assert link["recordSha256"] == record_digests[index]
            return record
        return {key: expand(child) for key, child in value.items()}
    if isinstance(value, list):
        return [expand(child) for child in value]
    return value

projected = project(data)
restored = expand(projected)
assert encoded(restored) == encoded(data)
projected_bytes = len(encoded(projected))
print(json.dumps({"case": str(case), "records": len(records), "record_links": references,
                  "canonical_records_bytes": len(records_bytes), "projected_data_bytes": projected_bytes,
                  "canonical_total_bytes": len(records_bytes) + projected_bytes,
                  "source_data_admission_bytes": (case / "data-admission.json").stat().st_size,
                  "unchanged_other_file_bytes": sum(p.stat().st_size for p in case.rglob("*")
                      if p.is_file() and p.name not in {"data-admission.json", "instance-admission.json",
                                                      "native-application.json"}),
                  "logical_restore_equal": True,
                  "limit": "Python logical measurement, not C# runtime proof or original-byte SHA evidence."}, indent=2))
