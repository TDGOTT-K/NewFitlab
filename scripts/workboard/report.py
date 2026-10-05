"""A new session can report from this output without reading previous chat history."""
import time
from pathlib import Path

from .evidence import catalog
from .model import git, packet, read_json
from .planning import work_options
from .resources import validation_activity
from .dependencies import states


def report(root, plan, tasks, board):
    evidence = catalog(root, plan["suites"])
    accepted, claims = board.accepted(tasks, plan, evidence=evidence), board.claims()
    construction = states(board, tasks, accepted)
    ready = board.ready(plan, tasks, accepted=accepted, claims=claims, construction=construction)
    rows = []
    for task_id, task in tasks.items():
        acceptance = accepted.get(task_id)
        claim = claims.get(task_id)
        state = "planned"
        if task.get("gate"):
            state = "gated"
        elif task_id in ready:
            state = "ready"
        if claim:
            state = claim["state"]
            if state == "running" and claim["expires"] <= time.time():
                state = "expired_requires_recovery"
        if acceptance:
            state = "integrated" if acceptance["current"] else "integration_stale"
            if task["kind"] == "preparation":
                state = "prepared_verified" if acceptance["current"] else "preparation_evidence_stale"
        suites = {s: [e for e in evidence if e["suite"] == s and e["current"]] for s in task["suites"]}
        outputs_present = bool(task.get("outputs")) and all((Path(root) / p).is_file() for p in task["outputs"])
        rows.append({"id": task_id, "title": task["title"], "kind": task["kind"], "state": state,
                     "depends": task["depends"], "gate": task.get("gate"),
                     "output_files_present": outputs_present, "checks_current": all(suites.values()),
                     "verified_current": bool(acceptance and acceptance["current"]), "evidence": suites,
                     "claim": claim, "acceptance": acceptance, "packet": packet(root, task)})
    requirements = read_json(Path(root) / "docs/plan/requirements.json")
    return {"schema": 1, "head": git(root, "rev-parse", "HEAD"), "execution_enabled": plan["execution_enabled"],
            "worktree_changes": git(root, "status", "--short"), "tasks": rows, "ready": ready,
            "scope_version": requirements["scope_version"], "product_scope": requirements["capabilities"],
            "evidence": evidence, "messages": board.inbox(),
            "work_options": work_options(plan, tasks, claims, accepted, construction=construction,
                                         checkpoints=[r["task"] for r in board.db.execute(
                                             "SELECT task FROM candidates")]),
            "validation_activity": validation_activity(root),
            "next_after_authorization": board.ready({**plan, "execution_enabled": True}, tasks),
            "meaning": "verified_current=当前文件已通过限定检查；integrated=独立评审且输入未变；不是产品可用率"}


def dispatch_plan(root, plan, tasks, board, limit=4):
    # Paused dispatch cannot produce work; do not scan historical acceptance evidence just to return [].
    if not plan["execution_enabled"]:
        return []
    selected = []
    running = sum(c["state"] == "running" for c in board.claims().values())
    limit = min(limit, plan.get("max_workers", 4) - running)
    if limit <= 0:
        return []
    config_path = Path(root) / "docs/plan/coordinator.json"
    priority = read_json(config_path)["first_wave_priority"] if config_path.is_file() else []
    ready = board.ready(plan, tasks)
    ready.sort(key=lambda task_id: priority.index(task_id) if task_id in priority else len(priority))
    for task_id in ready:
        task = tasks[task_id]
        if task["kind"] != "execution":
            continue
        from .model import overlaps
        if any(overlaps(a, b) for old in selected for a in tasks[old]["write"] for b in task["write"]):
            continue
        selected.append(task_id)
        if len(selected) == limit:
            break
    return [{"task": task_id, "card": tasks[task_id]["card"], "base": git(root, "rev-parse", "HEAD"),
             "branch": "codex/" + task_id.lower(), "packet": packet(root, tasks[task_id]),
             "prompt": "按 AGENTS.md 和 " + tasks[task_id]["card"] +
                       " 执行。先认领，限定阅读和修改范围；问题写 board，勿要求用户中转。"}
            for task_id in selected]
