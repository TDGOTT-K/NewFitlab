"""Record original attributed proof bytes and complete fixed Git ownership; never import a database."""
import hashlib
import json
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
OUT = Path(__file__).resolve().parent
SOURCE_BASE = "cf97c701e3f010a9d0c1eb2c99fde9bc50acc586"
SOURCE = "6e1ff663bc75b370c7f11a915f2a99dbb7b42cf7"
CODE = "a8450b0dcd8e9c254319cc2101f860bf847ef51d"
COMBO = "b5fdae373a4d00e5a590226b4c02b0038ebac067"


def git(*args):
    return subprocess.check_output(["git", "-C", str(ROOT), *args])


def save(name, value):
    path = OUT / name
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return {"path": str(path), "sha256": hashlib.sha256(path.read_bytes()).hexdigest()}


def changes(base, head):
    tokens = git("diff", "--raw", "--no-abbrev", "--no-renames", "-z", base, head).split(b"\0")
    result = []
    for i in range(0, len(tokens) - 1, 2):
        old_mode, new_mode, old_blob, new_blob, status = tokens[i].decode().lstrip(":").split()
        result.append(dict(path=tokens[i + 1].decode(), status=status, old_mode=old_mode,
                           new_mode=new_mode, old_blob=old_blob, new_blob=new_blob))
    return result


identities = dict(production_head=SOURCE, test_head=CODE, head=COMBO,
                  producer="newfitlab-3", production_session="newfitlab-3",
                  tester="newfitlab-4", test_session="newfitlab-4")
assert git("rev-parse", "HEAD").decode().strip() == COMBO
assert not git("diff", CODE, COMBO, "--", "tests", "src", "build", "api")
envelopes = []
for number, probe_id in enumerate(["51540074d9d84043a638e036ecd3e096", "d3cd3a65f898420ca47a1f58110aabff"], 1):
    path = ROOT / "artifacts/probes" / probe_id / "result.json"
    raw = path.read_bytes()
    probe = json.loads(raw)
    assert probe["head"] == COMBO and probe["passed"] and probe["execution"]["exit_code"] == 0
    assert probe["source_before"] == probe["source_after"]
    assert probe["tests"]["total"] == probe["tests"]["passed"] > 0
    assert probe["tests"]["failed"] == probe["tests"]["notExecuted"] == 0
    for name, expected in probe["artifacts"].items():
        assert hashlib.sha256((path.parent / name).read_bytes()).hexdigest() == expected
    envelopes.append(save(f"receipt-{number}.json", dict(schema=1, **identities,
        probe={"path": str(path), "sha256": hashlib.sha256(raw).hexdigest()})))
ownership = save("ownership.json", dict(source_base=SOURCE_BASE, source_head=SOURCE, test_base=SOURCE,
    test_head=CODE, head=COMBO, source_role=changes(SOURCE_BASE, SOURCE), test_role=changes(SOURCE, CODE),
    evidence_only_role=changes(CODE, COMBO)))
save("delivery.json", dict(task="T174", base=SOURCE_BASE, test_base=SOURCE, **identities,
                           test_receipts=envelopes, ownership=ownership, acceptance_evidence=False))
print(json.dumps(dict(delivery=str(OUT / "delivery.json"), test_receipts=envelopes)))
