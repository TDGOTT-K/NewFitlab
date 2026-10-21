"""Bounded cleanup checks; all writes/deletes are confined to temporary fixtures."""
import contextlib
import io
import json
from pathlib import Path
import runpy
import sqlite3
import subprocess
import tempfile
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
state = runpy.run_path(str(ROOT / "tools/cleanup-state.py"))


class CleanupTests(unittest.TestCase):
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
                        ("closed", 1, "D:/closed", "", "", "", "")]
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
                self.assertFalse(any(p.startswith("s:") for p in paths))
                sessions.append({"id": "new-live", "isTerminated": False})
                with self.assertRaises(ValueError):
                    state["snapshot"](directory, "http://local")
            with patch("urllib.request.urlopen", side_effect=OSError("daemon unavailable")):
                with self.assertRaises(OSError):
                    state["snapshot"](directory, "http://local")


if __name__ == "__main__":
    unittest.main()
