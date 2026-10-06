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
    if 'ao_roles' in task:
        from ao_composition import owns
        allowed = lambda p: owns(task, role, p)
    elif task.get('work_kind') == 'reference':
        from ao_reference import owns
        allowed = lambda p: owns(task, role, p)
    else:
        prefixes = ('src/', 'docs/specs/') if role == 'producer' else (
            'tests/', 'docs/requests/' + task['id'] + '/')
        allowed = lambda p: p.startswith(prefixes)
    outside = [p for p in paths if not allowed(p) or not any(contains(s, p) for s in task['write'])]
    if outside:
        raise ValueError(role + ' delivery changes protected paths: ' + ', '.join(outside))
    return paths


def dependency_pin(board, provider, spec, base):
    from workboard.dependencies import accepted_pin, affected_change, require_unheld, snapshot
    if affected_change(board, provider, spec['paths']):
        raise ValueError('consumed dependency is under repair: ' + provider)
    entries = snapshot(board.root, base, spec['paths'])
    accepted = board.db.execute('SELECT head FROM acceptances WHERE task=?', (provider,)).fetchone()
    pin = {'task': provider, 'kind': 'accepted_artifacts', 'head': accepted['head'] if accepted else base,
           'candidate': None, 'paths': spec['paths'], 'entries': entries}
    if accepted and accepted_pin(board, pin):
        return pin
    row = board.claims().get(provider)
    if spec.get('allow_candidate') is not True or row is None or row['state'] != 'submitted':
        raise ValueError('consumed dependency is unaccepted and has no allowed AO submission: ' + provider)
    value = json.loads(row['details'])
    origin = value.get('ao_submission', {})
    if (origin.get('schema') != 1 or origin.get('task') != provider
            or origin.get('evidence_head', origin.get('head')) != value.get('head')
            or origin.get('producer') != row['owner']):
        raise ValueError('consumed dependency has no valid AO submission identity: ' + provider)
    require_unheld(board, provider, row['epoch'])
    head = exact(board.root, value['head'])
    if snapshot(board.root, head, spec['paths']) != entries:
        raise ValueError('consumer base differs from the fixed AO provider artifacts: ' + provider)
    source = {key: origin[key] for key in ('production_head', 'test_head', 'production_session', 'test_session')}
    if 'evidence_head' in origin:
        source['tested_head'] = origin['head']
    source.update(coordination='ao', owner=row['owner'], epoch=row['epoch'], head=head)
    return {**pin, 'kind': 'candidate', 'head': head,
            'candidate': 'ao:' + provider + ':' + str(row['epoch']) + ':' + head, 'source': source}


def ingest(board, task, delivery):
    from workboard.integration import changed_paths, review_packet, tree_entries
    from workboard.dependencies import require_unheld
    from workboard.model import git
    if (task.get('coordination') != 'ao' or task.get('kind') != 'execution'
            or task.get('lifecycle') == 'historical' or task.get('gate')):
        raise ValueError('AO bridge only imports explicitly enrolled open execution tasks')
    keys = {'task', 'base', 'production_head', 'test_base', 'test_head', 'head',
            'producer', 'tester', 'production_session', 'test_session', 'test_receipts'}
    if set(delivery) not in (keys, keys | {'evidence_head'}) or delivery['task'] != task['id']:
        raise ValueError('delivery manifest has missing or unexpected identity fields')
    for name in ('producer', 'tester', 'production_session', 'test_session'):
        if not isinstance(delivery[name], str) or not delivery[name].strip():
            raise ValueError('AO role/session identity is required')
    if delivery['producer'] == delivery['tester'] or delivery['production_session'] == delivery['test_session']:
        raise ValueError('AO production and testing require separate identities and sessions')
    for name in ('base', 'production_head', 'test_base', 'test_head', 'head'):
        exact(board.root, delivery[name])
    from ao_evidence import evidence_paths
    evidence = evidence_paths(board.root, task, delivery)
    artifact_head = delivery.get('evidence_head', delivery['head'])
    production = role_paths(board.root, delivery['base'], delivery['production_head'], task, 'producer')
    tests = role_paths(board.root, delivery['test_base'], delivery['test_head'], task, 'tester')
    inherited = []
    if 'ao_composition' in task:
        from ao_composition import inputs
        tests, inherited = inputs(board.root, task, delivery)
    prelude = []
    if task.get('work_kind') == 'reference' and delivery['head'] != delivery['test_head']:
        prelude = evidence_paths(board.root, task, {'head': delivery['test_head'],
                                                  'evidence_head': delivery['head']})
    if set(production) & set(tests):
        raise ValueError('AO role changes overlap')
    if task.get('work_kind') == 'reference' and delivery['test_base'] != delivery['production_head']:
        raise ValueError('independent reference tests must start at the fixed source package')
    git(board.root, 'merge-base', '--is-ancestor', delivery['base'], delivery['test_base'])
    git(board.root, 'merge-base', '--is-ancestor', delivery['base'], delivery['head'])
    fresh_tests = role_paths(board.root, delivery['test_base'], delivery['test_head'], task, 'tester')
    for expected, paths in ((delivery['production_head'], production),
                            (delivery['test_head'], sorted(set(fresh_tests) - set(prelude)))):
        if tree_entries(board.root, delivery['head'], paths) != tree_entries(board.root, expected, paths):
            raise ValueError('combined commit differs from the delivered role artifacts')
    details = {'base': delivery['base'], 'head': artifact_head,
               'ao_submission': {'schema': 1, **delivery}, 'dependency_pins': []}
    if inherited:
        details['inherited_inputs'] = inherited
    if evidence or prelude:
        details['tested_head'] = delivery['head']
    if prelude:
        details['pretest_evidence'] = {'base': delivery['test_head'], 'head': delivery['head'], 'paths': prelude}
    probe = {'details': json.dumps(details), 'state': 'submitted', 'owner': delivery['producer'], 'epoch': 1}
    review = review_packet(board.root, task, probe)
    if not review['ready_for_review'] or review['outside_scope']:
        raise ValueError('combined submission is outside the task scope or empty')
    # The bounded review display is not the ownership proof, especially for sealed source bundles.
    code_paths = set(changed_paths(board.root, delivery['base'], delivery['head']))
    readonly = {p for item in inherited for p in item['paths']}
    if code_paths != set(production) | set(tests) | set(prelude) | readonly:
        raise ValueError('combined submission includes unowned changes')
    all_paths = set(changed_paths(board.root, delivery['base'], artifact_head))
    if all_paths != code_paths | set(evidence):
        raise ValueError('evidence submission loses or includes unowned changes')
    if any(not tree_entries(board.root, artifact_head, [p]) for p in task.get('outputs', [])):
        raise ValueError('combined submission lacks a required task output')
    verify_receipts(delivery)
    if task.get('work_kind') == 'reference':
        from ao_reference import verify_publication
        details['reference_publication'] = verify_publication(board, task, delivery)
    with board.transaction():
        prior = board.claims().get(task['id'])
        epoch = 1
        if prior:
            prior_details = json.loads(prior['details'])
            if (prior['state'] in ('submitted', 'accepted')
                    and prior_details.get('ao_submission') == details['ao_submission']):
                return {'task': task['id'], 'state': prior['state'], 'epoch': prior['epoch'], 'duplicate': True}
            if task.get('work_kind') != 'reference':
                raise ValueError('task already has a legacy or different delivery; explicit review/recovery required')
            from ao_reference import released_claim
            details['legacy_released_claim'] = released_claim(task, prior)
            require_unheld(board, task['id'], prior['epoch'])
            epoch = prior['epoch'] + 1
        elif (task.get('work_kind') == 'reference'
              and task['ao_reference']['released_claim_sha256'] is not None):
            raise ValueError('supervisor-enrolled released claim is missing')
        if board.db.execute('SELECT 1 FROM acceptances WHERE task=?', (task['id'],)).fetchone():
            raise ValueError('task already has an acceptance record')
        require_unheld(board, task['id'], epoch)
        for provider in task['depends']:
            spec = task.get('consumes', {}).get(provider)
            if spec is None:
                raise ValueError('AO import requires explicit consumed paths for every dependency')
            anchor = task.get('ao_composition', {}).get('dependency_bases', {}).get(provider, delivery['base'])
            pin = dependency_pin(board, provider, spec, anchor)
            if anchor != delivery['base']:
                pin['consumed_at'] = anchor
            details['dependency_pins'].append(pin)
        if inherited:
            from ao_composition import pin_inputs
            pin_inputs(board, task, details)
        stamp = time.time()
        board.db.execute('INSERT OR REPLACE INTO claims VALUES (?,?,?,?,?,?)',
                         (task['id'], delivery['producer'], epoch, 'submitted', 0,
                          json.dumps(details, ensure_ascii=False)))
        board.db.execute('INSERT INTO submission_times VALUES (?,?,?)', (task['id'], epoch, stamp))
        board.message(task['id'], delivery['producer'], 'handoff',
                      'AO fixed production/test combination: ' + delivery['head'] + '; artifacts: ' + artifact_head)
    return {'task': task['id'], 'state': 'submitted', 'epoch': epoch, 'duplicate': False,
            'head': artifact_head, 'review': review, 'dependency_count': len(details['dependency_pins'])}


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
