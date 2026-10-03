import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "scripts"))
from workboard.model import write_json
from workboard.store import Board


class BoardCase(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        self.git("init", "-q")
        config = self.root / ".git/config"
        with config.open("a", encoding="utf-8") as stream:
            stream.write("\n[user]\n\temail = test@local.invalid\n\tname = Board Test\n")
        (self.root / ".gitignore").write_text("evidence/\n.worktrees/\n", encoding="utf-8")
        (self.root / "source.txt").write_text("original", encoding="utf-8")
        (self.root / "card.md").write_text("a bounded card", encoding="utf-8")
        self.git("add", ".gitignore", "source.txt", "card.md")
        self.git("commit", "-qm", "initial")
        task = {"id": "T1", "title": "one", "kind": "execution", "depends": [], "card": "card.md",
                "read": ["card.md"], "write": ["source.txt"], "suites": [], "read_budget_bytes": 10000}
        self.tasks = {"T1": task, "T2": {**task, "id": "T2", "write": ["second.txt"]}}
        self.plan = {"execution_enabled": True, "tasks": list(self.tasks.values()), "suites": {}}
        self.board = Board(self.root)

    def tearDown(self):
        self.board.close()
        self.temp.cleanup()

    def git(self, *args):
        return subprocess.check_output(["git", "-C", str(self.root), *args]).decode().strip()

    def finish(self, task_id="T1"):
        token = self.board.claim(self.plan, self.tasks, task_id, "worker")
        self.board.submit(task_id, "worker", token["epoch"], {"head": self.git("rev-parse", "HEAD")})
        self.board.accept(self.tasks[task_id], "reviewer", [])

    def save_plan(self):
        write_json(self.root / "docs/plan/tasks.json", self.plan)
        write_json(self.root / "docs/plan/requirements.json", {"scope_version": 1, "capabilities": []})
