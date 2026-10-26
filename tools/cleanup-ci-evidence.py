"""Read-only GitHub evidence/liveness for engine CI retention, not a cleanup entrypoint."""
import json
from pathlib import Path
import re
import subprocess
import tempfile

REPOSITORY = "TDGOTT-K/NewFitlab"


def github(route, fixture_root=None, paginate=False):
    if fixture_root:
        fixture = Path(fixture_root).resolve(strict=True)
        if fixture.parent != Path(tempfile.gettempdir()).resolve() or not fixture.name.startswith("cleanup720-"):
            raise ValueError("Expected a confined temporary provider fixture")
        return json.loads((fixture / "inventory.json").read_text(encoding="utf-8"))["Provider"][route]
    command = ["gh", "api", route]
    if paginate:
        command.extend(["--paginate", "--slurp"])
    result = json.loads(subprocess.check_output(command, text=True, encoding="utf-8", timeout=120))
    return [row for page in result for row in page] if paginate else result


def open_documents(fetch):
    prefix = "repos/" + REPOSITORY
    for issue in fetch(prefix + "/issues?state=open&per_page=100", paginate=True):
        yield issue.get("body") or ""
        yield issue.get("title") or ""
        number = str(issue["number"])
        if issue["comments"]:
            for comment in fetch(prefix + "/issues/" + number + "/comments?per_page=100", paginate=True):
                yield comment.get("body") or ""
        if "pull_request" in issue:
            for suffix in ("reviews", "comments"):
                for row in fetch(prefix + "/pulls/" + number + "/" + suffix + "?per_page=100", paginate=True):
                    yield row.get("body") or ""


def protect_ci_run(candidate, fixture_root=None, fetch=None):
    path = str(candidate).replace("\\", "/")
    match = re.search(r"/engine/(?:diagnostics|temp)/ci-[a-zA-Z0-9_-]+/([1-9][0-9]*)-[1-9][0-9]*$", path)
    if not match:
        raise ValueError("Not an exact engine CI run candidate")
    run_id = match[1]
    if fetch is None:
        def fetch(route, paginate=False):
            return github(route, fixture_root, paginate)
    run = fetch("repos/" + REPOSITORY + "/actions/runs/" + run_id)
    if str(run["id"]) != run_id:
        raise ValueError("GitHub run identity mismatch")
    completed = run["status"] == "completed"
    # A generic scratch-root mention is configuration, not an evidence hold on every run.
    # Exact run IDs, run URLs, per-run paths and review/comment references all retain that run.
    referenced = any(re.search(r"(?<![0-9])" + run_id + r"(?![0-9])", text) for text in open_documents(fetch))
    return {"CiRunCompleted": completed, "ProtectedPaths": [str(candidate)] if referenced or not completed else []}
