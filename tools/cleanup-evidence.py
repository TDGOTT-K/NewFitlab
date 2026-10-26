"""Fresh provider admission for exact worker Temp children; no filesystem writes or deletion."""
import argparse
from contextlib import closing
import hashlib
import json
from pathlib import Path, PureWindowsPath
import re
import runpy
import sqlite3
import subprocess
import sys
import time

DEADLINE = None
API_CALLS = 0


def remaining_seconds():
    remaining = 15 if DEADLINE is None else DEADLINE - time.monotonic()
    if remaining <= 0:
        raise TimeoutError("Cleanup provider time budget exhausted; incomplete proof retains candidate")
    return min(10, remaining)


# Only the bare cleanup root in these exact task/diagnostic/attestation records is scope, not evidence.
# Descendant references, bare child names and changed/unclassified records retain normal protection.
SCOPE_ONLY_ROOTS = (
    ("https://github.com/TDGOTT-K/NewFitlab/issues/831",
     "e34db27a09ce0efdc9b86d1afd182edf77a60ce7122c7c6709087ec175b9b0b8", "d:\\ai\\temp"),
    ("https://github.com/TDGOTT-K/NewFitlab/issues/831",
     "9b11266b85ee4b2c53148957e7610eb7acfc06a929f25ed62e8d1ac0e3e29aa5", "d:\\ai\\temp"),
    ("https://github.com/TDGOTT-K/NewFitlab/issues/831#issuecomment-6378023554",
     "70c9807484a41eda2f6ea29ae1ab762fe4910ae97a366ad0c3140ba23565030e", "d:\\ai\\temp"),
    ("https://github.com/TDGOTT-K/NewFitlab/issues/831#issuecomment-6378061667",
     "30da8b5f92accaba090960c52b344c701992f697d0012ceb95e6fc52f5bb2268", "d:\\ai\\temp"),
)


def reference(source, text):
    return {"Source": source, "Text": text or ""}


def gh(*args):
    global API_CALLS
    API_CALLS += 1
    if API_CALLS > 64:
        raise TimeoutError("Cleanup provider call budget exhausted; retain candidate")
    result = subprocess.run(["gh", "api", *args], check=True, capture_output=True,
                            encoding="utf-8", timeout=remaining_seconds())
    return json.loads(result.stdout)


def pages(route):
    page = 1
    while True:
        batch = gh(f"{route}{'&' if '?' in route else '?'}per_page=100&page={page}")
        yield from batch
        if len(batch) < 100:
            return
        page += 1


def comments(record, repo):
    yield reference(record["url"], record["title"])
    yield reference(record["url"], record["body"])
    number = record["number"]
    yield from (reference(c["html_url"], c["body"]) for c in pages(f"repos/{repo}/issues/{number}/comments"))
    if "pull_request" in record:
        for endpoint in ("reviews", "comments"):
            yield from (reference(c["html_url"], c["body"])
                        for c in pages(f"repos/{repo}/pulls/{number}/{endpoint}"))


def open_references(repo):
    # Batch the common case; overflow falls back to fully paginated REST, never a truncated proof.
    owner, name = repo.split("/")
    for kind in ("issues", "pullRequests"):
        after = None
        while True:
            reviews = ("reviews(first:100){nodes{url body comments(first:100){nodes{url body}pageInfo{hasNextPage}}}"
                       "pageInfo{hasNextPage}}") if kind == "pullRequests" else ""
            query = ("query($owner:String!,$name:String!,$after:String){repository(owner:$owner,name:$name){"
                     + kind + "(states:OPEN,first:20,after:$after){nodes{number url title body "
                     "comments(first:100){nodes{url body}pageInfo{hasNextPage}} " + reviews
                     + "}pageInfo{hasNextPage endCursor}}}}")
            fields = ["graphql", "-f", "query=" + query, "-f", "owner=" + owner, "-f", "name=" + name]
            if after:
                fields.extend(["-f", "after=" + after])
            response = gh(*fields)
            if response.get("errors"):
                raise ValueError("Provider open-evidence query failed")
            connection = response["data"]["repository"][kind]
            for record in connection["nodes"]:
                discussion = record["comments"]
                review = (record["reviews"] if kind == "pullRequests" else
                          {"nodes": [], "pageInfo": {"hasNextPage": False}})
                overflow = discussion["pageInfo"]["hasNextPage"] or review["pageInfo"]["hasNextPage"]
                overflow |= any(r["comments"]["pageInfo"]["hasNextPage"] for r in review["nodes"])
                if overflow:
                    if kind == "pullRequests":
                        record["pull_request"] = True
                    yield from comments(record, repo)
                else:
                    yield reference(record["url"], record["title"])
                    yield reference(record["url"], record["body"])
                    yield from (reference(c["url"], c["body"]) for c in discussion["nodes"])
                    for item in review["nodes"]:
                        yield reference(item["url"], item["body"])
                        yield from (reference(c["url"], c["body"]) for c in item["comments"]["nodes"])
            if not connection["pageInfo"]["hasNextPage"]:
                break
            after = connection["pageInfo"]["endCursor"]


def referenced(candidate, texts):
    path = str(PureWindowsPath(candidate)).casefold()
    name = PureWindowsPath(candidate).name.casefold()
    for entry in texts:
        text = entry if isinstance(entry, str) else entry["Text"]
        source = "" if isinstance(entry, str) else entry["Source"]
        digest = hashlib.sha256(text.encode("utf-8")).hexdigest()
        normalized = text.replace("\\\\", "\\").replace("/", "\\").casefold()
        # Bare directory names count too, including references in another project's open discussion.
        if name in normalized or path in normalized:
            return True
        for prefix in re.findall(r"(?<![a-z0-9:])[a-z]:\\[^\s`\"'<>|]+", normalized):
            prefix = prefix.rstrip(".,;:)]}")
            if (source, digest, prefix.rstrip("\\")) in SCOPE_ONLY_ROOTS:
                continue
            if path.startswith(prefix) or prefix.startswith(path + "\\"):
                return True
    return False


def repositories(state):
    database = (Path(state) / "ao.db").as_uri() + "?mode=ro"
    with closing(sqlite3.connect(database, uri=True, timeout=min(5, remaining_seconds()))) as db:
        db.set_progress_handler(lambda: int(DEADLINE is not None and time.monotonic() >= DEADLINE), 1000)
        db.execute("PRAGMA query_only=ON")
        projects = list(db.execute("SELECT id, repo_origin_url FROM projects LIMIT 101"))
        if len(projects) > 100:
            raise ValueError("Cleanup project scan bound exceeded; no deletion")
    result = {}
    for project, origin in projects:
        if not origin:
            continue
        match = re.fullmatch(r"https://github\.com/([^/]+/[^/]+?)(?:\.git)?/?", origin)
        if not match:
            raise ValueError("Unsupported provider; no global open-evidence proof: " + project)
        result[project] = match[1]
    if not result:
        raise ValueError("No authoritative project repositories")
    return result


def owner_issues(candidate, snapshot, repos):
    name = PureWindowsPath(candidate).name
    owners = [s for s in snapshot["Sessions"]
              if name == s["id"] or name.casefold().startswith(s["id"].casefold() + "-")]
    if not owners:
        return {"State": "unknown-owner"}
    owner = max(owners, key=lambda s: len(s["id"]))
    if not owner["isTerminated"]:
        return {"State": "protected"}
    # Historical raw, failures and retained captures stay held even after their PR closes.
    if re.search(r"(?:^|-)(?:evidence|retained|raw|failure|red)(?:-|$)", name, re.I):
        return {"State": "retained-evidence"}
    repo = repos.get(owner.get("projectId"))
    suffix = name[len(owner["id"]):]
    explicit = re.findall(r"(?:^|-)issue-?(\d+)(?=-|$)", suffix, re.I)
    # PR/run-only names do not establish owning issues. Do not infer an issue from a run or session number.
    if re.search(r"(?:^|-)(?:pr\d+|run\d+|main\d+)", suffix, re.I):
        return {"State": "unknown-owner"}
    issues = {str(owner.get("issueId", "")), *explicit}
    if not repo or any(not re.fullmatch(r"\d+", issue) for issue in issues):
        return {"State": "unknown-owner"}
    return repo, sorted(issues)


def admission(candidate, snapshot, repos):
    ownership = owner_issues(candidate, snapshot, repos)
    if isinstance(ownership, dict):
        return ownership
    repo, issues = ownership
    for issue in sorted(issues):
        record = gh(f"repos/{repo}/issues/{issue}")
        if "pull_request" in record:
            return {"State": "unknown-owner"}
        if record["state"] != "closed":
            return {"State": "open-issue"}
    # Every registered project's open issues/PRs, not merely the owning session's PR badge or context.
    for source in sorted(set(repos.values())):
        if referenced(candidate, open_references(source)):
            return {"State": "protected"}
    # Necessary ownership proof ONLY; the filesystem boundary separately requires positive
    # disposability. Closure/unreferenced status never establishes regeneration or duplication.
    return {"State": "closed-owner"}


def read_admission_page(request):
    global DEADLINE
    DEADLINE = time.monotonic() + min(15, request["DeadlineUtcMs"] / 1000 - time.time())
    reader = runpy.run_path(str(Path(__file__).with_name("cleanup_provider.py")))
    return reader["provider_step"](request, repositories, owner_issues, referenced)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--state")
    parser.add_argument("--candidate")
    parser.add_argument("--page", action="store_true")
    parser.add_argument("--deadline-seconds", type=float, default=15)
    args = parser.parse_args()
    if args.page:
        print(json.dumps(read_admission_page(json.load(sys.stdin))))
    else:
        if not args.state or not args.candidate:
            parser.error("--state and --candidate are required without --page")
        DEADLINE = time.monotonic() + min(15, args.deadline_seconds)
        print(json.dumps(admission(args.candidate, json.load(sys.stdin), repositories(args.state))))
