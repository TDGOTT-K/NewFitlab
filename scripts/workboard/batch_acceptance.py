"""Atomic final acceptance for reviewed, exactly integrated dependent task combinations."""
import json
import uuid

from .dependencies import accepted_pin, affected_change, snapshot, require_unheld
from .evidence import catalog
from .integration import changed_paths, verify_integration
from .model import git


def accept_batch(board, plan, tasks, members, reviewer, reason):
    single_ao = (len(members) == 1
                 and tasks.get(next(iter(members)), {}).get("coordination") == "ao")
    if (not members or (len(members) < 2 and not single_ao)
            or any(key not in tasks for key in members) or not reason.strip()):
        raise ValueError("final batch needs two distinct declared tasks and a review reason")
    head = git(board.root, "rev-parse", "HEAD")
    with board.transaction():
        claims = board.claims()
        details, mappings, changes = {}, {}, {}
        git(board.root, "diff", "--quiet", "HEAD")
        for key, integrated in members.items():
            task, row = tasks[key], claims.get(key)
            if task.get("gate") or task.get("kind") != "execution":
                raise ValueError("gated or nonexecution task cannot enter final batch: " + key)
            if not row or row["state"] != "submitted" or row["owner"] == reviewer:
                raise ValueError("final batch needs submitted work and separate reviewers: " + key)
            require_unheld(board, key, row["epoch"])
            value = json.loads(row["details"])
            ao = value.get("ao_submission", {})
            if reviewer in (ao.get("producer"), ao.get("tester")):
                raise ValueError("AO acceptance requires a reviewer separate from production and testing")
            if (set(task.get("consumes", {})) != set(task["depends"])
                    or {p["task"] for p in value.get("dependency_pins", [])} != set(task["depends"])
                    or len(value.get("dependency_pins", [])) != len(task["depends"])):
                raise ValueError("final batch requires every actual dependency pin: " + key)
            if any(not (board.root / path).is_file() for path in task.get("outputs", [])):
                raise ValueError("required task output missing from final batch: " + key)
            mappings[key] = verify_integration(board.root, task, value, integrated)
            changes[key] = set(changed_paths(board.root, value["base"], value["head"]))
            details[key] = value
        reconciled = {}
        for key in members:
            reconciled[key] = _closed(board, tasks, key, details, mappings, changes)
        evidence = catalog(board.root, plan["suites"])
        selected = {}
        for key in members:
            suites = tasks[key]["suites"]
            if any(not any(e["current"] and e["suite"] == suite for e in evidence) for suite in suites):
                raise ValueError("required evidence is missing, failed, or stale: " + key)
            selected[key] = [e["id"] for e in evidence if e["current"] and e["suite"] in suites]
        if git(board.root, "rev-parse", "HEAD") != head:
            raise ValueError("main changed during final batch review")
        git(board.root, "diff", "--quiet", "HEAD")
        batch = {"id": uuid.uuid4().hex, "head": head, "mappings": mappings,
                 "evidence": selected, "reviewer": reviewer, "reason": reason}
        stamps = {key: board.input_stamp(tasks[key]) for key in members}
        for key in members:
            value = details[key]
            value["integration"] = mappings[key]
            value["acceptance_batch"] = {**batch, "reconciled_dependencies": reconciled[key]}
            board.record_acceptance(tasks[key], reviewer, selected[key], value)
        ids = {run for runs in selected.values() for run in runs}
        final = catalog(board.root, plan["suites"], result_ids=ids)
        if any(not any(e["id"] == run and e["current"] for e in final) for run in ids):
            raise ValueError("selected evidence changed during final batch acceptance")
        if git(board.root, "rev-parse", "HEAD") != head:
            raise ValueError("main changed during final batch acceptance")
        git(board.root, "diff", "--quiet", "HEAD")
        if any(board.input_stamp(tasks[key]) != stamps[key] for key in members):
            raise ValueError("task inputs changed during final batch acceptance")
        return {"accepted": list(members), **batch, "reconciled_dependencies": reconciled}


def _closed(board, tasks, consumer, details, mappings, changes):
    result = []
    value = details[consumer]
    from ao_composition import consumed_at
    pins = [(p, False) for p in value["dependency_pins"]]
    pins.extend((item['pin'], True) for item in value.get('inherited_inputs', []))
    for pin, inherited in pins:
        provider, paths, expected = pin["task"], pin["paths"], pin["entries"]
        if affected_change(board, provider, paths):
            raise ValueError("dependency repair still open: " + provider)
        if (snapshot(board.root, pin["head"], paths) != expected
                or snapshot(board.root, consumed_at(tasks[consumer], value, pin,
                                                   inherited=inherited), paths) != expected):
            raise ValueError("original dependency pin or consumer base differs: " + provider)
        literal = [":(literal)" + path for path in paths]
        if git(board.root, "ls-files", "--others", "--exclude-standard", "--", *literal):
            raise ValueError("untracked consumed input in final batch: " + provider)
        actual = snapshot(board.root, "HEAD", paths)
        if not accepted_pin(board, pin):
            if (provider not in mappings
                    or snapshot(board.root, details[provider]["head"], paths) != expected
                    or snapshot(board.root, mappings[provider]["integrated_head"], paths) != expected
                    or actual != expected):
                raise ValueError("dependency must be accepted or close unchanged in this final batch: " + provider)
            continue
        before = {entry.partition("\t")[2]: entry for entry in expected}
        after = {entry.partition("\t")[2]: entry for entry in actual}
        different = sorted(path for path in before.keys() | after.keys() if before.get(path) != after.get(path))
        owners = {}
        for path in different:
            owners[path] = [key for key, changed in changes.items()
                            if path in changed and (key == consumer or _depends_on(tasks, key, consumer))]
            if not owners[path]:
                raise ValueError("consumed evolution is outside this dependent final batch: " + path)
        if different:
            result.append({"provider": provider, "original_head": pin["head"],
                           "original_entries": expected, "current_entries": actual, "changed_by": owners})
    return result


def _depends_on(tasks, task_id, provider):
    remaining, visited = list(tasks[task_id]["depends"]), set()
    while remaining:
        key = remaining.pop()
        if key == provider:
            return True
        if key not in visited:
            visited.add(key)
            remaining.extend(tasks[key]["depends"])
    return False
