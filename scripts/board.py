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


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[1])
    subs = parser.add_subparsers(dest="command", required=True)
    for name in ("status", "ready", "check", "dispatch-plan", "coordinator"):
        subs.add_parser(name)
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
    checkpoint = subs.add_parser("coordinator-save")
    checkpoint.add_argument("--owner", required=True)
    checkpoint.add_argument("--cursor", type=int, required=True)
    checkpoint.add_argument("--note", required=True)
    args = parser.parse_args()
    plan, tasks = load_plan(args.root)
    board = Board(args.root)
    try:
        command = args.command
        if command == "status":
            result = report(args.root, plan, tasks, board)
        elif command == "coordinator":
            result = coordinator_packet(args.root, plan, tasks, board)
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
    except (ValueError, KeyError) as error:
        print(str(error), file=sys.stderr)
        sys.exit(2)
