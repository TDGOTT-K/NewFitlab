"""Mechanical exact-byte copy of the fixed external B package; no native execution or capture."""
import hashlib
import json
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[4]
HEAD = '080de430ab3d987d2c6cbe444e902235e8300cfb'
PREFIX = 'docs/requests/T900/rolling-source-preflight/B-propulsion/'
OUT = Path(__file__).resolve().parent / 'fixed-reference'
ORIGINAL = Path('D:/AI/Workspaces/OrchestratorPilot/newfitlab/state/worktrees/newfitlab/newfitlab-3')


def git(*args):
    return subprocess.check_output(['git', '-C', str(ROOT), *args])


rows = []
for record in git('ls-tree', '-r', '-z', HEAD, '--', PREFIX,
                  'docs/requests/T900/rolling-successor-B.md').split(b'\0'):
    if not record:
        continue
    header, path = record.decode('utf-8').split('\t', 1)
    mode, kind, blob = header.split()
    assert kind == 'blob'
    raw = git('show', HEAD + ':' + path)
    physical = ORIGINAL / path
    assert physical.read_bytes() == raw, 'External original bytes changed: ' + path
    destination = OUT / (path[len(PREFIX):] if path.startswith(PREFIX) else 'rolling-successor-B.md')
    destination.parent.mkdir(parents=True, exist_ok=True)
    if destination.exists():
        assert destination.read_bytes() == raw
    else:
        destination.write_bytes(raw)
    rows.append({'original_commit': HEAD, 'path': path, 'mode': mode, 'blob': blob,
                 'bytes': len(raw), 'sha256': hashlib.sha256(raw).hexdigest(),
                 'physical_original': str(physical), 'tester_copy': str(destination)})
assert len(rows) == 28
index = {'reference_head': HEAD, 'reference_base': git('rev-parse', HEAD + '^').decode().strip(),
         'reference_tree': git('rev-parse', HEAD + '^{tree}').decode().strip(),
         'scope': 'Original bounded public helper; not full-fitting, capture or acceptance.', 'files': rows}
(OUT.parent / 'reference-input-index.json').write_bytes(
    (json.dumps(index, ensure_ascii=False, indent=2) + '\n').encode('utf-8'))
print(json.dumps({'copied': len(rows), 'head': HEAD, 'all_git_physical_copy_bytes_equal': True}))
