"""Narrow, explicitly enrolled reference roles and approved historical publication checks."""
import hashlib
import json
from pathlib import Path
import re
import subprocess

from ao_receipts import read_hashed


def policy(task):
    from workboard.model import contains, safe_path
    value = task.get('ao_reference')
    keys = {'target', 'source_write', 'source_exclude', 'test_write', 'manifest_sha256',
            'approval_sha256', 'publication_sha256', 'decision', 'released_claim_sha256'}
    if not isinstance(value, dict) or set(value) != keys or task.get('work_kind') != 'reference':
        raise ValueError('reference requires an explicit supervisor enrollment policy')
    target = value['target']
    if (not isinstance(target, str) or not safe_path(target) or not target.endswith('/Approved/.bundle')
            or not any(contains(s, target) for s in task['write'])):
        raise ValueError('reference target is outside its enrolled task scope')
    for key in ('source_write', 'source_exclude', 'test_write'):
        scopes = value[key]
        if (not isinstance(scopes, list) or not scopes
                or any(not isinstance(s, str) or not safe_path(s)
                       or not any(contains(w, s.rstrip('/')) for w in task['write']) for s in scopes)):
            raise ValueError('reference roles require explicit task-local scopes')
    for key in ('manifest_sha256', 'approval_sha256', 'publication_sha256'):
        if not isinstance(value[key], str) or not re.fullmatch('[0-9a-f]{64}', value[key]):
            raise ValueError('reference publication requires exact SHA-256 identities')
    prior = value['released_claim_sha256']
    if prior is not None and (not isinstance(prior, str) or not re.fullmatch('[0-9a-f]{64}', prior)):
        raise ValueError('released claim requires an exact supervisor-pinned digest')
    if type(value['decision']) is not int or value['decision'] < 1:
        raise ValueError('reference requires an actual approval decision')
    return value


def owns(task, role, path):
    from workboard.model import contains
    value = policy(task)
    scopes = value['source_write' if role == 'producer' else 'test_write']
    return (any(contains(s, path) for s in scopes)
            and (role != 'producer' or not any(contains(s, path) for s in value['source_exclude'])))


def claim_digest(row):
    return hashlib.sha256(json.dumps(dict(row), sort_keys=True, separators=(',', ':')).encode()).hexdigest()


def released_claim(task, prior):
    value = policy(task)
    if (prior['state'] != 'released' or value['released_claim_sha256'] is None
            or claim_digest(prior) != value['released_claim_sha256']):
        raise ValueError('legacy claim is not the exact supervisor-enrolled released claim')
    return dict(prior)


def verify_publication(board, task, delivery):
    from workboard import reference_bundle
    from workboard.model import git
    value = policy(task)
    target = value['target']
    decision = board.db.execute('SELECT * FROM messages WHERE seq=?', (value['decision'],)).fetchone()
    authors = {delivery[k] for k in ('producer', 'tester', 'production_session', 'test_session')}
    if (not decision or decision['task'] != task['id'] or decision['kind'] != 'decision'
            or decision['author'] in authors or value['manifest_sha256'] not in decision['body']
            or target not in decision['body']):
        raise ValueError('reference approval lacks its actual independent supervisor decision')
    for name in ('manifest', 'approval', 'publication'):
        raw = subprocess.check_output(['git', '-C', str(board.root), 'show',
                                       delivery['production_head'] + ':' + target + '/' + name + '.json'])
        if hashlib.sha256(raw).hexdigest() != value[name + '_sha256']:
            raise ValueError('reference source package differs from approved ' + name)
        if name == 'approval':
            reference_bundle._approval(json.loads(raw), value['manifest_sha256'], target)
    # Reuse the independently tested, unmoved checkout; no recapture or copied validation tree.
    _, envelope = read_hashed(delivery['test_receipts'][0])
    _, probe = read_hashed(envelope['probe'])
    root = Path(probe['root']).resolve()
    if git(root, 'rev-parse', 'HEAD') != delivery['head']:
        raise ValueError('reference validation checkout moved')
    git(root, 'diff', '--quiet', 'HEAD', '--', ':(literal)' + target)
    if git(root, 'ls-files', '--others', '--exclude-standard', '--', ':(literal)' + target):
        raise ValueError('reference validation contains untracked publication members')
    result = reference_bundle.inspect(reference_bundle._path(root, target))
    if result['manifest_sha256'] != value['manifest_sha256']:
        raise ValueError('reference validation publication identity differs')
    return {'decision': value['decision'], 'target': target, **result}
