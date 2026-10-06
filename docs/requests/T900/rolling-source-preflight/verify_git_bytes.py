"""Compare every committed or staged own artifact with original disk bytes, without changing files."""
import hashlib
import json
import subprocess
import sys
from pathlib import Path

OWN = Path(__file__).resolve().parent
ROOT = OWN.parents[3]
PREFIX = OWN.relative_to(ROOT).as_posix() + "/"
REF = sys.argv[1] if len(sys.argv) > 1 else "HEAD"


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT)


if REF == "--staged":
    records = git("ls-files", "--stage", "-z", "--", PREFIX).split(b"\0")
else:
    records = git("ls-tree", "-r", "-z", REF, "--", PREFIX).split(b"\0")
mapping = []
for record in records:
    if not record:
        continue
    metadata, raw_path = record.split(b"\t", 1)
    parts = metadata.decode().split()
    mode, blob = parts[0], parts[1] if REF == "--staged" else parts[2]
    path = raw_path.decode("utf-8")
    original = (ROOT / path).read_bytes()
    committed = git("cat-file", "blob", blob)
    assert original == committed, path
    mapping.append({"path": path, "mode": mode, "blob": blob, "bytes": len(original),
                    "sha256": hashlib.sha256(committed).hexdigest()})
index = json.loads((OWN / "delivery-index.json").read_bytes())
for entry in index:
    original = (OWN / entry["path"]).read_bytes()
    assert hashlib.sha256(original).hexdigest() == entry["sha256"], entry["path"]
disk_paths = {path.relative_to(ROOT).as_posix() for path in OWN.rglob("*") if path.is_file()}
assert disk_paths == {record["path"] for record in mapping}
print(json.dumps({"ref": REF, "files": len(mapping), "all_git_blobs_equal_original_disk_bytes": True,
                  "mapping": mapping}, ensure_ascii=True))
