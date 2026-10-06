"""Prove submitted output is integrated, including cherry-picks with different commit identities."""
import subprocess

from .model import contains, git


def changed_paths(root, base, head):
    result = subprocess.check_output(["git", "-C", str(root), "diff", "--no-renames", "--name-only",
                                      "-z", base, head])
    return sorted(p for p in result.decode("utf-8").split("\0") if p)


def tree_entries(root, revision, paths):
    # Keep argv bounded even for thousands of changed files; Git emits literal NUL-delimited names.
    result = subprocess.check_output(["git", "-C", str(root), "ls-tree", "-r", "-z", "--full-tree", revision])
    entries = [p for p in result.decode("utf-8").split("\0") if p]
    scopes = set(paths)
    if not scopes or "" in scopes:
        return sorted(entries)
    directory_scopes = {p.rstrip("/") for p in scopes if p.endswith("/")}
    selected = []
    for entry in entries:
        path = entry.partition("\t")[2]
        gitlink = entry.startswith("160000 commit ") and path in directory_scopes
        if path in scopes or gitlink or any(path[:i] in scopes or path[:i + 1] in scopes
                                            for i, char in enumerate(path) if char == "/"):
            selected.append(entry)
    return sorted(selected)


def untracked_paths(root, paths):
    # Keep Git's literal filesystem semantics, including Windows directory casing, in bounded argv.
    command = ["git", "-C", str(root), "ls-files", "--others", "--exclude-standard", "-z", "--"]
    base_units = len(subprocess.list2cmdline(command).encode("utf-16-le")) // 2
    pending, units, names = [], base_units, set()

    def collect():
        data = subprocess.check_output(command + pending)
        names.update(p for p in data.decode("utf-8").split("\0") if p)

    for path in paths:
        literal = ":(literal)" + path
        size = 1 + len(subprocess.list2cmdline([literal]).encode("utf-16-le")) // 2
        if base_units + size > 16000:
            raise ValueError("single untracked-input path exceeds bounded Git argv")
        if pending and units + size > 16000:
            collect()
            pending, units = [], base_units
        pending.append(literal)
        units += size
    if pending or not paths:
        collect()
    return sorted(names)


def verify_integration(root, task, details, integrated_head=None):
    worker = details["head"]
    if integrated_head is not None and not details.get("base"):
        raise ValueError("cherry-pick mapping requires the worker's recorded base")
    if integrated_head is None:
        git(root, "merge-base", "--is-ancestor", worker, "HEAD")
        integrated_head = worker
    else:
        integrated_head = git(root, "rev-parse", integrated_head + "^{commit}")
        git(root, "merge-base", "--is-ancestor", integrated_head, "HEAD")
    base = details.get("base")
    if base:
        git(root, "merge-base", "--is-ancestor", base, worker)
        paths = changed_paths(root, base, worker)
        if not paths:
            raise ValueError("submission has no changes")
        from ao_composition import readonly_paths
        readonly = readonly_paths(root, task, details)
        outside = [p for p in paths if p not in readonly and not any(contains(s, p) for s in task["write"])]
        if outside:
            raise ValueError("submitted commit changes protected paths: " + ", ".join(outside))
        expected = tree_entries(root, worker, paths)
        if tree_entries(root, integrated_head, paths) != expected or tree_entries(root, "HEAD", paths) != expected:
            raise ValueError("integrated file content/mode/deletion differs; reconcile and re-review submission")
    return {"worker_head": worker, "integrated_head": integrated_head, "base": base}


def review_packet(root, task, claim):
    import json
    details = json.loads(claim["details"])
    head, base = details.get("head"), details.get("base")
    paths = changed_paths(root, base, head) if head and base else []
    from ao_composition import readonly_paths
    readonly = readonly_paths(root, task, details) if head and base else set()
    outside = [p for p in paths if p not in readonly and not any(contains(s, p) for s in task["write"])]
    return {"task": task["id"], "state": claim["state"], "owner": claim["owner"], "epoch": claim["epoch"],
            "base": base, "worker_head": head, "worktree": details.get("worktree"),
            "card": task["card"], "outputs": task.get("outputs", []), "suites": task["suites"],
            "changed_count": len(paths), "changed_paths": paths[:100], "paths_truncated": len(paths) > 100,
            "readonly_inherited_count": len(readonly),
            "outside_scope": outside[:100], "ready_for_review": bool(head and base and paths and not outside),
            "next": "Read the card and scoped diff; verify required outputs; integrate; rerun required suites; accept."}
