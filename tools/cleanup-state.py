"""Read-only AO liveness/workspace admission for the existing pilot's retention hook.

AO has no dependency registry: keep unresolved operator-supplied dependencies indefinitely,
also retaining paths mentioned in other live sessions' stored context. No session is messaged.
For exact CI candidates only, configured scratch parents in context are not per-run evidence.
"""
import argparse
from contextlib import closing
import json
from pathlib import Path
import re
import runpy
import sqlite3
import urllib.request


def snapshot(state, endpoint, cleanup_session="", ci_path="", fixture_root=None, ci_roots=(), ci_context_only=False):
    provider = None
    if ci_path:
        evidence = runpy.run_path(str(Path(__file__).with_name("cleanup-ci-evidence.py")))
        if not ci_context_only:
            # The final provider read can take longer than the local checks. Read AO after it.
            provider = evidence["protect_ci_run"](ci_path, fixture_root)
    with urllib.request.urlopen(endpoint.rstrip("/") + "/api/v1/sessions", timeout=15) as response:
        sessions = json.load(response)["sessions"]
    api_live = {s["id"] for s in sessions if not s["isTerminated"]}
    database = (Path(state) / "ao.db").as_uri() + "?mode=ro"
    with closing(sqlite3.connect(database, uri=True, timeout=10)) as db:
        db.row_factory = sqlite3.Row
        db.execute("PRAGMA query_only=ON")
        db.execute("BEGIN")
        rows = list(db.execute("SELECT id, is_terminated, workspace_path, workspace_repo_path, "
                               "prompt, latest_user_prompt, latest_assistant_update FROM sessions"))
        live = [s for s in rows if not s["is_terminated"]]
        if {s["id"] for s in live} != api_live or not live:
            raise ValueError("AO API/database live sessions disagree or are empty")
        paths = set()
        references = set()
        context = []
        for session in live:
            if not session["workspace_path"]:
                raise ValueError("Live session workspace unavailable: " + session["id"])
            paths.add(session["workspace_path"])
            if session["workspace_repo_path"]:
                paths.add(session["workspace_repo_path"])
            # The maintenance worker's task lists its deletion targets; these are not dependencies.
            if session["id"] != cleanup_session:
                for column in ("prompt", "latest_user_prompt", "latest_assistant_update"):
                    context.append(session[column])
                    found = re.findall(r"(?<![A-Za-z0-9:])[A-Za-z]:[/\\](?![/\\])[^\s`\"'<>|]+",
                                       session[column])
                    references.update(p.rstrip(".,;:)]}") for p in found)
        paths.update(r[0] for r in db.execute(
            "SELECT w.worktree_path FROM session_worktrees w JOIN sessions s ON s.id=w.session_id "
            "WHERE s.is_terminated=0"))
    # Explicit unresolved evidence holds, including the paused integration session's entire workspace.
    paths.update([
        str(Path(state) / "worktrees/newfitlab/newfitlab-731"),
        str(Path(state) / "worktrees/newfitlab/newfitlab-726"),
        "C:/ci-diag/newfitlab-726",
        "C:/ci-diag/shield672-native-3yl1hge",
        "C:/ci-diag/shield672-native-3yl1hge2",
        "D:/AI/GPT6/N号引擎-维护-0.201-r45",
        "D:/AI/Workspaces/NewFitlab/.cache/sde/eve-online-static-data-3503375-jsonl.zip",
        "D:/AI/Temp/newfitlabgui-42-issue87-validation-20261021",
        "D:/AI/ar-gui/_work/NewFitLabGui/NewFitLabGui",
    ])
    if ci_path:
        references = evidence["context_references"](ci_path, references, context, ci_roots)
    workspaces = [{"id": r["id"], "Path": r["workspace_path"]} for r in rows if r["workspace_path"]]
    result = {"Available": True, "ProtectedPaths": sorted(paths | references), "Sessions": sessions,
              "Workspaces": workspaces, "ReferencePrefixes": sorted(references)}
    if provider is not None:
        result["CiRunCompleted"] = provider["CiRunCompleted"]
        result["ProtectedPaths"].extend(provider["ProtectedPaths"])
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--state", required=True)
    parser.add_argument("--endpoint", default="http://127.0.0.1:43172")
    parser.add_argument("--cleanup-session", default="")
    parser.add_argument("--ci-path", default="")
    parser.add_argument("--fixture-root")
    parser.add_argument("--ci-root", action="append", default=[])
    parser.add_argument("--ci-context-only", action="store_true")
    args = parser.parse_args()
    result = snapshot(args.state, args.endpoint, args.cleanup_session, args.ci_path, args.fixture_root,
                      args.ci_root, args.ci_context_only)
    print(json.dumps(result))
