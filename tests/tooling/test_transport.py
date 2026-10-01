import json
import subprocess
import sys

from support import BoardCase, REPO
from workboard.dispatch import launch
from workboard.model import read_json, write_json


class TransportTests(BoardCase):
    def test_preparation_refuses_real_transport_before_side_effects(self):
        self.plan["execution_enabled"] = False
        with self.assertRaises(ValueError):
            launch(self.root, self.plan, self.tasks, self.board, "T1")
        self.assertEqual({}, self.board.claims())
        self.assertFalse((self.root / ".worktrees").exists())

    def test_fake_process_completion_is_durable_without_model_call(self):
        run = self.root / "run"
        run.mkdir()
        (run / "prompt.txt").write_text("fake transport probe", encoding="utf-8")
        write_json(run / "request.json", {
            "command": [sys.executable, "-c", "print('fake worker'); raise SystemExit(7)"],
            "prompt": str(run / "prompt.txt"), "timeout_seconds": 10, "worktree": str(self.root), "base": "fixture"
        })
        subprocess.run([sys.executable, str(REPO / "scripts/worker_process.py"), str(run)], check=True, timeout=15)
        result = read_json(run / "exit.json")
        self.assertEqual(7, result["exit_code"])
        self.assertFalse(result["timed_out"])
        self.assertIn("fake worker", (run / "events.jsonl").read_text())

    def test_missing_transport_produces_failure_receipt(self):
        run = self.root / "missing"
        run.mkdir()
        (run / "prompt.txt").write_text("fake", encoding="utf-8")
        write_json(run / "request.json", {
            "command": [str(run / "does-not-exist.exe")], "prompt": str(run / "prompt.txt"),
            "timeout_seconds": 1, "worktree": str(self.root), "base": "fixture"
        })
        subprocess.run([sys.executable, str(REPO / "scripts/worker_process.py"), str(run)], check=True, timeout=10)
        result = read_json(run / "exit.json")
        self.assertEqual(127, result["exit_code"])
        self.assertTrue(result["error"])
