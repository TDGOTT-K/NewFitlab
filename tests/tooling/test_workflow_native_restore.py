"""Real SDK restore must drain worker nodes before prepare or model startup succeeds."""
import ctypes
import json
import os
import subprocess
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import Mock, patch

from support import BoardCase, REPO
from workboard.dispatch import launch
from workboard.environment import prepare_environment, sdk_executable, stored_environment
from workboard.model import read_json, write_json
from workboard.resources import ValidationSlot
from workboard.windows_job import WindowsJob, get_event, job_active


PROJECT = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>
  </PropertyGroup>
</Project>
"""
class WorkflowNativeRestoreTests(BoardCase):
    def setUp(self):
        super().setUp()
        self.assertEqual("nt", os.name, "Native SDK/job regression requires Windows")
        self.sdk, version = sdk_executable(REPO)
        write_json(self.root / "global.json", {"sdk": {"version": version, "rollForward": "disable"}})
        (self.root / ".gitignore").write_text(".tools/\n.worktrees/\nevidence/\nobj/\nbin/\n*.pid\n")
        projects = []
        for index in range(4):
            directory = self.root / ("Native" + str(index))
            directory.mkdir()
            project = directory / (directory.name + ".csproj")
            project.write_text(PROJECT, encoding="utf-8")
            write_json(directory / "packages.lock.json", {"version": 1, "dependencies": {"net10.0": {}}})
            projects.append('<Project Path="' + project.relative_to(self.root).as_posix() + '" />')
        (self.root / "NEngine.slnx").write_text("<Solution>" + "".join(projects) + "</Solution>")
        self.git("add", ".")
        self.git("commit", "-qm", "native locked restore fixture")
        self.observed = []
        self.native_pids = set()

    def observe_event(self, port, message, key, pointer, timeout):
        result = self.original_get_event(port, message, key, pointer, timeout)
        if result and ctypes.cast(message, ctypes.POINTER(ctypes.c_ulong)).contents.value == 6:
            # JOB_OBJECT_MSG_NEW_PROCESS is an actual member of the isolated native restore tree.
            self.native_pids.add(ctypes.cast(pointer, ctypes.POINTER(ctypes.c_void_p)).contents.value)
        return result

    def observe_wait(self, job, timeout):
        code = self.original_wait(job, timeout)
        self.assertFalse(job_active(job.name), "Native restore returned with active job members")
        self.observed.append((job.pid, job.name, code))
        return code

    def run_without_shell_configuration(self, action):
        environment = dict(os.environ)
        environment.pop("MSBUILDDISABLENODEREUSE", None)
        self.original_wait = WindowsJob.wait
        self.original_get_event = get_event

        def wait(job, timeout):
            return self.observe_wait(job, timeout)

        with patch.dict(os.environ, environment, clear=True), patch.object(WindowsJob, "wait", wait), \
                patch("workboard.windows_job.get_event", self.observe_event):
            try:
                result = action()
            except BaseException:
                # The fixture is temporary; retain native failure output in the enclosing probe/suite log.
                for path in self.root.rglob("restore.log"):
                    print(str(path), flush=True)
                    print(path.read_text(encoding="utf-8-sig", errors="replace"), flush=True)
                    receipt = read_json(path.with_name("result.json"))
                    print(json.dumps({key: receipt.get(key) for key in
                                      ("restore", "lock_files_unchanged", "error", "error_type")}), flush=True)
                raise
            self.assertNotIn("MSBUILDDISABLENODEREUSE", os.environ)
        return result

    def assert_native_restore(self, receipt, checkout):
        self.assertTrue(receipt["passed"])
        self.assertEqual(0, receipt["restore"]["exit_code"])
        self.assertFalse(receipt["restore"]["timed_out"])
        self.assertTrue(receipt["lock_files_unchanged"])
        self.assertEqual("1", receipt["environment"]["MSBUILDDISABLENODEREUSE"])
        self.assertIn("--locked-mode", receipt["command"])
        self.assertIn("--no-cache", receipt["command"])
        self.assertIn("--disable-parallel", receipt["command"])
        self.assertNotIn("-p:NuGetAudit=false", receipt["command"])
        root_pid, job_name, code = self.observed[-1]
        self.assertEqual(0, code)
        self.assertIn(root_pid, self.native_pids)
        self.assertGreater(len(self.native_pids), 1, "Fixture did not exercise multiple native SDK processes")
        self.assertTrue(self.native_pids - {root_pid}, "Only the root ran; this does not prove node drainage")
        self.assertFalse(job_active(job_name))
        self.assertEqual("1", stored_environment(checkout)["MSBUILDDISABLENODEREUSE"])
        with ValidationSlot(checkout, "native-restore-successor", "light", 0):
            self.assertFalse(job_active(job_name))

    def test_default_prepare_drains_native_msbuild_nodes_without_shell_variable(self):
        result = self.run_without_shell_configuration(
            lambda: prepare_environment(self.root, self.root, {"references": False}))
        self.assert_native_restore(result, self.root)

    def test_launch_preflight_drains_nodes_and_seals_worker_environment_without_shell_variable(self):
        self.plan["worker_environment"] = {"references": False}

        def start(command, **kwargs):
            preflight = read_json(Path(command[-1]) / "preflight/result.json")
            self.assertTrue(preflight["passed"], "Model start preceded successful real preflight")
            self.assertFalse(job_active(self.observed[-1][1]))
            return SimpleNamespace(pid=112233)

        model = Mock(side_effect=start)
        proxy = SimpleNamespace(Popen=model, STDOUT=subprocess.STDOUT,
                                CREATE_NO_WINDOW=subprocess.CREATE_NO_WINDOW)
        with patch("workboard.dispatch.subprocess", proxy):
            request = self.run_without_shell_configuration(
                lambda: launch(self.root, self.plan, self.tasks, self.board, "T1"))
        model.assert_called_once()
        run = Path(request["prompt"]).parent
        receipt = read_json(run / "preflight/result.json")
        self.assert_native_restore(receipt, Path(request["worktree"]))
        self.assertTrue(request["preflight"]["passed"])
        self.assertEqual("1", request["environment"]["MSBUILDDISABLENODEREUSE"])
        self.assertEqual(request, json.loads(self.board.claims()["T1"]["details"]))
