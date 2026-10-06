"""Attach separately committed tester evidence without moving or rewriting the tested checkout."""
from pathlib import PurePosixPath


def evidence_paths(root, task, delivery):
    from ao_delivery import exact
    from workboard.development import CONFIG_NAMES
    from workboard.integration import changed_paths
    from workboard.model import contains, git
    if 'evidence_head' not in delivery:
        return []
    head = delivery['evidence_head']
    exact(root, head)
    git(root, 'merge-base', '--is-ancestor', delivery['head'], head)
    paths = changed_paths(root, delivery['head'], head)
    scope = 'docs/requests/' + task['id'] + '/testing/'
    if not paths:
        raise ValueError('separate evidence commit has no evidence changes')
    for path in paths:
        name = PurePosixPath(path)
        if (not contains(scope, path) or name.suffix.casefold() not in ('.md', '.json')
                or name.name.casefold() in CONFIG_NAMES
                or not any(contains(s, path) for s in task['write'])):
            raise ValueError('evidence commit changes source, configuration or another role: ' + path)
        if task.get('work_kind') == 'reference':
            from ao_reference import owns
            if not owns(task, 'tester', path):
                raise ValueError('evidence commit is outside the enrolled reference tester role: ' + path)
    return paths
