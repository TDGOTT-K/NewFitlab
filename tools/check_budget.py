"""PR quotas from AGENTS.md: test/production line ratio, protected and forbidden paths, ne check ratchet.

Usage: check_budget.py BASE_REF [--labels a,b] [--check BASE.json HEAD.json]
"""
import json
import subprocess
import sys
from pathlib import Path, PurePosixPath
from typing import NamedTuple

PROTECTED = ("AGENTS.md", ".github/", "build/", "Directory.Build.", "src/NEngine.Analyzers/")
FORBIDDEN = ("docs/requests/", "docs/history/", "evidence/")
DOC_EXEMPT = {"cases/DEVIATIONS.md", "docs/ARCHITECTURE.md"}
ROOT = Path(__file__).resolve().parents[1]


class Change(NamedTuple):
    """A numstat record: additions belong to destination, deletions to source."""
    source: str
    destination: str
    added: int
    removed: int


def git(*args):
    # Git prints paths as UTF-8; the console codepage (e.g. GBK) would mangle them.
    return subprocess.check_output(["git", *args], text=True, encoding="utf-8")


def changes(base):
    return parse_numstat(git("diff", "--numstat", "-z", "--find-renames", base + "...HEAD"))


def parse_numstat(out):
    # -z: "added\tremoved\tpath\0", or for renames "added\tremoved\t\0old\0new\0".
    fields = iter(out.split("\0"))
    for field in fields:
        if not field:
            continue
        added, removed, path = field.split("\t", 2)
        source = path
        if not path:
            source = next(fields)
            path = next(fields)
        # Deletions add no lines, but they still go through the protected and forbidden path checks.
        yield Change(source, path, 0 if added == "-" else int(added), 0 if removed == "-" else int(removed))


def kind(path):
    if path.startswith("tests/fixtures/") or path.startswith("cases/"):
        return "data"
    if path.startswith("tests/"):
        return "test"
    if path.startswith(("src/", "tools/")) and PurePosixPath(path).suffix in (".cs", ".py", ".ps1"):
        return "production"
    return "other"


def line_totals(changed):
    totals = {"test": 0, "production": 0}
    test_removed = 0
    for change in changed:
        destination_kind = kind(change.destination)
        if destination_kind in totals:
            totals[destination_kind] += change.added
        if kind(change.source) == "test":
            test_removed += change.removed
    return totals, test_removed


def check(base, labels, check_files):
    errors = []
    files = {change.destination: change for change in changes(base)}
    added_paths = set(git("diff", "--name-only", "-z", "--diff-filter=A", base + "...HEAD").split("\0"))
    totals, test_removed = line_totals(files.values())
    for path in files:
        if path.startswith(FORBIDDEN):
            errors.append(path + ": forbidden path")
        if path.startswith(PROTECTED) and "arch" not in labels:
            errors.append(path + ": protected path (needs the arch label)")
        if (path in added_paths and path.endswith(".md") and path.startswith("docs/")
                and path not in DOC_EXEMPT):
            errors.append(path + ": new docs Markdown")
    # A PR that shrinks the tests (dedup, moving to a shared helper) passes without production code.
    if totals["test"] > totals["production"] and totals["test"] > test_removed:
        errors.append(f"test lines added {totals['test']} > production lines added {totals['production']}")
    docs = [p for p in files if p.endswith(".md")]
    # An arch-labeled PR may change only AGENTS.md: the user approved it, and the rules have no code to go with.
    if files and len(docs) == len(files) and not set(docs) <= DOC_EXEMPT and "arch" not in labels:
        errors.append("documentation-only PR")
    refs = [p for p in files if p.startswith("cases/ref/")]
    if refs and not any(p.startswith("tools/capture/") or p == "cases/DEVIATIONS.md" for p in files):
        errors.append(f"{len(refs)} reference files changed without tools/capture/ or cases/DEVIATIONS.md")
    if check_files:
        before, after = (json.load(open(f, encoding="utf-8"))["verdicts"].get("pass", 0) for f in check_files)
        print(f"ne check pass: base {before}, head {after}")
        if after < before:
            errors.append(f"ne check pass count dropped from {before} to {after}")
    print(f"lines added: production {totals['production']}, test {totals['test']} (test removed {test_removed})")
    return errors


if __name__ == "__main__":
    argv = sys.argv[1:]
    labels = set(argv[argv.index("--labels") + 1].split(",")) if "--labels" in argv else set()
    check_files = argv[argv.index("--check") + 1:argv.index("--check") + 3] if "--check" in argv else None
    violations = check(argv[0], labels, check_files)
    print("\n".join(violations) if violations else "PR quotas passed.")
    raise SystemExit(1 if violations else 0)
