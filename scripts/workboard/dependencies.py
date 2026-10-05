"""Construction consumes pinned artifacts; final acceptance still requires current suite evidence."""
import json

from .integration import tree_entries
from .model import contains, git, overlaps, safe_path


WORKFLOW_FIELDS = {"consumes", "work_kind"}


def validate_contracts(tasks):
    for task in tasks.values():
        if task.get("work_kind", "unknown") not in ("implementation", "reference", "tooling", "unknown"):
            raise ValueError("invalid work_kind: " + task["id"])
        for provider, spec in task.get("consumes", {}).items():
            if provider not in task["depends"] or provider not in tasks:
                raise ValueError("consumes must name a declared dependency")
            if set(spec) != {"paths", "allow_candidate"} or not isinstance(spec["allow_candidate"], bool):
                raise ValueError("consumes requires paths and allow_candidate")
            paths = spec["paths"]
            if not isinstance(paths, list) or not paths or len(paths) != len(set(paths)):
                raise ValueError("consumes requires distinct artifact/contract paths")
            if any(not safe_path(p) or not any(contains(s, p) for s in tasks[provider]["write"]) for p in paths):
                raise ValueError("consumed paths must be inside the provider's declared outputs/write scope")


def snapshot(root, revision, paths):
    entries = tree_entries(root, revision, paths)
    names = [entry.split("\t", 1)[1] for entry in entries]
    if any(not any(contains(scope, name) for name in names) for scope in paths):
        raise ValueError("consumed artifact or contract missing at " + revision)
    return entries


def matches_checkout(root, pin):
    try:
        if snapshot(root, "HEAD", pin["paths"]) != pin["entries"]:
            return False
        paths = [":(literal)" + p for p in pin["paths"]]
        return not (git(root, "diff", "--name-only", "HEAD", "--", *paths)
                    or git(root, "ls-files", "--others", "--exclude-standard", "--", *paths))
    except ValueError:
        return False


def accepted_pin(board, pin):
    row = board.db.execute("SELECT head,created FROM acceptances WHERE task=?", (pin["task"],)).fetchone()
    return bool(row and row["created"] > last_repair(board, pin["task"], pin["paths"])
                and snapshot(board.root, row["head"], pin["paths"]) == pin["entries"])


def last_repair(board, provider, paths):
    return max((r["created"] for r in board.db.execute("SELECT paths,created FROM dependency_changes")
                if any(overlaps(a, b) for a in paths for b in json.loads(r["paths"]).get(provider, []))), default=0)


def changes(board):
    return [dict(r) for r in board.db.execute("SELECT * FROM dependency_changes WHERE resolved IS NULL")]


def affected_change(board, provider, paths):
    return next((r for r in changes(board)
                 if any(overlaps(a, b) for a in paths for b in json.loads(r["paths"]).get(provider, []))), None)


def holds(board, task_id, epoch):
    return [dict(r) for r in board.db.execute("SELECT * FROM work_holds WHERE task=? AND epoch=?",
                                            (task_id, epoch))]


def resolve(board, task, accepted):
    """Pure read. Legacy cards remain strict until the coordinator declares actual consumption."""
    pins, reasons = [], []
    for provider in task["depends"]:
        spec = task.get("consumes", {}).get(provider)
        if spec is None:
            if any(provider in json.loads(c["paths"]) for c in changes(board)):
                reasons.append({"kind": "dependency_repair", "task": provider})
                continue
            if not accepted.get(provider, {}).get("current"):
                reasons.append({"kind": "dependency_evidence" if provider in accepted else "dependency_output",
                                "task": provider})
            continue
        change = affected_change(board, provider, spec["paths"])
        if change:
            reasons.append({"kind": "dependency_repair", "task": provider,
                            "change": change["id"], "reason": change["reason"]})
            continue
        prior = board.db.execute("SELECT head,created FROM acceptances WHERE task=?", (provider,)).fetchone()
        candidate = board.db.execute("SELECT * FROM candidates WHERE task=?", (provider,)).fetchone()
        choices = []
        repair = last_repair(board, provider, spec["paths"])
        if prior and prior["created"] > repair:
            choices.append(("accepted_artifacts", prior["head"], None))
        if candidate and candidate["created"] > repair and spec["allow_candidate"]:
            choices.append(("candidate", candidate["head"], candidate["id"]))
        found = None
        for kind, head, candidate_id in choices:
            try:
                pin = {"task": provider, "kind": kind, "head": head, "candidate": candidate_id,
                       "paths": spec["paths"], "entries": snapshot(board.root, head, spec["paths"])}
            except ValueError:
                continue
            if matches_checkout(board.root, pin):
                found = pin
                break
        if found:
            pins.append(found)
        else:
            reasons.append({"kind": "dependency_artifacts", "task": provider, "paths": spec["paths"],
                            "next": "integrate a reviewed checkpoint or reconcile changed consumed artifacts"})
    return {"pins": pins, "reasons": reasons, "ready": not reasons,
            "provisional": any(p["kind"] == "candidate" for p in pins)}


def states(board, tasks, accepted):
    return {key: resolve(board, task, accepted) for key, task in tasks.items()
            if task.get("consumes") and task.get("lifecycle") != "historical"}


def consumer_matches(board, pin, details, write):
    if matches_checkout(board.root, pin):
        return True
    paths = [":(literal)" + p for p in pin["paths"]]
    if (git(board.root, "diff", "--name-only", "HEAD", "--", *paths)
            or git(board.root, "ls-files", "--others", "--exclude-standard", "--", *paths)):
        return False
    base, head = details.get("base"), details.get("head")
    if not base or not head or snapshot(board.root, base, pin["paths"]) != pin["entries"]:
        return False
    from .integration import changed_paths
    changed = changed_paths(board.root, base, head)
    expected = {e.split("\t", 1)[1]: e for e in pin["entries"]}
    actual = {e.split("\t", 1)[1]: e for e in tree_entries(board.root, "HEAD", pin["paths"])}
    differences = [p for p in set(expected) | set(actual) if expected.get(p) != actual.get(p)]
    return bool(differences) and all(p in changed and any(contains(s, p) for s in write) for p in differences)


def require_closed(board, details, write=()):
    """No second speculative layer, and no final acceptance atop an unaccepted candidate."""
    for pin in details.get("dependency_pins", []):
        if affected_change(board, pin["task"], pin["paths"]):
            raise ValueError("dependency repair still open: " + pin["task"])
        if not consumer_matches(board, pin, details, write) or not accepted_pin(board, pin):
            raise ValueError("dependency must be accepted with the consumed artifacts: " + pin["task"])


def require_declared_closed(board, task, details):
    require_closed(board, details, task["write"])
    pinned = {p["task"] for p in details.get("dependency_pins", [])}
    for provider in task["depends"]:
        if provider not in pinned and any(provider in json.loads(c["paths"]) for c in changes(board)):
            raise ValueError("dependency repair still open: " + provider)
        if provider not in pinned:
            from .model import load_plan
            if (board.root / "docs/plan/tasks.json").is_file():
                plan, tasks = load_plan(board.root)
                if not board.claim_acceptances(plan, tasks, task["id"]).get(provider, {}).get("current"):
                    raise ValueError("legacy dependency evidence is stale: " + provider)
            elif not board.db.execute("SELECT 1 FROM acceptances WHERE task=?", (provider,)).fetchone():
                raise ValueError("unbound dependency has not been accepted: " + provider)


def require_unheld(board, task_id, epoch):
    if holds(board, task_id, epoch):
        raise ValueError("dependency changed; stop, reconcile the retained checkout, then recover/resume")


def same_product_contract(old, new):
    return ({k: v for k, v in old.items() if k not in WORKFLOW_FIELDS}
            == {k: v for k, v in new.items() if k not in WORKFLOW_FIELDS})
