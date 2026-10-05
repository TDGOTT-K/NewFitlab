"""Task board CLI. Preparation mode never creates, launches, or dispatches sessions."""
import argparse
import json
import sys
from pathlib import Path

from workboard.evidence import catalog, run_suite
from workboard.dispatch import launch, poll
from workboard.model import load_plan, packet, read_json
from workboard.report import dispatch_plan, report
from workboard.store import Board
from workboard.scope import check_scope
from workboard.coordinator import coordinator_packet
from workboard.integration import review_packet
from workboard.environment import prepare_environment, source_checkout
from workboard.probes import run_probe
from workboard.resources import validation_activity
from workboard import flow_cli


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[1])
    subs = parser.add_subparsers(dest="command", required=True)
    flow_cli.add_commands(subs)
    for name in ("status", "ready", "check", "dispatch-plan", "coordinator", "validation-status"):
        subs.add_parser(name)
    prepare = subs.add_parser("prepare", help="Preflight this checkout without creating a model session")
    prepare.add_argument("--project", help="New locked Probe project relative to this checkout")
    probe = subs.add_parser("probe", help="Bounded development command, not acceptance evidence")
    probe.add_argument("--timeout", type=int, default=120)
    probe.add_argument("--trx", action="store_true")
    probe.add_argument("argv", nargs=argparse.REMAINDER)
    verify = subs.add_parser("verify")
    verify.add_argument("suite")
    scope = subs.add_parser("scope")
    scope.add_argument("task")
    scope.add_argument("--base", required=True)
    for name in ("launch", "poll", "review-packet"):
        child = subs.add_parser(name)
        child.add_argument("task")
        if name == "launch":
            child.add_argument("--resume", action="store_true")
    for name in ("packet", "claim", "heartbeat", "submit", "accept", "recover", "message"):
        child = subs.add_parser(name)
        child.add_argument("task")
        if name != "packet":
            child.add_argument("--owner", required=True)
        if name in ("heartbeat", "submit"):
            child.add_argument("--epoch", type=int, required=True)
        if name == "submit":
            child.add_argument("--details", type=Path, required=True)
        if name == "recover":
            child.add_argument("--reason", required=True)
        if name == "accept":
            child.add_argument("--integrated-head")
        if name == "message":
            child.add_argument("--kind", required=True, choices=["question", "decision", "handoff", "blocker"])
            child.add_argument("--body", required=True)
    inbox = subs.add_parser("inbox")
    inbox.add_argument("--after", type=int, default=0)
    inbox.add_argument("--limit", type=int, default=50)
    batch = subs.add_parser("accept-batch", help="Atomically accept a reviewed stable dependent combination")
    batch.add_argument("--owner", required=True)
    batch.add_argument("--reason", required=True)
    batch.add_argument("--member", action="append", required=True, help="TASK=exact-integrated-commit")
    checkpoint = subs.add_parser("coordinator-save")
    checkpoint.add_argument("--owner", required=True)
    checkpoint.add_argument("--cursor", type=int, required=True)
    checkpoint.add_argument("--note", required=True)
    args = parser.parse_args()
    plan, tasks = load_plan(args.root)
    board = Board(args.root)
    try:
        command = args.command
        if command in flow_cli.COMMANDS:
            result = flow_cli.run(args, plan, tasks, board)
            print(json.dumps(result, ensure_ascii=False, indent=2))
            return 1 if result.get("passed") is False else 0
        elif command == "status":
            result = report(args.root, plan, tasks, board)
        elif command == "coordinator":
            result = coordinator_packet(args.root, plan, tasks, board)
        elif command == "validation-status":
            result = validation_activity(args.root)
        elif command == "prepare":
            result = prepare_environment(source_checkout(args.root), args.root,
                                         plan.get("worker_environment", {}), project=args.project)
            result = {"passed": result["passed"], "sdk": result["sdk"], "root": result["root"],
                      "receipt": str(args.root / ".tools/environment/current.json")}
        elif command == "probe":
            argv = args.argv[1:] if args.argv[:1] == ["--"] else args.argv
            result = run_probe(args.root, argv, args.timeout, require_trx=args.trx)
            print(json.dumps(result, ensure_ascii=False, indent=2))
            return 0 if result["passed"] else 1
        elif command == "coordinator-save":
            result = board.checkpoint_coordinator(args.owner, args.cursor, args.note)
        elif command == "review-packet":
            result = review_packet(args.root, tasks[args.task], board.claims()[args.task])
        elif command == "ready":
            result = board.ready(plan, tasks)
        elif command == "dispatch-plan":
            result = dispatch_plan(args.root, plan, tasks, board)
        elif command == "check":
            result = {task_id: packet(args.root, task) for task_id, task in tasks.items()}
        elif command == "verify":
            result = run_suite(args.root, args.suite, plan["suites"][args.suite])
            summary = {k: result[k] for k in ("id", "passed", "checks", "tests", "duration_seconds")}
            summary["evidence"] = "evidence/" + result["id"] + "/result.json"
            print(json.dumps(summary, ensure_ascii=False, indent=2))
            return 0 if result["passed"] else 1
        elif command == "launch":
            result = launch(args.root, plan, tasks, board, args.task, resume=args.resume)
        elif command == "scope":
            result = check_scope(args.root, tasks[args.task], args.base)
            print(json.dumps(result, ensure_ascii=False, indent=2))
            return 0 if result["passed"] else 1
        elif command == "poll":
            result = poll(board, args.task)
        elif command == "packet":
            result = packet(args.root, tasks[args.task])
        elif command == "claim":
            result = board.claim(plan, tasks, args.task, args.owner)
        elif command == "heartbeat":
            result = board.heartbeat(args.task, args.owner, args.epoch)
        elif command == "submit":
            result = board.submit(args.task, args.owner, args.epoch, read_json(args.details))
        elif command == "accept":
            task = tasks[args.task]
            evidence = catalog(args.root, plan["suites"])
            selected = [e["id"] for e in evidence if e["current"] and e["suite"] in task["suites"]]
            if any(not any(e["current"] and e["suite"] == s for e in evidence) for s in task["suites"]):
                raise ValueError("required evidence is missing, failed, or stale")
            result = board.accept(task, args.owner, selected, args.integrated_head)
        elif command == "accept-batch":
            from workboard.batch_acceptance import accept_batch
            pairs = [value.split("=", 1) for value in args.member]
            if any(len(pair) != 2 or not all(pair) for pair in pairs):
                raise ValueError("batch member must be TASK=integrated-commit")
            if len({pair[0] for pair in pairs}) != len(pairs):
                raise ValueError("duplicate final batch member")
            result = accept_batch(board, plan, tasks, dict(pairs), args.owner, args.reason)
        elif command == "recover":
            result = board.recover(args.task, args.owner, args.reason)
        elif command == "message":
            if args.task not in tasks:
                raise ValueError("unknown task")
            result = board.message(args.task, args.owner, args.kind, args.body)
        else:
            result = board.inbox(args.after, args.limit)
        print(json.dumps(result, ensure_ascii=False, indent=2))
        return 0
    finally:
        board.close()


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    try:
        sys.exit(main())
    except (ValueError, KeyError, TimeoutError) as error:
        print(str(error), file=sys.stderr)
        sys.exit(2)
