"""Resume-only source-owner additions; never rewrite a prior launch or relax normal dependency gates."""
import json

from .dependencies import affected_change, last_repair, snapshot
from .model import contains, git, safe_path
from .resume_contracts import CONTRACT_CHANGED, _identity


def _prefix(before, after):
    return (isinstance(before, list) and isinstance(after, list)
            and _identity(before) == _identity(after[:len(before)]))


def _additions(old, new):
    exempt = {"consumes", "work_kind", "depends"}
    if _identity({k: v for k, v in old.items() if k not in exempt}) != _identity(
            {k: v for k, v in new.items() if k not in exempt}):
        raise ValueError(CONTRACT_CHANGED)
    before, after = old.get("depends", []), new.get("depends", [])
    if not _prefix(before, after) or len(set(after)) != len(after):
        raise ValueError(CONTRACT_CHANGED)
    prior, current = old.get("consumes", {}), new.get("consumes", {})
    if not isinstance(prior, dict) or not isinstance(current, dict) or not set(prior) <= set(current):
        raise ValueError(CONTRACT_CHANGED)
    added = {}
    for provider, spec in current.items():
        if provider not in after or not isinstance(spec, dict) or set(spec) != {"paths", "allow_candidate"}:
            raise ValueError(CONTRACT_CHANGED)
        if type(spec["allow_candidate"]) is not bool:
            raise ValueError(CONTRACT_CHANGED)
        paths = spec["paths"]
        if (not isinstance(paths, list) or not paths or any(not isinstance(p, str) for p in paths)
                or len(set(paths)) != len(paths) or any(not safe_path(p) for p in paths)):
            raise ValueError(CONTRACT_CHANGED)
        original = prior.get(provider)
        if original is None:
            if spec["allow_candidate"]:
                raise ValueError(CONTRACT_CHANGED)
            added[provider] = paths
        else:
            if (_identity(original["allow_candidate"]) != _identity(spec["allow_candidate"])
                    or not _prefix(original["paths"], paths)):
                raise ValueError(CONTRACT_CHANGED)
            if len(paths) > len(original["paths"]):
                added[provider] = paths[len(original["paths"]):]
    if any(provider not in added for provider in after[len(before):]):
        raise ValueError(CONTRACT_CHANGED)
    return added


def dependency_source_extensions(board, request, old, new, tasks, worktree, common_base):
    """Compare added exact sources with accepted, original base, retained HEAD, new base and main."""
    if _identity(old.get("depends", [])) == _identity(new.get("depends", [])):
        # Existing consumes/work_kind migrations keep their normal repair/resolve gates.
        return {}
    additions = _additions(old, new)
    if not additions:
        return {}
    original_plan = json.loads(git(board.root, "show", request["base"] + ":docs/plan/tasks.json"))
    original_tasks = {task["id"]: task for task in original_plan["tasks"]}
    reachable, pending = set(), list(old["depends"])
    while pending:
        provider = pending.pop()
        if provider in reachable:
            continue
        if provider not in original_tasks:
            raise ValueError("resume dependency source extension has unknown original provider: " + provider)
        reachable.add(provider)
        pending.extend(original_tasks[provider]["depends"])
    records = []
    for provider, paths in additions.items():
        if provider not in reachable or provider not in tasks:
            raise ValueError("resume dependency source extension is outside original dependency closure: " + provider)
        if any(not any(contains(scope, path) for scope in owner["write"])
               for owner in (original_tasks[provider], tasks[provider]) for path in paths):
            raise ValueError("resume dependency source extension changed provider ownership: " + provider)
        accepted = board.db.execute("SELECT head,created FROM acceptances WHERE task=?", (provider,)).fetchone()
        if (not accepted or affected_change(board, provider, paths)
                or accepted["created"] <= last_repair(board, provider, paths)):
            raise ValueError("resume dependency source extension requires accepted unrepaired sources: " + provider)
        entries = snapshot(board.root, accepted["head"], paths)
        revisions = (request["base"], git(worktree, "rev-parse", "HEAD"), common_base, "HEAD")
        if any(snapshot(board.root, revision, paths) != entries for revision in revisions):
            raise ValueError("resume dependency source extension object identity differs: " + provider)
        literal = [":(literal)" + path for path in paths]
        for checkout in (board.root, worktree):
            if (git(checkout, "diff", "--name-only", "HEAD", "--", *literal)
                    or git(checkout, "ls-files", "--others", "--exclude-standard", "--", *literal)):
                raise ValueError("resume dependency source extension has dirty/untracked sources: " + provider)
        records.append({"task": provider, "kind": "accepted_artifacts", "head": accepted["head"],
                        "paths": list(paths), "entries": entries})
    return {"previous_epoch": request["claim"]["epoch"], "providers": records}
