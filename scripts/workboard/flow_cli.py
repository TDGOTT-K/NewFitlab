"""Development and coordination commands; none starts a model or resumes dispatch."""


COMMANDS = {"dev-build", "dev-test", "candidate", "dependency-change", "dependency-resolved",
            "control", "throughput"}


def add_commands(subs):
    for name in ("dev-build", "dev-test"):
        child = subs.add_parser(name, help="Typed project check; development evidence only")
        child.add_argument("project")
        child.add_argument("--timeout", type=int, default=120)
        if name == "dev-test":
            child.add_argument("--filter", required=True)
    candidate = subs.add_parser("candidate", help="Publish an integrated checkpoint for one-layer development")
    candidate.add_argument("task")
    candidate.add_argument("--owner", required=True)
    candidate.add_argument("--check", action="append", required=True)
    candidate.add_argument("--note", required=True)
    candidate.add_argument("--integrated-head")
    change = subs.add_parser("dependency-change", help="Hold only work consuming the changed contract/artifacts")
    change.add_argument("task")
    change.add_argument("--paths", nargs="+", required=True)
    change.add_argument("--owner", required=True)
    change.add_argument("--reason", required=True)
    resolved = subs.add_parser("dependency-resolved")
    resolved.add_argument("change")
    resolved.add_argument("--owner", required=True)
    resolved.add_argument("--reason", required=True)
    control = subs.add_parser("control", help="Worker stop/continue instruction for this claim epoch")
    control.add_argument("task")
    metrics = subs.add_parser("throughput", help="Read bounded historical process/queue metrics on demand")
    metrics.add_argument("--hours", type=float, default=6)


def run(args, plan, tasks, board):
    from .candidates import clear_change, invalidate, publish, worker_control
    from .development import dev_build, dev_test
    from .throughput import flow_metrics
    if args.command == "dev-build":
        return check_summary(dev_build(args.root, args.project, args.timeout))
    if args.command == "dev-test":
        return check_summary(dev_test(args.root, args.project, args.filter, args.timeout))
    if args.command == "candidate":
        return publish(board, tasks, args.task, args.owner, args.check, args.note, args.integrated_head)
    if args.command == "dependency-change":
        return invalidate(board, tasks, args.task, args.owner, args.paths, args.reason)
    if args.command == "dependency-resolved":
        return clear_change(board, args.change, args.owner, args.reason)
    if args.command == "control":
        return worker_control(board, args.task)
    return flow_metrics(args.root, tasks, board, hours=args.hours)


def check_summary(result):
    return {key: result[key] for key in ("kind", "passed", "acceptance_evidence", "receipt", "tests",
                                       "execution", "error") if key in result}
