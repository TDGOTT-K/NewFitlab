"""Read-only AO liveness/workspace admission for the existing pilot's retention hook.

AO has no dependency registry: keep unresolved operator-supplied dependencies indefinitely,
also retaining paths mentioned in other live sessions' stored context. No session is messaged.
"""
import argparse
from contextlib import closing
import hashlib
import json
from pathlib import Path
import re
import sqlite3
import sys
import time
import urllib.request


# Attested in #831 comment6378061667. A changed field/content/path is an unresolved hold again.
SCOPE_ONLY_REFERENCES = (("newfitlab-780", "latest_user_prompt",
                          "ef8f338a579e496b985f2f5d1f1bf10f14f020aba480ef9177be9c3a1edbe7fd", "d:/ai/temp"),)


def context_references(session, column):
    text = session[column]
    digest = hashlib.sha256(text.encode("utf-8")).hexdigest()
    found = re.findall(r"(?<![A-Za-z0-9:])[A-Za-z]:[/\\](?![/\\])[^\s`\"'<>|]+", text)
    references = set()
    for value in found:
        path = value.rstrip(".,;:)]}")
        identity = (session["id"], column, digest, path.replace("\\", "/").rstrip("/").casefold())
        if identity not in SCOPE_ONLY_REFERENCES:
            references.add(path)
    return references


def snapshot(state, endpoint, cleanup_session="", deadline_seconds=15):
    deadline = time.monotonic() + min(15, deadline_seconds)

    def remaining():
        seconds = deadline - time.monotonic()
        if seconds <= 0:
            raise TimeoutError("Cleanup liveness budget exhausted; no deletion")
        return min(5, seconds)

    with urllib.request.urlopen(endpoint.rstrip("/") + "/api/v1/sessions", timeout=remaining()) as response:
        sessions = json.load(response)["sessions"]
    api_live = {s["id"] for s in sessions if not s["isTerminated"]}
    database = (Path(state) / "ao.db").as_uri() + "?mode=ro"
    with closing(sqlite3.connect(database, uri=True, timeout=remaining())) as db:
        db.row_factory = sqlite3.Row
        db.set_progress_handler(lambda: int(time.monotonic() >= deadline), 1000)
        db.execute("PRAGMA query_only=ON")
        db.execute("BEGIN")
        rows = list(db.execute("SELECT id, is_terminated, workspace_path, workspace_repo_path "
                               "FROM sessions LIMIT 10001"))
        if len(rows) > 10000:
            raise ValueError("Cleanup historical-workspace scan bound exceeded; no deletion")
        live = list(db.execute("SELECT id, workspace_path, workspace_repo_path, prompt, "
                               "latest_user_prompt, latest_assistant_update FROM sessions WHERE is_terminated=0"))
        if {s["id"] for s in live} != api_live or not live:
            raise ValueError("AO API/database live sessions disagree or are empty")
        paths = set()
        references = set()
        for session in live:
            remaining()
            if not session["workspace_path"]:
                raise ValueError("Live session workspace unavailable: " + session["id"])
            paths.add(session["workspace_path"])
            if session["workspace_repo_path"]:
                paths.add(session["workspace_repo_path"])
            # The maintenance worker's task lists its deletion targets; these are not dependencies.
            if session["id"] != cleanup_session:
                for column in ("prompt", "latest_user_prompt", "latest_assistant_update"):
                    references.update(context_references(session, column))
        # Historical workspaces are retained evidence too; termination never authorizes their deletion.
        paths.update(s[column] for s in rows for column in ("workspace_path", "workspace_repo_path") if s[column])
        worktrees = list(db.execute("SELECT worktree_path FROM session_worktrees LIMIT 10001"))
        if len(worktrees) > 10000:
            raise ValueError("Cleanup worktree scan bound exceeded; no deletion")
        paths.update(r[0] for r in worktrees)
    # Resolve dependency links for exclusions only; retention inventory never traverses their targets.
    dependencies = set()
    for workspace in tuple(paths):
        remaining()
        root = Path(workspace)
        for relative in (".cache", ".cache/static", ".cache/oracle", ".tools", "tools/capture/native"):
            link = root / relative
            if link.is_symlink() or (hasattr(link, "is_junction") and link.is_junction()):
                dependencies.add(str(link.resolve(strict=False)))
            elif sys.platform == "win32" and link.exists() and link.lstat().st_file_attributes & 0x400:
                dependencies.add(str(link.resolve(strict=False)))
    paths.update(dependencies)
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
    # Stopped is not disposable. Preserve this session's entire raw/prototype/evidence namespace.
    references.add("D:/AI/Temp/newfitlab-763-")
    references.add("D:/AI/Temp/newfitlab-780-")
    workspaces = [{"id": r["id"], "Path": r["workspace_path"]} for r in rows if r["workspace_path"]]
    return {"Available": True, "ProtectedPaths": sorted(paths | references), "Sessions": sessions,
            "Workspaces": workspaces, "ReferencePrefixes": sorted(references)}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--state", required=True)
    parser.add_argument("--endpoint", default="http://127.0.0.1:43172")
    parser.add_argument("--cleanup-session", default="")
    parser.add_argument("--deadline-seconds", type=float, default=15)
    args = parser.parse_args()
    print(json.dumps(snapshot(args.state, args.endpoint, args.cleanup_session, args.deadline_seconds)))
