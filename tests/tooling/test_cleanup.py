"""Bounded cleanup checks; all writes/deletes are confined to temporary fixtures."""
import contextlib
import hashlib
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
import time
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
state = runpy.run_path(str(ROOT / "tools/cleanup-state.py"))
evidence = runpy.run_path(str(ROOT / "tools/cleanup-evidence.py"))


class CleanupTests(unittest.TestCase):
    def test_write_free_provider_protocol_pipes(self):
        subprocess.run(["pwsh", "-NoProfile", "-File", str(ROOT / "tests/tooling/cleanup-protocol-memory.ps1")],
                       check=True, timeout=30)

    def test_write_free_provider_parent_ledger(self):
        subprocess.run(["pwsh", "-NoProfile", "-File", str(ROOT / "tests/tooling/cleanup-provider-memory.ps1")],
                       check=True, timeout=30)

    def test_write_free_helper_deadline_and_exit(self):
        subprocess.run(["pwsh", "-NoProfile", "-File", str(ROOT / "tests/tooling/cleanup-read-memory.ps1")],
                       check=True, timeout=30)

    def test_write_free_discovery_continuation(self):
        subprocess.run(["pwsh", "-NoProfile", "-File", str(ROOT / "tests/tooling/cleanup-discovery-memory.ps1")],
                       check=True, timeout=30)

    def test_write_free_gui_remaining_ledger(self):
        subprocess.run(["pwsh", "-NoProfile", "-File", str(ROOT / "tests/tooling/cleanup-gui-memory.ps1")],
                       check=True, timeout=30)

    def test_pinned_gui_hook_shares_thread_and_remaining_ledger(self):
        with tempfile.TemporaryDirectory(prefix="cleanup720-gui-") as directory:
            subprocess.run(["pwsh", "-NoProfile", "-File", str(ROOT / "tests/tooling/cleanup-gui.ps1"),
                            "-Directory", directory], check=True, timeout=60)

    def test_bounded_cursor_and_fair_roots(self):
        with tempfile.TemporaryDirectory(prefix="cleanup720-progress-") as directory:
            subprocess.run(["pwsh", "-NoProfile", "-File", str(ROOT / "tests/tooling/cleanup-progress.ps1"),
                            "-Directory", directory], check=True, timeout=60)

    def test_provider_and_liveness_deadlines_fail_closed(self):
        namespace = evidence["gh"].__globals__
        with patch.dict(namespace, DEADLINE=time.monotonic() - 1, API_CALLS=0):
            with patch("subprocess.run") as command:
                with self.assertRaises(TimeoutError):
                    evidence["gh"]("repos/owner/repo/issues/1")
                command.assert_not_called()
        with patch.dict(namespace, DEADLINE=None, API_CALLS=64):
            with self.assertRaises(TimeoutError):
                evidence["gh"]("repos/owner/repo/issues/1")
        with patch("urllib.request.urlopen") as command:
            with self.assertRaises(TimeoutError):
                state["snapshot"]("unused", "http://local", deadline_seconds=0)
            command.assert_not_called()

    def test_actual_entrypoint_three_roots_without_cleanup_session(self):
        with tempfile.TemporaryDirectory(prefix="cleanup720-entry-") as directory:
            fixture = Path(directory)
            roots = [fixture / "diagnostics", fixture / "state/validation", fixture / "worker-temp"]
            for root in roots:
                for number in (901, 902, 903):
                    candidate = root / f"newfitlab-{number}"
                    candidate.mkdir(parents=True)
                    (candidate / "dump.txt").write_text("fixture", encoding="utf-8")
            # Windows creation time also participates in age admission; backdate both timestamps.
            stamp = "$d=[datetime]::UtcNow.AddDays(-4); "
            for root in roots:
                for number in (901, 903):
                    stamp += f"$p='{(root / f'newfitlab-{number}').as_posix()}'; "
                    stamp += "@(Get-Item -LiteralPath $p; Get-ChildItem -LiteralPath $p) | "
                    stamp += "ForEach-Object { $_.CreationTimeUtc=$d; $_.LastWriteTimeUtc=$d }; "
            subprocess.run(["pwsh", "-NoProfile", "-Command", stamp], check=True, timeout=30)
            rows = [(f"newfitlab-{n}", int(n != 903), str(fixture / f"workspace-{n}"), "", "", "", "")
                    for n in (901, 902, 903)]
            context = " ".join(root.as_posix() for root in roots)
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
                def invoke(apply=False, worktrees=(), processes=(), admission="closed-owner", temp_only=False):
                    inventory = {"Worktrees": list(worktrees), "Processes": list(processes),
                                 "Admission": {"State": admission}}
                    (fixture / "inventory.json").write_text(json.dumps(inventory), encoding="utf-8")
                    command = ["pwsh", "-NoProfile", "-File", str(ROOT / "tests/tooling/cleanup-entrypoint.ps1"),
                               "-FixtureRoot", directory, "-FixtureEndpoint",
                               f"http://127.0.0.1:{server.server_port}"]
                    result = subprocess.run(command + (["-Apply"] if apply else []) +
                                            (["-WorkerTempOnly"] if temp_only else []),
                                            capture_output=True, text=True, timeout=120)
                    self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
                    self.protection_evidence = result.stdout + result.stderr
                    return [json.loads(line) for line in result.stdout.splitlines() if line.startswith("{")]
                try:
                    protected = invoke(apply=True)
                    summaries = [r for r in protected if r["State"] == "summary"]
                    self.assertEqual([r["Counts"] for r in summaries], [{"protected": 3}] * len(roots))
                    with contextlib.closing(sqlite3.connect(database)) as db:
                        db.execute("UPDATE sessions SET prompt=''")
                        db.commit()
                    # Both ambient collectors used to leak into this fixture. Inject each independently;
                    # protection must still win over -Apply, including a whitespace-truncated path prefix.
                    inventories = [
                        {"worktrees": [str(root / "newfitlab-901/dump.txt") for root in roots]},
                        {"processes": [{"ProcessId": -1, "CommandLine": 'reader "' + path + ' suffix"'}
                                       for path in [roots[0].as_posix()[:-1]] +
                                       [(root / "newfitlab-901/dump.txt").as_posix() for root in roots[1:]]]},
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
                        disposition = "retained-unclassified" if root == roots[-1] else "eligible"
                        self.assertEqual(decisions, {"newfitlab-901": disposition, "newfitlab-902": "fresh",
                                                     "newfitlab-903": "protected"}, self.protection_evidence)
                    sessions[-1]["isTerminated"] = True
                    failed = invoke(apply=True)
                    self.assertEqual(sum(r["State"] == "skipped-error" for r in failed), 9)
                    self.assertTrue(all((root / "newfitlab-901").exists() for root in roots))
                    sessions[-1]["isTerminated"] = False
                    held = invoke(admission="protected")
                    self.assertEqual(next(r["State"] for r in held
                                          if Path(r["Path"]) == roots[-1] / "newfitlab-901"), "protected")
                    # Closure/no open references is insufficient for the sole result, regardless of its name.
                    candidate = roots[-1] / "newfitlab-901"
                    sole = candidate / "results.trx"
                    (candidate / "dump.txt").rename(sole)
                    old = time.time() - 4 * 86400
                    os.utime(candidate, (old, old))
                    unclassified = invoke(apply=True, temp_only=True)
                    self.assertEqual(next(r["State"] for r in unclassified if Path(r["Path"]) == candidate),
                                     "retained-unclassified")
                    self.assertEqual(sole.read_text(encoding="utf-8"), "fixture")
                    # Only this test-owned file is removed to construct a positively empty-root control.
                    sole.unlink()
                    os.utime(candidate, (old, old))
                    isolated = invoke(apply=True, temp_only=True)
                    self.assertEqual(sum(r["State"] == "removed" for r in isolated), 1)
                    self.assertTrue(all((root / "newfitlab-901").exists() for root in roots[:-1]))
                    summary = next(r for r in isolated if r["State"] == "summary")
                    self.assertEqual((summary["Candidates"], summary["RemovedBytes"]), (3, 0))
                    applied = invoke(apply=True)
                    self.assertEqual(sum(r["State"] == "removed" for r in applied), len(roots) - 1)
                    for root in roots:
                        self.assertFalse((root / "newfitlab-901").exists())
                        self.assertTrue((root / "newfitlab-902/dump.txt").exists())
                        self.assertTrue((root / "newfitlab-903/dump.txt").exists())
                finally:
                    server.shutdown()
                    worker.join(timeout=5)

    def test_powershell_paths_and_retention(self):
        with tempfile.TemporaryDirectory(prefix="cleanup720-") as directory:
            subprocess.run(["pwsh", "-NoProfile", "-File", str(ROOT / "tests/tooling/cleanup-paths.ps1"),
                            "-Directory", directory], check=True, timeout=60)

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
                self.assertIn("D:/closed", paths)
                self.assertIn("D:/AI/Temp/newfitlab-763-", result["ReferencePrefixes"])
                self.assertFalse(any(p.startswith("s:") for p in paths))
                sessions.append({"id": "new-live", "isTerminated": False})
                with self.assertRaises(ValueError):
                    state["snapshot"](directory, "http://local")
            with patch("urllib.request.urlopen", side_effect=OSError("daemon unavailable")):
                with self.assertRaises(OSError):
                    state["snapshot"](directory, "http://local")

    def test_provider_requires_closed_owner_and_all_project_open_references(self):
        candidate = "D:/AI/Temp/newfitlabgui-42-issue81-validation"
        sessions = {"Sessions": [{"id": "newfitlabgui-42", "isTerminated": True,
                                  "projectId": "gui", "issueId": "79"}]}
        repos = {"engine": "owner/engine", "gui": "owner/gui"}
        calls = []
        def fetch(route):
            calls.append(route)
            return {"state": "closed"}
        def references(repo):
            return ["Retain newfitlabgui-42-issue81-validation for an unrelated open PR"]
        namespace = evidence["admission"].__globals__
        with patch.dict(namespace, gh=fetch, open_references=lambda _repo: []):
            self.assertEqual(evidence["admission"](candidate, sessions, repos)["State"], "closed-owner")
            self.assertEqual(set(calls), {"repos/owner/gui/issues/79", "repos/owner/gui/issues/81"})
            with patch.dict(namespace, open_references=references):
                self.assertEqual(evidence["admission"](candidate, sessions, repos)["State"], "protected")
            with patch.dict(namespace, gh=lambda _route: {"state": "open"}):
                self.assertEqual(evidence["admission"](candidate, sessions, repos)["State"], "open-issue")
            with patch.dict(namespace, gh=lambda _route: (_ for _ in ()).throw(OSError("offline"))):
                with self.assertRaises(OSError):
                    evidence["admission"](candidate, sessions, repos)
            for name, expected in (("unknown", "unknown-owner"), ("newfitlabgui-42-pr90", "unknown-owner"),
                                   ("newfitlabgui-42-retained", "retained-evidence")):
                self.assertEqual(evidence["admission"]("D:/AI/Temp/" + name, sessions, repos)["State"], expected)

    def test_scope_reference_is_exact_not_a_session_or_dependency_exemption(self):
        text = "Cleanup scope D:/AI/Temp; retain D:/AI/Temp/worker/raw."
        session = {"id": "worker", "prompt": text, "latest_user_prompt": text}
        proof = ("worker", "prompt", hashlib.sha256(text.encode()).hexdigest(), "d:/ai/temp")
        namespace = state["context_references"].__globals__
        with patch.dict(namespace, SCOPE_ONLY_REFERENCES=(proof,)):
            self.assertEqual(state["context_references"](session, "prompt"), {"D:/AI/Temp/worker/raw"})
            self.assertIn("D:/AI/Temp", state["context_references"](session, "latest_user_prompt"))
            session["prompt"] += " Ambiguous new instruction."
            self.assertIn("D:/AI/Temp", state["context_references"](session, "prompt"))
        # Without an external attestation even maintenance wording remains a blanket hold.
        self.assertIn("D:/AI/Temp", state["context_references"](session, "prompt"))
        source = "https://example/cleanup-comment"
        proof = (source, hashlib.sha256(text.encode()).hexdigest(), "d:\\ai\\temp")
        namespace = evidence["referenced"].__globals__
        with patch.dict(namespace, SCOPE_ONLY_ROOTS=(proof,)):
            entry = {"Source": source, "Text": text}
            self.assertFalse(evidence["referenced"]("D:/AI/Temp/unrelated-closed", [entry]))
            self.assertTrue(evidence["referenced"]("D:/AI/Temp/worker", [entry]))
            entry["Text"] += " Unknown new root requirement."
            self.assertTrue(evidence["referenced"]("D:/AI/Temp/unrelated-closed", [entry]))
            entry["Text"] = text
            entry["Source"] += "-different"
            self.assertTrue(evidence["referenced"]("D:/AI/Temp/unrelated-closed", [entry]))

    def test_incomplete_provider_discussion_fails_closed(self):
        def fetch(*_args):
            return {"data": {"repository": {"issues": {"nodes": [], "pageInfo": {"hasNextPage": False}},
                    "pullRequests": {"nodes": [{"number": 1, "url": "pr", "title": "", "body": "",
                                               "comments": {"nodes": [], "pageInfo": {"hasNextPage": False}}}],
                                     "pageInfo": {"hasNextPage": False}}}}}
        with patch.dict(evidence["open_references"].__globals__, gh=fetch):
            with self.assertRaises(KeyError):
                list(evidence["open_references"]("owner/repo"))

    def test_provider_paginates_comments_reviews_and_discussions(self):
        calls = []
        def fetch(*args):
            calls.append(args)
            if args[0] != "graphql":
                text = "retained-on-page-two" if "page=2" in args[0] else "first"
                return [{"body": text, "html_url": "comment"}] * (1 if "page=2" in args[0] else 100)
            kind = "pullRequests" if "pullRequests(" in args[2] else "issues"
            second = "after=cursor" in args
            record = {"number": 42, "url": "issue", "title": "title", "body": "body",
                      "comments": {"nodes": [], "pageInfo": {"hasNextPage": kind == "pullRequests"}}}
            if kind == "pullRequests":
                record["reviews"] = {"nodes": [], "pageInfo": {"hasNextPage": True}}
            connection = {"nodes": [record], "pageInfo": {"hasNextPage": not second, "endCursor": "cursor"}}
            return {"data": {"repository": {kind: connection}}}
        with patch.dict(evidence["open_references"].__globals__, gh=fetch):
            entries = list(evidence["open_references"]("owner/repo"))
            self.assertTrue(any(e["Text"] == "retained-on-page-two" for e in entries))
        for endpoint in ("issues/42/comments", "pulls/42/reviews", "pulls/42/comments"):
            self.assertTrue(any(endpoint + "?per_page=100&page=2" in call[0] for call in calls))
        self.assertEqual(sum("after=cursor" in call for call in calls), 2)


def load_tests(loader, tests, _pattern):
    pages = runpy.run_path(str(ROOT / "tests/tooling/test_cleanup_pages.py"))
    tests.addTests(loader.loadTestsFromTestCase(pages["AdmissionPages"]))
    return tests


if __name__ == "__main__":
    unittest.main()
