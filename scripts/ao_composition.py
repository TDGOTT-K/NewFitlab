"""Supervisor-enrolled fixed compositions retain read-only providers and separate role bases."""
from workboard.integration import changed_paths, tree_entries
from workboard.model import contains, git, safe_path


def enrollment(task, delivery):
    value = task.get('ao_composition')
    keys = {'identity', 'original_test', 'inherited_inputs', 'dependency_bases'}
    if not isinstance(value, dict) or set(value) != keys or task.get('coordination') != 'ao':
        raise ValueError('composition requires explicit supervisor enrollment')
    names = {'base', 'production_head', 'test_base', 'test_head', 'head', 'evidence_head',
             'producer', 'tester', 'production_session', 'test_session'}
    if (set(value['identity']) != names
            or any(delivery.get(k) != v for k, v in value['identity'].items())):
        raise ValueError('composition differs from supervisor-enrolled fixed identities')
    if set(value['original_test']) != {'base', 'head'}:
        raise ValueError('composition requires the original independent test delta')
    inputs = value['inherited_inputs']
    if (not isinstance(inputs, list) or not inputs
            or any(set(i) != {'task', 'base', 'head'} or i['task'] not in task['depends'] for i in inputs)
            or len({i['task'] for i in inputs}) != len(inputs)
            or not set(value['dependency_bases']).issubset(task['depends'])):
        raise ValueError('composition must name distinct actual providers and consumption bases')
    return value


def owns(task, role, path):
    roles = task.get('ao_roles')
    if not isinstance(roles, dict) or set(roles) != {'producer', 'tester'}:
        raise ValueError('composition requires explicit separate task-local role scopes')
    for scopes in roles.values():
        if (not isinstance(scopes, list) or not scopes
                or any(not safe_path(s) or not any(contains(w, s.rstrip('/')) for w in task['write'])
                       for s in scopes)):
            raise ValueError('AO role scopes are outside the task write domain')
    return any(contains(s, path) for s in roles[role])


def inputs(root, task, delivery):
    from ao_delivery import exact, role_paths
    policy = enrollment(task, delivery)
    original = policy['original_test']
    for pair in [original, *policy['inherited_inputs']]:
        exact(root, pair['base'])
        exact(root, pair['head'])
        git(root, 'merge-base', '--is-ancestor', pair['base'], pair['head'])
    for anchor in policy['dependency_bases'].values():
        exact(root, anchor)
    old_tests = role_paths(root, original['base'], original['head'], task, 'tester')
    fresh_tests = role_paths(root, delivery['test_base'], delivery['test_head'], task, 'tester')
    unchanged = sorted(set(old_tests) - set(fresh_tests))
    if unchanged and tree_entries(root, delivery['head'], unchanged) != tree_entries(root, original['head'], unchanged):
        raise ValueError('composition changes inherited own tests outside the new tester delta')
    inherited = []
    used = set()
    for provider in policy['inherited_inputs']:
        paths = changed_paths(root, provider['base'], provider['head'])
        if not paths or used.intersection(paths):
            raise ValueError('composition inherited roles are empty or overlap')
        if any(owns(task, r, p) for p in paths for r in ('producer', 'tester')):
            raise ValueError('read-only inherited inputs overlap an active role')
        expected = tree_entries(root, provider['head'], paths)
        for head in (delivery['head'], delivery.get('evidence_head', delivery['head'])):
            if tree_entries(root, head, paths) != expected:
                raise ValueError('composition changes read-only inherited modes/blobs/deletions')
        used.update(paths)
        inherited.append({**provider, 'paths': paths})
    return sorted(set(old_tests) | set(fresh_tests)), inherited


def readonly_paths(root, task, details):
    if 'ao_composition' not in task:
        if details.get('inherited_inputs'):
            raise ValueError('read-only composition inputs lack supervisor enrollment')
        return set()
    origin = details.get('ao_submission', {})
    if (details.get('head') != origin.get('evidence_head', origin.get('head'))
            or details.get('base') != origin.get('base')):
        raise ValueError('composition review has different artifact/base identities')
    _, actual = inputs(root, task, origin)
    recorded = [{k: item[k] for k in ('task', 'base', 'head', 'paths')}
                for item in details.get('inherited_inputs', [])]
    if recorded != actual:
        raise ValueError('composition read-only input records differ from fixed Git deltas')
    return {path for item in actual for path in item['paths']}


def consumed_at(task, details, pin, *, inherited=False):
    expected = details['base']
    if 'ao_composition' in task:
        policy = enrollment(task, details.get('ao_submission', {}))
        if inherited:
            expected = next(i['head'] for i in policy['inherited_inputs'] if i['task'] == pin['task'])
        else:
            expected = policy['dependency_bases'].get(pin['task'], expected)
    if pin.get('consumed_at', details['base']) != expected:
        raise ValueError('dependency consumption base differs from enrolled actual composition')
    return expected


def pin_inputs(board, task, details):
    from ao_delivery import dependency_pin
    for item in details['inherited_inputs']:
        paths = item['paths']
        spec = {'paths': paths, 'allow_candidate': task['consumes'][item['task']]['allow_candidate']}
        pin = dependency_pin(board, item['task'], spec, item['head'])
        pin['consumed_at'] = item['head']
        item['pin'] = pin
