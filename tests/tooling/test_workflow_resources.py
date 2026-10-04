import os
import subprocess
import sys
import time
from pathlib import Path

from support import BoardCase, REPO
from workboard.model import write_json
from workboard.probes import run_probe
from workboard.resources import ValidationSlot, validation_activity


class WorkflowResourceTests(BoardCase):
    def linked(self):
        path = self.root / ".worktrees/independent"
        self.git("worktree", "add", "--detach", str(path), "HEAD")
        return path

    def test_light_work_can_run_while_heavy_slot_is_occupied_in_another_checkout(self):
        linked = self.linked()
        with ValidationSlot(self.root, "full", "heavy", 0):
            result = run_probe(linked, [sys.executable, "-c", "print('independent probe')"], 10)
            self.assertTrue(result["passed"])
            self.assertFalse(result["acceptance_evidence"])
            self.assertFalse((linked / "evidence").exists())
            with self.assertRaises(TimeoutError):
                with ValidationSlot(linked, "full", "heavy", 0):
                    self.fail("Two heavy suites acquired the same resource")
            with self.assertRaises(TimeoutError):
                with ValidationSlot(self.root, "light", "light", 0):
                    self.fail("Same checkout must not build concurrently")

    def test_waiting_is_visible_and_os_release_wakes_a_real_child(self):
        linked = self.linked()
        code = ("import sys;sys.path.insert(0,sys.argv[1]);"
                "from workboard.resources import ValidationSlot;"
                "from pathlib import Path;"
                "s=ValidationSlot(sys.argv[2],'child','heavy',8);"
                "s.__enter__();Path(sys.argv[3]).write_text('acquired');s.__exit__(None,None,None)")
        marker = self.root / "acquired.txt"
        child = None
        try:
            with ValidationSlot(self.root, "parent", "heavy", 0):
                child = subprocess.Popen([sys.executable, "-c", code, str(REPO / "scripts"), str(linked), str(marker)])
                deadline = time.monotonic() + 5
                while time.monotonic() < deadline:
                    waiting = [r for r in validation_activity(self.root) if r["name"] == "child"]
                    if waiting and waiting[0]["waiting_for"] == "heavy":
                        break
                    time.sleep(0.05)
                self.assertTrue(waiting)
                self.assertEqual("waiting", waiting[0]["state"])
                self.assertFalse(marker.exists())
            self.assertEqual(0, child.wait(timeout=8))
            self.assertEqual("acquired", marker.read_text())
        finally:
            if child and child.poll() is None:
                child.kill()
                child.wait()

    def test_probe_failure_timeout_and_empty_trx_never_become_acceptance(self):
        failure = run_probe(self.root, [sys.executable, "-c", "raise SystemExit(7)"], 10)
        self.assertFalse(failure["passed"])
        self.assertEqual(7, failure["execution"]["exit_code"])
        timeout = run_probe(self.root, [sys.executable, "-c", "import time; time.sleep(10)"], 1)
        self.assertFalse(timeout["passed"])
        self.assertTrue(timeout["execution"]["timed_out"])
        empty = run_probe(self.root, [sys.executable, "-c", "print('no tests')"], 10, require_trx=True)
        self.assertFalse(empty["passed"])
        with self.assertRaises(ValueError):
            run_probe(self.root, ["dotnet", "test", "NEngine.slnx"], 10)

    def test_orphan_child_is_not_silently_replaced(self):
        slot = ValidationSlot(self.root, "orphan", "heavy", 0)
        slot.data.update(pid=2147483647, child_pid=os.getpid(), state="running")
        slot.save()
        with self.assertRaisesRegex(ValueError, "still runs"):
            with ValidationSlot(self.root, "next", "heavy", 0):
                self.fail("Live child was ignored")
        slot.data.update(state="finished")
        write_json(slot.path, slot.data)
