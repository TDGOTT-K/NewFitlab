"""Pin PR comparisons to the merge actually tested, not a queued event's stale base.

Usage: ci_pr_refs.py EVENT.json
Prints base/head step outputs for GITHUB_OUTPUT; requires checkout's full merge history.
"""
import json
import subprocess
import sys
from pathlib import Path


def comparison_refs(event):
    """GitHub's synthetic merge has current base first and the PR head second."""
    revision = subprocess.check_output(
        ["git", "rev-list", "--parents", "-n", "1", "HEAD"], text=True, encoding="utf-8"
    ).split()
    if len(revision) != 3:
        raise ValueError("PR checkout must be a two-parent synthetic merge")
    head, base, pr_head = revision
    if pr_head != event["pull_request"]["head"]["sha"]:
        raise ValueError("PR checkout second parent does not match the event's PR head")
    # The event base may predate this parent if main advanced while the run queued.
    # Both the baseline execution and quota diff must use this exact first parent.
    return {"base": base, "head": head}


def write_outputs(event_path):
    event = json.loads(Path(event_path).read_text(encoding="utf-8"))
    refs = comparison_refs(event)
    for name, sha in refs.items():
        print(f"{name}={sha}")
    print(
        f"PR comparison: event base {event['pull_request']['base']['sha']}, "
        f"tested base {refs['base']}, tested merge {refs['head']}",
        file=sys.stderr,
    )


if __name__ == "__main__":
    write_outputs(sys.argv[1])
