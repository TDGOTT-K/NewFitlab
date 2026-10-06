"""Fix only own evidence objects on a separate ref; preserve original HEAD/index/dirty source notes."""
import json
import os
import subprocess
import uuid
from pathlib import Path

from inputs import OWN, ROOT, PIN, RAW_PIN, TEMPLATE, save, sha


def git(*args, input_bytes=None, environment=None):
    return subprocess.check_output(["git", *args], cwd=ROOT, input=input_bytes, env=environment)


head = git("rev-parse", "HEAD").decode().strip()
assert head == "0cb7c8694cbf6144abeaf984d86b8b269d02c574"
proposal = ROOT / "docs/requests/T900/T179-contract-proposal.md"
run = Path(json.loads((OWN / "current-run.json").read_bytes())["run"])
audit = json.loads((OWN / "audit.json").read_bytes())
assert audit["passed"]
probe = json.loads((run / "original-receipts/probe/result.json").read_bytes())
save(OWN / "delivery.json", {"schema": 1, "role": "T900 bounded reference investigation",
     "result": "NATURAL PUBLIC FEASIBILITY PASS; NOT SOURCE APPROVAL OR PRODUCT ACCEPTANCE",
     "actual_execution_head": head, "fixture_pin": PIN, "raw_pin": RAW_PIN, "template_pin": TEMPLATE,
     "run": str(run), "actual_probe": audit["probe_result"], "probe_seconds": probe["execution"]["seconds"],
     "probe_sha256": sha((run / "original-receipts/probe/result.json").read_bytes()),
     "derived_manifest_sha256": audit["derived_manifest_sha256"], "original_files": 31,
     "original_occurrences": audit["original_occurrences"], "unchanged_supplement_rows": 8,
     "actual_native_map": {"files": audit["native_source_files"], "digest": audit["native_source_digest"]},
     "protected_t176_note_sha256": probe["source_before"]["dirty_composition_sha256"],
     "stopped_t177_head": probe["source_before"]["stopped_head"],
     "source_writes": "NONE; T177 REMAINS STOPPED", "acceptance_evidence": False,
     "proposal": proposal.relative_to(ROOT).as_posix(), "proposal_sha256": sha(proposal.read_bytes()),
     "future_shared_provider": {"task": "T178", "code": "34e412ef1cac74bbd6c47b1b3e1eaf16d594aeb1",
                                "allow_candidate": True, "activation": "NOT ASSIGNED"},
     "evidence_commit_rule": "Own snapshot on separate ref; actual execution was original HEAD plus own observer",
     "ownership_index_rule": "Index covers every other own file; index self is bound by full Git tree and delivery SHA"})
index_path = Path(git("rev-parse", "--git-path", "index").decode().strip())
if not index_path.is_absolute():
    index_path = ROOT / index_path
index_before = index_path.read_bytes()
note = ROOT / "docs/requests/T176/production/composition.json"
note_before = note.read_bytes()
own_files = sorted(p for p in OWN.rglob("*") if p.is_file()) + [proposal]
assert not any("__pycache__" in p.parts for p in own_files)
ownership = []
for path in sorted(own_files):
    raw = path.read_bytes()
    blob = git("hash-object", "-w", "--stdin", input_bytes=raw).decode().strip()
    ownership.append({"path": path.relative_to(ROOT).as_posix(), "mode": "100644", "blob": blob,
                      "bytes": len(raw), "sha256": sha(raw)})
save(OWN / "ownership-index.json", {"scope": [OWN.relative_to(ROOT).as_posix() + "/",
     proposal.relative_to(ROOT).as_posix()], "files": ownership,
     "self": {"path": (OWN / "ownership-index.json").relative_to(ROOT).as_posix(),
              "mode": "100644", "hash_binding": "Final evidence commit Git blob plus separately delivered SHA256"},
     "bytes_policy": "Original bytes; raw hash-object/update-index bypasses text conversion without config edits"})
index_raw = (OWN / "ownership-index.json").read_bytes()
index_blob = git("hash-object", "-w", "--stdin", input_bytes=index_raw).decode().strip()
ownership.append({"path": (OWN / "ownership-index.json").relative_to(ROOT).as_posix(),
                  "mode": "100644", "blob": index_blob, "bytes": len(index_raw), "sha256": sha(index_raw)})
temporary_index = index_path.parent / ("index-C-cloaking-" + uuid.uuid4().hex)
environment = {**os.environ, "GIT_INDEX_FILE": str(temporary_index)}
git("read-tree", head, environment=environment)
records = b"".join((e["mode"] + " blob " + e["blob"] + "\t" + e["path"] + "\0").encode()
                   for e in ownership)
git("update-index", "-z", "--index-info", input_bytes=records, environment=environment)
tree = git("write-tree", environment=environment).decode().strip()
commit = git("commit-tree", tree, "-p", head,
             input_bytes=b"T900: preserve natural cloaking public feasibility and T179 proposal\n").decode().strip()
for entry in ownership:
    assert git("cat-file", "blob", entry["blob"]) == (ROOT / entry["path"]).read_bytes()
changed = git("diff-tree", "--no-commit-id", "--name-only", "-r", "-z", commit).split(b"\0")
assert {p.decode() for p in changed if p} == {e["path"] for e in ownership}
assert index_path.read_bytes() == index_before and note.read_bytes() == note_before
assert git("rev-parse", "HEAD").decode().strip() == head
reference = "refs/heads/ao/newfitlab-5/c-cloaking-evidence"
git("update-ref", reference, commit, "0" * 40)
print(json.dumps({"evidence_commit": commit, "base": head, "tree": tree, "ref": reference,
                  "files": len(ownership), "all_mode_blob_bytes_verified": True,
                  "ownership_index_sha256": sha(index_raw), "ownership_index_blob": index_blob,
                  "original_head_index_note_unchanged": True, "temporary_git_index_preserved": str(temporary_index)}))
