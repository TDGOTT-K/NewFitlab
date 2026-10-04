import hashlib
import json
import os
import subprocess
import sys
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

from support import BoardCase, REPO
from workboard.dispatch import launch, poll
from workboard.model import read_json, write_json
from workboard.store import Board


class TransportTests(BoardCase):
    def test_launch_persists_protocol_and_shares_board_across_worktree(self):
        calls = []

        def start_wrapper(command, **options):
            calls.append((command, options))
            return SimpleNamespace(pid=112233)

        proxy = SimpleNamespace(Popen=start_wrapper, STDOUT=subprocess.STDOUT,
                                CREATE_NO_WINDOW=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        with patch("workboard.dispatch.subprocess", proxy):
            request = launch(self.root, self.plan, self.tasks, self.board, "T1")
            worktree = Path(request["worktree"])
            run = Path(request["prompt"]).parent
            self.assertEqual(request, read_json(run / "request.json"))
            self.assertEqual(request, json.loads(self.board.claims()["T1"]["details"]))
            shared = str(self.board.path.parent.resolve())
            self.assertEqual(shared, request["shared_write_dir"])
            self.assertNotEqual(worktree, Path(shared))
            git_dir = (self.root / ".git" / "worktrees" / "T1-1").resolve()
            self.assertEqual(git_dir, Path(request["git_dir"]))
            self.assertTrue(git_dir.is_dir())
            self.assertTrue((worktree / ".git").is_file())
            self.assertNotEqual(worktree / ".git", git_dir)
            self.assertEqual(["codex", "exec", "--model", "gpt-6.1-sol",
                              "-c", 'model_reasoning_effort="high"',
                              "-C", str(worktree), "-s", "workspace-write", "--add-dir", shared,
                              "--add-dir", str(git_dir),
                              "-c", "sandbox_workspace_write.network_access=true",
                              "--json",
                              "-o", str(run / "last-message.txt"), "-"], request["command"])
            self.assertEqual("gpt-6.1-sol", request["model"])
            self.assertEqual("high", request["reasoning_effort"])
            self.assertEqual({"NUGET_PACKAGES": str(worktree / ".tools" / "nuget-packages"),
                              "NUGET_HTTP_CACHE_PATH": str(Path(shared) / "workboard-dependency-http")},
                             request["environment"])
            self.assertIsNone(request["dependency_seed"])
            self.assertFalse((worktree / ".tools" / "nuget-packages").exists())
            prompt = Path(request["prompt"]).read_text(encoding="utf-8")
            self.assertEqual(hashlib.sha256(prompt.encode()).hexdigest(), request["prompt_sha256"])
            for term in ("handoff", "inbox", "git-common-dir", "NUGET_PACKAGES", "NUGET_HTTP_CACHE_PATH",
                         "实际工具 shell", "worker-T1", '"epoch": 1', "HEAD", "验收证据"):
                self.assertIn(term, prompt)
            self.assertEqual(self.git("rev-parse", "HEAD"), request["base"])
            self.assertEqual("codex/t1-1", request["branch"])
            linked = Board(worktree)
            try:
                self.assertEqual(self.board.path.resolve(), linked.path.resolve())
                self.assertNotEqual(worktree / ".git" / "workboard.sqlite3", linked.path.resolve())
                linked.message("T1", "worker-T1", "handoff", "startup probe")
                self.assertEqual("startup probe", self.board.inbox()[0]["body"])
                self.board.message("T1", "coordinator", "decision", "reply probe")
                self.assertEqual("reply probe", linked.inbox(after=1)[0]["body"])
            finally:
                linked.close()
            with self.assertRaises(ValueError):
                launch(self.root, self.plan, self.tasks, self.board, "T1")
            self.assertEqual(1, len(calls))
            self.assertEqual(1, self.board.claims()["T1"]["epoch"])
            self.assertEqual(request, read_json(run / "request.json"))
            self.assertEqual([sys.executable, str(self.root / "scripts/worker_process.py"), str(run)], calls[0][0])
            if sys.platform == "win32":
                self.assertEqual(subprocess.CREATE_NO_WINDOW, calls[0][1]["creationflags"])

    def test_preparation_refuses_real_transport_before_side_effects(self):
        self.plan["execution_enabled"] = False
        with self.assertRaises(ValueError):
            launch(self.root, self.plan, self.tasks, self.board, "T1")
        self.assertEqual({}, self.board.claims())
        self.assertFalse((self.root / ".worktrees").exists())

    def test_dependency_seed_preserves_files_and_times_without_overwriting_resumed_cache(self):
        (self.root / ".gitignore").write_text("evidence/\n.worktrees/\n.tools/\n", encoding="utf-8")
        self.git("add", ".gitignore")
        self.git("commit", "-qm", "ignore dependency caches")
        source = self.root / ".tools" / "worker-dependency-packages"
        package = source / "fixture.package" / "1.0.0" / "lib" / "fixture.dll"
        package.parent.mkdir(parents=True)
        package.write_bytes(b"native dependency fixture")
        original_time = 1600000000123456700
        os.utime(package, ns=(original_time, original_time))
        expected_time = package.stat().st_mtime_ns
        proxy = SimpleNamespace(Popen=lambda *a, **k: SimpleNamespace(pid=112233), STDOUT=subprocess.STDOUT,
                                CREATE_NO_WINDOW=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        with patch("workboard.dispatch.subprocess", proxy):
            first = launch(self.root, self.plan, self.tasks, self.board, "T1")
            worktree = Path(first["worktree"])
            destination = worktree / ".tools" / "nuget-packages"
            copied = destination / package.relative_to(source)
            self.assertNotEqual(source.resolve(), destination.resolve())
            self.assertEqual({"source": str(source.resolve()), "copied": True}, first["dependency_seed"])
            self.assertEqual(package.read_bytes(), copied.read_bytes())
            self.assertEqual(expected_time, copied.stat().st_mtime_ns)
            first_run = Path(first["prompt"]).parent
            self.assertEqual(first, read_json(first_run / "request.json"))
            copied.write_bytes(b"existing task dependency")
            task_time = original_time + 1000000000
            os.utime(copied, ns=(task_time, task_time))
            task_time = copied.stat().st_mtime_ns
            package.write_bytes(b"updated dependency seed")
            (package.parent / "new-seed-file.txt").write_text("seed only", encoding="utf-8")
            write_json(first_run / "exit.json", {
                "exit_code": 1, "timed_out": False, "worktree": first["worktree"], "base": first["base"]
            })
            self.board.recover("T1", "coordinator", "fixture wrapper was never started")
            resumed = launch(self.root, self.plan, self.tasks, self.board, "T1", resume=True)
            self.assertEqual(first["worktree"], resumed["worktree"])
            self.assertEqual({"source": str(source.resolve()), "copied": False}, resumed["dependency_seed"])
            self.assertEqual(b"existing task dependency", copied.read_bytes())
            self.assertEqual(task_time, copied.stat().st_mtime_ns)
            self.assertFalse((copied.parent / "new-seed-file.txt").exists())
            self.assertEqual(first, read_json(first_run / "request.json"))
            self.assertEqual(resumed, read_json(Path(resumed["prompt"]).parent / "request.json"))

    def test_recovered_resume_retains_draft_and_original_receipts(self):
        proxy = SimpleNamespace(Popen=lambda *a, **k: SimpleNamespace(pid=112233), STDOUT=subprocess.STDOUT,
                                CREATE_NO_WINDOW=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        with patch("workboard.dispatch.subprocess", proxy):
            first = launch(self.root, self.plan, self.tasks, self.board, "T1")
            old_run = Path(first["prompt"]).parent
            first = {key: value for key, value in first.items() if key not in ("model", "reasoning_effort")}
            first["command"] = first["command"][:2] + first["command"][6:]
            write_json(old_run / "request.json", first)
            self.board.db.execute("UPDATE claims SET details=? WHERE task='T1'", (json.dumps(first),))
            original_request = (old_run / "request.json").read_bytes()
            draft = Path(first["worktree"]) / "source.txt"
            draft.write_text("preserved worker draft", encoding="utf-8")
            with self.assertRaises(ValueError):
                launch(self.root, self.plan, self.tasks, self.board, "T1", resume=True)
            self.board.recover("T1", "coordinator", "fixture wrapper was never started")
            epoch = self.board.claims()["T1"]["epoch"]
            with self.assertRaises(ValueError):
                launch(self.root, self.plan, self.tasks, self.board, "T1", resume=True)
            self.assertEqual(epoch, self.board.claims()["T1"]["epoch"])
            exit_receipt = {"exit_code": 1, "timed_out": False, "worktree": first["worktree"], "base": first["base"]}
            write_json(old_run / "exit.json", {**exit_receipt, "base": "wrong checkout"})
            with self.assertRaises(ValueError):
                launch(self.root, self.plan, self.tasks, self.board, "T1", resume=True)
            self.assertEqual(epoch, self.board.claims()["T1"]["epoch"])
            write_json(old_run / "exit.json", exit_receipt)
            self.tasks["T1"]["title"] = "changed task contract"
            with self.assertRaises(ValueError):
                launch(self.root, self.plan, self.tasks, self.board, "T1", resume=True)
            self.tasks["T1"]["title"] = "one"
            original_exit = (old_run / "exit.json").read_bytes()
            resumed = launch(self.root, self.plan, self.tasks, self.board, "T1", resume=True)
            self.assertGreater(resumed["claim"]["epoch"], epoch)
            self.assertEqual(first["worktree"], resumed["worktree"])
            self.assertEqual(first["base"], resumed["base"])
            self.assertEqual(first["git_dir"], resumed["git_dir"])
            self.assertEqual("gpt-6.1-sol", resumed["model"])
            self.assertEqual("high", resumed["reasoning_effort"])
            self.assertEqual("gpt-6.1-sol", resumed["command"][resumed["command"].index("--model") + 1])
            self.assertIn('model_reasoning_effort="high"', resumed["command"])
            authorized = [resumed["command"][index + 1] for index, argument in enumerate(resumed["command"])
                          if argument == "--add-dir"]
            self.assertEqual([first["shared_write_dir"], first["git_dir"]], authorized)
            self.assertEqual(1, resumed["resumed_from"])
            self.assertNotEqual(first["prompt"], resumed["prompt"])
            self.assertEqual(first, read_json(old_run / "request.json"))
            self.assertEqual(original_request, (old_run / "request.json").read_bytes())
            self.assertEqual(original_exit, (old_run / "exit.json").read_bytes())
            self.assertEqual(1, read_json(old_run / "exit.json")["exit_code"])
            self.assertEqual("preserved worker draft", draft.read_text(encoding="utf-8"))
            self.assertEqual(resumed, read_json(Path(resumed["prompt"]).parent / "request.json"))
            resumed_run = Path(resumed["prompt"]).parent
            write_json(resumed_run / "exit.json", exit_receipt)
            self.board.recover("T1", "coordinator", "second fixture wrapper was never started")
            again = launch(self.root, self.plan, self.tasks, self.board, "T1", resume=True)
            self.assertEqual(first["worktree"], again["worktree"])
            self.assertEqual(first["git_dir"], again["git_dir"])
            again_authorized = [again["command"][index + 1] for index, argument in enumerate(again["command"])
                                if argument == "--add-dir"]
            self.assertEqual(authorized, again_authorized)
            self.assertEqual(1, again["checkout_epoch"])
            self.assertEqual(resumed["claim"]["epoch"], again["resumed_from"])
            self.assertEqual(resumed, read_json(resumed_run / "request.json"))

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

    def test_task_environment_is_applied_to_the_actual_child_process(self):
        run = self.root / "environment"
        run.mkdir()
        (run / "prompt.txt").write_text("environment transport probe", encoding="utf-8")
        probe = "workboard task environment"
        environment = {"WORKBOARD_TASK_PROBE": probe,
                       "NUGET_PACKAGES": str(self.root / ".tools" / "nuget-packages"),
                       "NUGET_HTTP_CACHE_PATH": str(self.board.path.parent / "workboard-dependency-http")}
        write_json(run / "request.json", {
            "command": [sys.executable, "-c", "import os; expected = " + repr(environment)
                        + "; assert all(os.environ[key] == value for key, value in expected.items()); "
                        + "print('environment assertion passed')"],
            "environment": environment, "prompt": str(run / "prompt.txt"),
            "timeout_seconds": 10, "worktree": str(self.root), "base": "fixture"
        })
        subprocess.run([sys.executable, str(REPO / "scripts/worker_process.py"), str(run)], check=True, timeout=15)
        self.assertEqual(0, read_json(run / "exit.json")["exit_code"])
        self.assertIn("environment assertion passed", (run / "events.jsonl").read_text())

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

    def test_timeout_receipt_cannot_be_submitted_even_if_child_exited_zero(self):
        token = self.board.claim(self.plan, self.tasks, "T1", "worker")
        details = json.dumps({"worktree": str(self.root)})
        self.board.db.execute("UPDATE claims SET details=? WHERE task='T1'", (details,))
        run = self.board.path.parent / "workboard-runs" / ("T1-" + str(token["epoch"]))
        write_json(run / "exit.json", {"exit_code": 0, "timed_out": True})
        result = poll(self.board, "T1")
        self.assertEqual("returned", result["state"])
        self.assertEqual("blocked", self.board.claims()["T1"]["state"])
