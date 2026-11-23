"""Bounded cleanup checks; all writes/deletes are confined to temporary fixtures."""
import contextlib
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import io
import json
import os
from pathlib import Path
import runpy
import sqlite3
import subprocess
import tempfile
import threading
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
state = runpy.run_path(str(ROOT / "tools/cleanup-state.py"))


class CleanupTests(unittest.TestCase):
    def test_actual_entrypoint_both_roots_without_cleanup_session(self):
        with tempfile.TemporaryDirectory(prefix="cleanup720-entry-") as directory:
            fixture = Path(directory)
            roots = [fixture / "diagnostics", fixture / "state/validation"]
            for root in roots:
                for number in (901, 902, 903):
                    candidate = root / f"newfitlab-{number}"
                    candidate.mkdir(parents=True)
                    (candidate / "dump.txt").write_text("fixture", encoding="utf-8")
            ci_roots = [fixture / generation / "engine" / category
                        for generation in ("", "next") for category in ("diagnostics", "temp")]
            for root in ci_roots:
                (root / "ci-ci/123-1").mkdir(parents=True)
                (root / "ci-ci/123-1/dump.txt").write_text("held CI evidence", encoding="utf-8")
            # Windows creation time also participates in age admission; backdate both timestamps.
            stamp = "$d=[datetime]::UtcNow.AddDays(-4); "
            backdate = ("@(Get-Item -LiteralPath $p; Get-ChildItem -LiteralPath $p) | "
                        "ForEach-Object { $_.CreationTimeUtc=$d; $_.LastWriteTimeUtc=$d }; ")
            aged = [root / f"newfitlab-{number}" for root in roots for number in (901, 903)]
            for path in aged + [root / "ci-ci/123-1" for root in ci_roots]:
                stamp += f"$p='{path.as_posix()}'; "
                stamp += backdate
            subprocess.run(["pwsh", "-NoProfile", "-Command", stamp], check=True, timeout=30)
            rows = [(f"newfitlab-{n}", int(n != 903), str(fixture / f"workspace-{n}"), "", "", "", "")
                    for n in (901, 902, 903)]
            context = " ".join(root.as_posix() for root in [fixture, *roots, *ci_roots])
            rows[-1] = (*rows[-1][:4], context, "", "")
            database = fixture / "state/ao.db"
            with contextlib.closing(sqlite3.connect(database)) as db:
                db.executescript("CREATE TABLE sessions(id, is_terminated, workspace_path, workspace_repo_path, "
                                 "prompt, latest_user_prompt, latest_assistant_update);"
                                 "CREATE TABLE session_worktrees(session_id, worktree_path);")
                db.executemany("INSERT INTO sessions VALUES (?,?,?,?,?,?,?)", rows)
                db.commit()
            sessions = [{"id": row[0], "isTerminated": bool(row[1]), "prs": []} for row in rows]
            class Handler(BaseHTTPRequestHandler):
                def do_GET(self):
                    self.send_response(200)
                    self.end_headers()
                    self.wfile.write(json.dumps({"sessions": sessions}).encode())

                def log_message(self, *_args):
                    pass
            with ThreadingHTTPServer(("127.0.0.1", 0), Handler) as server:
                worker = threading.Thread(target=server.serve_forever, daemon=True)
                worker.start()
                def invoke(apply=False, worktrees=(), processes=(), evidence="retain run 123", incomplete=False,
                           unreadable_old_run=False):
                    provider = {"repos/TDGOTT-K/NewFitlab/actions/runs/123": {"id": 123, "status": "completed"},
                                "repos/TDGOTT-K/NewFitlab/issues?state=open&per_page=100": [
                                    {"number": 891, "comments": int(incomplete), "body": evidence}]}
                    if unreadable_old_run:
                        del provider["repos/TDGOTT-K/NewFitlab/actions/runs/123"]
                        provider["repos/TDGOTT-K/NewFitlab/actions/runs/202"] = {"id": 202, "status": "completed"}
                    inventory = {"Worktrees": list(worktrees), "Processes": list(processes), "Provider": provider}
                    (fixture / "inventory.json").write_text(json.dumps(inventory), encoding="utf-8")
                    command = ["pwsh", "-NoProfile", "-File", str(ROOT / "tests/tooling/cleanup-entrypoint.ps1"),
                               "-FixtureRoot", directory, "-FixtureEndpoint",
                               f"http://127.0.0.1:{server.server_port}"]
                    result = subprocess.run(command + (["-Apply"] if apply else []),
                                            capture_output=True, text=True, timeout=120)
                    self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
                    self.protection_evidence = result.stdout + result.stderr
                    return [json.loads(line) for line in result.stdout.splitlines() if line.startswith("{")]
                try:
                    protected = invoke(apply=True)
                    summaries = [r for r in protected if r["State"] == "summary"]
                    self.assertEqual([r["Counts"] for r in summaries], [{"protected": 3}] * 2 + [{"protected": 1}] * 4)
                    def ci_states(records):
                        return [r["State"] for r in records if Path(r["Path"]).name == "123-1"]
                    # Real entrypoint: generic live AO configuration must not pin every completed run.
                    self.assertEqual(ci_states(invoke(evidence="")), ["eligible"] * 4)
                    self.assertEqual(ci_states(invoke(apply=True, evidence="", incomplete=True)), ["skipped-error"] * 4)
                    self.assertTrue(all((root / "ci-ci/123-1/dump.txt").exists() for root in ci_roots))
                    with contextlib.closing(sqlite3.connect(database)) as db:
                        db.execute("UPDATE sessions SET workspace_path=? WHERE id='newfitlab-903'", (str(fixture),))
                        db.commit()
                    self.assertEqual(ci_states(invoke(evidence="")), ["protected"] * 4)
                    with contextlib.closing(sqlite3.connect(database)) as db:
                        db.execute("UPDATE sessions SET workspace_path=? WHERE id='newfitlab-903'",
                                   (str(fixture / "workspace-903"),))
                        db.execute("UPDATE sessions SET prompt=? WHERE id='newfitlab-903'",
                                   (context + " " + (ci_roots[0] / "ci-ci/123-1/dump.txt").as_posix(),))
                        db.commit()
                    self.assertEqual(ci_states(invoke(evidence="")), ["protected"] * 4)
                    with contextlib.closing(sqlite3.connect(database)) as db:
                        db.execute("UPDATE sessions SET prompt=''")
                        db.commit()
                    for inventory in ({"worktrees": [str(fixture)]},
                                      {"processes": [{"ProcessId": -1, "CommandLine": fixture.as_posix()}]}):
                        self.assertEqual(ci_states(invoke(evidence="", **inventory)), ["protected"] * 4)
                    self.assertTrue(all((root / "ci-ci/123-1/dump.txt").exists() for root in ci_roots))
                    # Both ambient collectors used to leak into this fixture. Inject each independently;
                    # protection must still win over -Apply, including a whitespace-truncated path prefix.
                    inventories = [
                        {"worktrees": [str(root / "newfitlab-901/dump.txt") for root in roots]},
                        {"processes": [{"ProcessId": -1, "CommandLine": 'reader "' + path + ' suffix"'}
                                       for path in (roots[0].as_posix()[:-1],
                                                    (roots[1] / "newfitlab-901/dump.txt").as_posix())]},
                    ]
                    for inventory in inventories:
                        referenced = invoke(apply=True, **inventory)
                        for root in roots:
                            row = next(r for r in referenced if Path(r["Path"]) == root / "newfitlab-901")
                            self.assertEqual(row["State"], "protected", self.protection_evidence)
                            self.assertTrue((root / "newfitlab-901/dump.txt").exists(), self.protection_evidence)
                    dry = invoke()
                    for root in roots:
                        decisions = {Path(r["Path"]).name: r["State"] for r in dry
                                     if Path(r["Path"]).parent == root}
                        self.assertEqual(decisions, {"newfitlab-901": "eligible", "newfitlab-902": "fresh",
                                                     "newfitlab-903": "protected"}, self.protection_evidence)
                    sessions[-1]["isTerminated"] = True
                    failed = invoke(apply=True)
                    self.assertEqual(sum(r["State"] == "skipped-error" for r in failed), 10)
                    self.assertTrue(all((root / "newfitlab-901").exists() for root in roots))
                    sessions[-1]["isTerminated"] = False
                    applied = invoke(apply=True)
                    self.assertEqual(sum(r["State"] == "removed" for r in applied), 2)
                    for root in roots:
                        self.assertFalse((root / "newfitlab-901").exists())
                        self.assertTrue((root / "newfitlab-902/dump.txt").exists())
                        self.assertTrue((root / "newfitlab-903/dump.txt").exists())
                    self.assertTrue(all((root / "ci-ci/123-1/dump.txt").exists() for root in ci_roots))
                    current = ci_roots[-1] / "ci-ci/202-1"
                    current.mkdir()
                    (current / "dump.txt").write_text("unreferenced CI output", encoding="utf-8")
                    age_current = f"$d=[datetime]::UtcNow.AddDays(-4); $p='{current.as_posix()}'; " + backdate
                    subprocess.run(["pwsh", "-NoProfile", "-Command", age_current], check=True, timeout=30)
                    mixed = invoke(apply=True, evidence="", unreadable_old_run=True)
                    self.assertEqual(ci_states(mixed), ["protected"] * 4, self.protection_evidence)
                    self.assertEqual(next(row["State"] for row in mixed if Path(row["Path"]) == current), "removed")
                    self.assertTrue(all((root / "ci-ci/123-1/dump.txt").exists() for root in ci_roots))
                    self.assertFalse(current.exists())
                finally:
                    server.shutdown()
                    worker.join(timeout=5)

    def test_powershell_paths_and_retention(self):
        with tempfile.TemporaryDirectory(prefix="cleanup720-") as directory:
            subprocess.run(["pwsh", "-NoProfile", "-File", str(ROOT / "tests/tooling/cleanup-paths.ps1"),
                            "-Directory", directory], check=True, timeout=60)

    def test_ci_run_cleanup_and_retention(self):
        with tempfile.TemporaryDirectory(prefix="cleanup720-ci-") as directory:
            # A direct csc invocation must not borrow an unrelated ambient host for its server.
            environment = dict(os.environ, DOTNET_HOST_PATH=str(Path(directory) / "wrong-sdk/dotnet.exe"))
            subprocess.run(["pwsh", "-NoProfile", "-File", str(ROOT / "tests/tooling/cleanup-ci-runs.ps1"),
                            "-Directory", directory], check=True, timeout=180, env=environment)

    def test_provider_run_liveness_and_open_evidence(self):
        protect = runpy.run_path(str(ROOT / "tools/cleanup-ci-evidence.py"))["protect_ci_run"]
        prefix = "repos/TDGOTT-K/NewFitlab"
        candidate = "E:/AO-Scratch-NewFitlab/engine/diagnostics/ci-ci/40214752418-1"
        routes = {prefix + "/actions/runs/40214752418": {"id": 40214752418, "status": "completed"},
                  prefix + "/issues?state=open&per_page=100": []}
        def fetch(route, paginate=False):
            return routes[route]
        self.assertEqual(protect(candidate, fetch=fetch), {"CiRunCompleted": True, "ProtectedPaths": []})
        routes[prefix + "/issues?state=open&per_page=100"] = [
            {"number": 891, "comments": 1, "body": "E:/AO-Scratch-NewFitlab", "pull_request": {}}]
        routes[prefix + "/issues/891/comments?per_page=100"] = [{"body": "run 40214752418 is evidence"}]
        routes[prefix + "/pulls/891/reviews?per_page=100"] = []
        routes[prefix + "/pulls/891/comments?per_page=100"] = []
        self.assertEqual(protect(candidate, fetch=fetch)["ProtectedPaths"], [candidate])
        routes[prefix + "/issues/891/comments?per_page=100"] = []
        self.assertEqual(protect(candidate, fetch=fetch)["ProtectedPaths"], [])
        routes[prefix + "/pulls/891/reviews?per_page=100"] = [{"body": "retain /actions/runs/40214752418"}]
        self.assertEqual(protect(candidate, fetch=fetch)["ProtectedPaths"], [candidate])
        routes[prefix + "/actions/runs/40214752418"]["status"] = "in_progress"
        self.assertFalse(protect(candidate, fetch=fetch)["CiRunCompleted"])
        with self.assertRaises(KeyError):
            protect(candidate, fetch=lambda *_args, **_kwargs: {}["unavailable"])

    def test_ci_context_generic_parents_and_explicit_evidence(self):
        select = runpy.run_path(str(ROOT / "tools/cleanup-ci-evidence.py"))["context_references"]
        root = "E:/AO-Scratch-NewFitlab"
        candidate = root + "/engine/diagnostics/ci-ci/40214752418-1"
        generic = [root, root + "/engine", root + "/engine/temp/ci-ci", root + "/engine/diagnostics"]
        self.assertEqual(select(candidate, generic, generic), set())
        self.assertEqual(select(candidate, [root.upper().replace("/", "\\") + "\\"], []), set())
        for evidence in (candidate + "/dump.txt", "retain /actions/runs/40214752418", "run 40214752418"):
            self.assertIn(candidate, select(candidate, generic, [evidence]))
        ambiguous = ["E:/AO-Scratch", root + "/engine/diagnostics/ci-ci/402147", "D:/evidence"]
        self.assertEqual(select(candidate, ambiguous, []), set(ambiguous))
        self.assertEqual(select(candidate, generic, ["run 140214752418"]), set())
        current = root + "-CI/engine/temp/ci-ci/40214752418-1"
        self.assertEqual(select(current, generic, generic, ci_roots=[generic[3], root + "/engine/temp"]), set())

    def test_batched_provider_inventory_reads_each_run_and_corpus_once(self):
        batch = runpy.run_path(str(ROOT / "tools/cleanup-ci-evidence.py"))["protect_ci_runs"]
        prefix = "repos/TDGOTT-K/NewFitlab"
        paths = [f"D:/scratch{suffix}/engine/{category}/ci-ci/{run}-{attempt}"
                 for suffix in ("", "-CI") for category in ("diagnostics", "temp")
                 for run, attempt in ((123, 1), (123, 2), (456, 1), (789, 1))]
        issues = prefix + "/issues?state=open&per_page=100"
        comments = prefix + "/issues/1/comments?per_page=100"
        routes = {prefix + f"/actions/runs/{run}": {"id": run, "status": status}
                  for run, status in ((123, "completed"), (456, "completed"), (789, "in_progress"))}
        routes[issues] = [{"number": 1, "body": "No run hold here", "comments": 1}]
        routes[comments] = [{"body": "Retain /actions/runs/123. Run 1456 is distinct."}]
        calls = []

        def fetch(route, paginate=False):
            calls.append(route)
            return routes[route]

        inventory = batch(paths, fetch=fetch)
        self.assertCountEqual(calls, routes.keys())
        for path in paths:
            held = "/456-" not in path
            self.assertEqual(inventory[path]["ProtectedPaths"], [path] if held else [])
            self.assertEqual(inventory[path]["CiRunCompleted"], "/789-" not in path)
        del routes[comments]
        with self.assertRaises(KeyError):
            batch(paths, fetch=fetch)

    def test_readonly_authoritative_state_and_fail_closed(self):
        with tempfile.TemporaryDirectory(prefix="cleanup720-state-") as directory:
            with contextlib.closing(sqlite3.connect(Path(directory) / "ao.db")) as db:
                db.executescript("CREATE TABLE sessions(id, is_terminated, workspace_path, workspace_repo_path, "
                                 "prompt, latest_user_prompt, latest_assistant_update);"
                                 "CREATE TABLE session_worktrees(session_id, worktree_path);")
                rows = [("research", 0, "D:/research", "", "C:/ci-diag/shared", "", ""),
                        ("senior", 0, "D:/senior", "", "https://example.com/page", "", ""),
                        ("gui", 0, "D:/gui", "D:/gui-source", "", "", ""),
                        ("cleanup", 0, "D:/cleanup", "", "C:/ci-diag/delete", "", ""),
                        ("closed", 1, "D:/closed", "", "", "", ""),
                        ("newfitlab-726", 1, str(Path(directory) / "worktrees/newfitlab/newfitlab-726"),
                         "", "", "", "")]
                db.executemany("INSERT INTO sessions VALUES (?,?,?,?,?,?,?)", rows)
                db.execute("INSERT INTO session_worktrees VALUES ('gui','D:/gui-child')")
                db.commit()
            sessions = [{"id": r[0], "isTerminated": bool(r[1])} for r in rows]
            def fetch(*_args, **_kwargs):
                return contextlib.closing(io.BytesIO(json.dumps({"sessions": sessions}).encode()))
            with patch("urllib.request.urlopen", side_effect=fetch):
                result = state["snapshot"](directory, "http://local", "cleanup")
                paths = result["ProtectedPaths"]
                self.assertTrue(result["Available"])
                for path in ("D:/research", "D:/senior", "D:/gui", "D:/gui-child", "D:/cleanup",
                             "C:/ci-diag/shared", "C:/ci-diag/newfitlab-726"):
                    self.assertIn(path, paths)
                self.assertNotIn("C:/ci-diag/delete", paths)
                self.assertIn(str(Path(directory) / "worktrees/newfitlab/newfitlab-726"), paths)
                self.assertFalse(any(p.startswith("s:") for p in paths))
                sessions.append({"id": "new-live", "isTerminated": False})
                with self.assertRaises(ValueError):
                    state["snapshot"](directory, "http://local")
            with patch("urllib.request.urlopen", side_effect=OSError("daemon unavailable")):
                with self.assertRaises(OSError):
                    state["snapshot"](directory, "http://local")


if __name__ == "__main__":
    unittest.main()
