"""Read exact attributed development test receipts through the existing proof inspector."""
import hashlib
import json
from pathlib import Path


def read_hashed(reference):
    if not isinstance(reference, dict) or set(reference) != {'path', 'sha256'}:
        raise ValueError('test receipt requires an actual path and SHA-256')
    path = Path(reference['path']).resolve()
    try:
        raw = path.read_bytes()
    except OSError as error:
        raise ValueError('test receipt is missing or unreadable: ' + str(path)) from error
    if hashlib.sha256(raw).hexdigest() != reference['sha256']:
        raise ValueError('test receipt hash mismatch: ' + str(path))
    return path, json.loads(raw.decode('utf-8-sig'))


def verify_receipts(delivery):
    from workboard.development import inspect_development
    from workboard.model import git
    receipts = delivery['test_receipts']
    if not isinstance(receipts, list) or not receipts:
        raise ValueError('independent test receipts are required')
    identities = ('production_head', 'test_head', 'head', 'producer', 'production_session',
                  'tester', 'test_session')
    for reference in receipts:
        _, envelope = read_hashed(reference)
        if envelope.get('schema') != 1 or any(envelope.get(k) != delivery[k] for k in identities):
            raise ValueError('test receipt attribution or fixed commit identity differs')
        path, probe = read_hashed(envelope.get('probe'))
        if probe.get('head') != delivery['head'] or probe.get('kind') != 'development_test':
            raise ValueError('test probe did not run on the exact combination')
        root = Path(probe.get('root', '')).resolve()
        if git(root, 'rev-parse', 'HEAD') != delivery['head']:
            raise ValueError('test checkout moved from the fixed combination')
        status = inspect_development(root, path)
        if not status['current'] or not status['passed'] or status['kind'] != 'test':
            raise ValueError('independent test proof is failed, stale, empty, skipped, or altered: '
                             + ', '.join(status['reasons']))
    return len(receipts)
