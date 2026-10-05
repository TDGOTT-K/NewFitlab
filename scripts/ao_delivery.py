"""AO delivery ingestion into existing acceptance tables; never dispatches or accepts work."""
import argparse
import json
from pathlib import Path
import re
import sys
import time

from ao_receipts import verify_receipts


def exact(root, value):
    from workboard.model import git
    if not isinstance(value, str) or not re.fullmatch('[0-9a-f]{40}', value):
        raise ValueError('delivery requires a full lowercase commit SHA')
    if git(root, 'rev-parse', value + '^{commit}') != value:
        raise ValueError('delivery object is not the exact commit')
    return value


def role_paths(root, base, head, task, role):
    from workboard.integration import changed_paths
    from workboard.model import contains, git
    git(root, 'merge-base', '--is-ancestor', base, head)
    paths = changed_paths(root, base, head)
    if not paths:
        raise ValueError(role + ' delivery has no changes')
    prefixes = ('src/', 'docs/specs/') if role == 'producer' else (
        'tests/', 'docs/requests/' + task['id'] + '/')
    outside = [p for p in paths if not p.startswith(prefixes)
               or not any(contains(s, p) for s in task['write'])]
    if outside:
        raise ValueError(role + ' delivery changes protected paths: ' + ', '.join(outside))
    return paths


def ingest(board, task, delivery):
    from workboard.integration import review_packet, tree_entries
    from workboard.dependencies import accepted_pin, affected_change, require_unheld, snapshot
    from workboard.model import git
    if (task.get('coordination') != 'ao' or task.get('kind') != 'execution'
            or task.get('lifecycle') == 'historical' or task.get('gate')):
        raise ValueError('AO bridge only imports explicitly enrolled open execution tasks')
    keys = {'task', 'base', 'production_head', 'test_base', 'test_head', 'head',
            'producer', 'tester', 'production_session', 'test_session', 'test_receipts'}
    if set(delivery) != keys or delivery['task'] != task['id']:
        raise ValueError('delivery manifest has missing or unexpected identity fields')
    for name in ('producer', 'tester', 'production_session', 'test_session'):
        if not isinstance(delivery[name], str) or not delivery[name].strip():
            raise ValueError('AO role/session identity is required')
    if delivery['producer'] == delivery['tester'] or delivery['production_session'] == delivery['test_session']:
        raise ValueError('AO production and testing require separate identities and sessions')
    for name in ('base', 'production_head', 'test_base', 'test_head', 'head'):
        exact(board.root, delivery[name])
    production = role_paths(board.root, delivery['base'], delivery['production_head'], task, 'producer')
    tests = role_paths(board.root, delivery['test_base'], delivery['test_head'], task, 'tester')
    git(board.root, 'merge-base', '--is-ancestor', delivery['base'], delivery['test_base'])
    git(board.root, 'merge-base', '--is-ancestor', delivery['base'], delivery['head'])
    for expected, paths in ((delivery['production_head'], production), (delivery['test_head'], tests)):
        if tree_entries(board.root, delivery['head'], paths) != tree_entries(board.root, expected, paths):
            raise ValueError('combined commit differs from the delivered role artifacts')
    details = {'base': delivery['base'], 'head': delivery['head'],
               'ao_submission': {'schema': 1, **delivery}, 'dependency_pins': []}
    probe = {'details': json.dumps(details), 'state': 'submitted', 'owner': delivery['producer'], 'epoch': 1}
    review = review_packet(board.root, task, probe)
    if not review['ready_for_review'] or review['outside_scope']:
        raise ValueError('combined submission is outside the task scope or empty')
    all_paths = set(review['changed_paths'])
    if review['paths_truncated'] or all_paths != set(production) | set(tests):
        raise ValueError('combined submission includes unowned changes')
    if any(not tree_entries(board.root, delivery['head'], [p]) for p in task.get('outputs', [])):
        raise ValueError('combined submission lacks a required task output')
    verify_receipts(delivery)
    with board.transaction():
        prior = board.claims().get(task['id'])
        if prior:
            prior_details = json.loads(prior['details'])
            if (prior['state'] in ('submitted', 'accepted')
                    and prior_details.get('ao_submission') == details['ao_submission']):
                return {'task': task['id'], 'state': prior['state'], 'epoch': prior['epoch'], 'duplicate': True}
            raise ValueError('task already has a legacy or different delivery; explicit review/recovery required')
        if board.db.execute('SELECT 1 FROM acceptances WHERE task=?', (task['id'],)).fetchone():
            raise ValueError('task already has an acceptance record')
        require_unheld(board, task['id'], 1)
        for provider in task['depends']:
            spec = task.get('consumes', {}).get(provider)
            if spec is None:
                raise ValueError('AO import requires explicit consumed paths for every dependency')
            accepted = board.db.execute('SELECT head FROM acceptances WHERE task=?', (provider,)).fetchone()
            if accepted is None:
                raise ValueError('consumed dependency is unaccepted: ' + provider)
            pin = {'task': provider, 'kind': 'accepted_artifacts', 'head': accepted['head'], 'candidate': None,
                   'paths': spec['paths'], 'entries': snapshot(board.root, delivery['base'], spec['paths'])}
            if affected_change(board, provider, spec['paths']) or not accepted_pin(board, pin):
                raise ValueError('consumed dependency is unaccepted, changed, or under repair: ' + provider)
            details['dependency_pins'].append(pin)
        stamp = time.time()
        board.db.execute('INSERT INTO claims VALUES (?,?,?,?,?,?)',
                         (task['id'], delivery['producer'], 1, 'submitted', 0, json.dumps(details, ensure_ascii=False)))
        board.db.execute('INSERT INTO submission_times VALUES (?,?,?)', (task['id'], 1, stamp))
        board.message(task['id'], delivery['producer'], 'handoff',
                      'AO fixed production/test combination: ' + delivery['head'])
    return {'task': task['id'], 'state': 'submitted', 'epoch': 1, 'duplicate': False,
            'head': delivery['head'], 'review': review, 'dependency_count': len(details['dependency_pins'])}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--root', type=Path, required=True)
    parser.add_argument('--database', type=Path, required=True, help='Explicit acceptance DB; no inferred dispatch')
    parser.add_argument('--delivery', type=Path, required=True)
    args = parser.parse_args()
    sys.path.insert(0, str(args.root / 'scripts'))
    from workboard.model import load_plan, read_json
    from workboard.store import Board
    _, tasks = load_plan(args.root)
    delivery = read_json(args.delivery)
    board = Board(args.root, args.database)
    try:
        print(json.dumps(ingest(board, tasks[delivery['task']], delivery), ensure_ascii=False, indent=2))
    finally:
        board.close()


if __name__ == '__main__':
    main()
