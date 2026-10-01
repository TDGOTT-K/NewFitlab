"""Review both committed and uncommitted changes; include deletes and both sides of a rename."""
import subprocess

from .model import contains


def check_scope(root, task, base):
    def names(*args):
        output = subprocess.check_output(["git", "-C", str(root), *args])
        return {p for p in output.decode("utf-8").split("\0") if p}

    changed = names("diff", "--no-renames", "--name-only", "-z", base)
    changed |= names("ls-files", "--others", "--exclude-standard", "-z")
    forbidden = sorted(p for p in changed if not any(contains(scope, p) for scope in task["write"]))
    return {"base": base, "changed": sorted(changed), "outside_scope": forbidden, "passed": not forbidden}
