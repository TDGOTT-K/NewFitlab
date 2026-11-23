"""Read-only GitHub evidence/liveness for engine CI retention, not a cleanup entrypoint."""
import argparse
import json
from pathlib import Path
import re
import subprocess
import sys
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


def ci_run_identity(candidate):
    path = str(candidate).replace("\\", "/")
    match = re.fullmatch(r"(?P<root>.+)/engine/(?:diagnostics|temp)/(?P<job>ci-[a-zA-Z0-9_-]+)/"
                         r"(?P<run>[1-9][0-9]*)-[1-9][0-9]*", path)
    if not match:
        raise ValueError("Not an exact engine CI run candidate")
    return match


def context_references(candidate, references, texts, ci_roots=()):
    identity = ci_run_identity(candidate)
    # Only exact configured parents are generic context, never workspaces, process paths or ambiguous prefixes.
    root = identity["root"]
    generic = set()
    for parent in (*ci_roots, root + "/engine/diagnostics", root + "/engine/temp"):
        parent = str(parent).replace("\\", "/").rstrip("/")
        engine = parent.rsplit("/", 1)[0]
        generic.update((parent, parent + "/" + identity["job"], engine, engine.rsplit("/", 1)[0]))
    generic = {path.casefold() for path in generic}
    retained = {p for p in references if p.replace("\\", "/").rstrip("/").casefold() not in generic}
    # A run ID/URL or a specific run path in live AO context protects both output categories.
    if any(re.search(r"(?<![0-9])" + identity["run"] + r"(?![0-9])", text) for text in texts):
        retained.add(str(candidate))
    return retained


def protect_ci_runs(candidates, fixture_root=None, fetch=None, *, isolate_status_errors=True):
    by_path = {candidate: ci_run_identity(candidate)["run"] for candidate in candidates}
    if fetch is None:
        def fetch(route, paginate=False):
            return github(route, fixture_root, paginate)
    completed = {}
    for run_id in dict.fromkeys(by_path.values()):
        try:
            run = fetch("repos/" + REPOSITORY + "/actions/runs/" + run_id)
            if str(run["id"]) != run_id:
                raise ValueError("GitHub run identity mismatch")
            completed[run_id] = run["status"] == "completed"
        except (KeyError, TypeError, ValueError, OSError, subprocess.SubprocessError) as error:
            if not isolate_status_errors:
                raise
            # Missing evidence for this run cannot establish completion or grant deletion.
            completed[run_id] = False
            print(f"CI run {run_id} status unavailable ({type(error).__name__}); holding its paths.",
                  file=sys.stderr)

    # A negative result requires every shared document. A failed corpus read returns no inventory.
    unreferenced = {run_id for run_id, done in completed.items() if done}
    if unreferenced:
        for document in open_documents(fetch):
            unreferenced.difference_update(re.findall(r"[0-9]+", document))
            if not unreferenced:
                break
    return {path: {"CiRunCompleted": completed[run_id],
                   "ProtectedPaths": [] if run_id in unreferenced else [path]}
            for path, run_id in by_path.items()}


def protect_ci_run(candidate, fixture_root=None, fetch=None):
    # Deletion refresh still requires a successful single-run provider read.
    return protect_ci_runs([str(candidate)], fixture_root, fetch, isolate_status_errors=False)[str(candidate)]


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--fixture-root")
    args = parser.parse_args()
    print(json.dumps(protect_ci_runs(json.load(sys.stdin), args.fixture_root)))
