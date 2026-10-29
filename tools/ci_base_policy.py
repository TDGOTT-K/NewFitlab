"""Apply only the pinned owner-approved storage-floor migration to a legacy comparison base."""
import argparse
import hashlib
from pathlib import Path
import re
import subprocess
import sys

STORAGE = "tools/check_storage.py"
OLD_FLOOR = b"SCRATCH_FREE = 50 * GIB"
FLOOR = b"SCRATCH_FREE = 10 * GIB"


def storage_overlay(base, policy, working):
    if working.replace(b"\r\n", b"\n") != base.replace(b"\r\n", b"\n"):
        raise ValueError("Baseline storage file differs from the pinned base blob.")
    if policy.splitlines().count(FLOOR) != 1:
        raise ValueError("Pinned head does not declare the approved 10 GiB storage floor.")
    if base.splitlines().count(FLOOR) == 1:
        return working
    if base.count(OLD_FLOOR) != 1 or OLD_FLOOR not in base.splitlines():
        raise ValueError("Unsupported baseline storage policy; no overlay was applied.")
    if policy != base.replace(OLD_FLOOR, FLOOR, 1):
        raise ValueError("Pinned storage-policy delta is not exclusively the approved floor migration.")
    return working.replace(OLD_FLOOR, FLOOR, 1)


def git(root, *arguments):
    return subprocess.check_output(["git", "-C", str(root), *arguments])


def prepare(base_root, base_revision, policy_revision):
    for revision in (base_revision, policy_revision):
        if not re.fullmatch(r"[0-9a-f]{40}", revision):
            raise ValueError("Comparison and policy revisions must be full pinned commit IDs.")
    if git(base_root, "rev-parse", "HEAD").decode().strip() != base_revision:
        raise ValueError("Baseline worktree is not at the pinned comparison revision.")
    if git(base_root, "diff", "--name-only", base_revision):
        raise ValueError("Baseline tracked files are not pristine before policy preparation.")
    original = git(base_root, "show", f"{base_revision}:{STORAGE}")
    policy = git(base_root, "show", f"{policy_revision}:{STORAGE}")
    path = base_root / STORAGE
    before = path.read_bytes()
    after = storage_overlay(original, policy, before)
    changed = before != after
    if changed:
        path.write_bytes(after)
    print(f"comparison_base={base_revision} storage_policy_head={policy_revision} policy_overlay={changed}")
    print(f"storage_before_sha256={hashlib.sha256(before).hexdigest()} "
          f"storage_after_sha256={hashlib.sha256(after).hexdigest()}")
    print("Only operational storage policy may be overlaid; engine/checker/cases/references remain at base.")
    expected = STORAGE if changed else ""
    if git(base_root, "diff", "--name-only", base_revision).decode().strip() != expected:
        raise ValueError("Unexpected tracked baseline change after policy preparation.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base-root", type=Path, required=True)
    parser.add_argument("--base", required=True)
    parser.add_argument("--head", required=True)
    args = parser.parse_args()
    try:
        prepare(args.base_root, args.base, args.head)
    except (ValueError, OSError, subprocess.CalledProcessError) as error:
        print(f"Baseline storage policy preparation failed: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
