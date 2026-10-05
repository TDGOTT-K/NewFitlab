import json
import os
from unittest.mock import patch

from support import BoardCase
from workboard.model import write_json
from workboard.throughput import flow_metrics


class ThroughputTests(BoardCase):
    def worker(self, name, task="T1", epoch=1, start=1000, duration=600, kind=None, exact=True):
        directory = self.board.path.parent / "workboard-runs" / name
        request = {"task": task, "claim": {"epoch": epoch}, "started": start - 90}
        if kind is not None:
            request["task_spec"] = {"work_kind": kind}
        result = {"exit_code": 0, "seconds": duration}
        if exact:
            result.update(wrapper_started=start, wrapper_finished=start + duration)
        write_json(directory / "request.json", request)
        write_json(directory / "exit.json", result)
        return directory

    def validation(self, receipt_name, **record):
        path = self.board.path.parent / "validation/runs" / (receipt_name + ".json")
        write_json(path, record)
        return path

    def metrics(self, now=2200, minutes=20):
        return flow_metrics(self.root, self.tasks, self.board, hours=minutes / 60, now=now)

    def test_overlapping_process_minutes_and_wall_integral_are_distinct(self):
        self.worker("one", start=1000, duration=600, kind="implementation")
        self.worker("two", task="T2", start=1300, duration=600, kind="reference")
        result = self.metrics()["workers"]
        concurrency = result["concurrency"]
        self.assertEqual(2, concurrency["peak"])
        self.assertEqual(1, concurrency["mean_over_window"])
        self.assertEqual(20, concurrency["process_minutes"])
        self.assertEqual(15, concurrency["occupied_wall_minutes"])
        self.assertEqual({"0": 5, "1": 10, "2": 5}, concurrency["wall_minutes_by_concurrency"])
        self.assertEqual(10, result["process_minutes_by_work_kind"]["implementation"])
        self.assertEqual(10, result["process_minutes_by_work_kind"]["reference"])

    def test_clipping_and_disjoint_boundary_do_not_create_concurrency(self):
        self.worker("left", start=500, duration=600, kind="implementation")
        self.worker("right", task="T2", start=1100, duration=1800, kind="tooling")
        self.worker("past", task="T1", epoch=2, start=0, duration=500)
        result = self.metrics()["workers"]
        self.assertEqual(1, result["concurrency"]["peak"])
        self.assertEqual(20, result["concurrency"]["process_minutes"])
        self.assertEqual(round(100 / 60, 6), result["process_minutes_by_work_kind"]["implementation"])
        self.assertEqual(2, len(result["runs"]))

    def test_frozen_kind_wins_then_current_then_unknown(self):
        self.tasks["T1"]["work_kind"] = "reference"
        self.worker("frozen", start=1000, duration=60, kind="implementation")
        self.worker("current", epoch=2, start=1100, duration=60)
        self.worker("unknown", task="T2", start=1200, duration=60)
        self.worker("invalid", task="T2", epoch=2, start=1300, duration=60, kind="invented")
        result = self.metrics()["workers"]
        self.assertEqual({"implementation": 1, "reference": 1, "tooling": 0, "unknown": 2},
                         result["process_minutes_by_work_kind"])
        self.assertEqual(["current_task", "request.task_spec", "request.task_spec", "current_task"],
                         [r["kind_source"] for r in result["runs"]])

    def test_legacy_preflight_alignment_is_approximate_and_mtime_is_ignored(self):
        directory = self.worker("legacy", start=1200, duration=300, exact=False)
        request = json.loads((directory / "request.json").read_text())
        request["preflight"] = {"passed": True, "receipt": str(directory / "preflight/result.json")}
        write_json(directory / "request.json", request)
        write_json(directory / "preflight/result.json", {"passed": True, "finished": 1200})
        os.utime(directory / "exit.json", (999999, 999999))
        result = self.metrics()["workers"]
        self.assertEqual("approximate", result["runs"][0]["timing"])
        self.assertEqual(1200, result["runs"][0]["start"])
        self.assertEqual(1500, result["runs"][0]["end"])
        self.assertEqual(5, result["approximate_process_minutes_by_work_kind"]["unknown"])
        self.assertEqual(0, result["exact_process_minutes_by_work_kind"]["unknown"])

    def test_exit_wrapper_timestamp_has_priority_over_request_and_preflight(self):
        directory = self.worker("exact", start=1200, duration=300)
        request = json.loads((directory / "request.json").read_text())
        request.update(wrapper_started=500, preflight={"passed": True})
        write_json(directory / "request.json", request)
        result = self.metrics()["workers"]["runs"][0]
        self.assertEqual("exact", result["timing"])
        self.assertEqual(1200, result["start"])

    def test_missing_exit_and_paused_claim_never_imply_live_or_success(self):
        token = self.board.claim(self.plan, self.tasks, "T1", "worker")
        self.board.recover("T1", "coordinator", "Stopped and inspected")
        directory = self.board.path.parent / "workboard-runs/missing"
        write_json(directory / "request.json", {"task": "T1", "claim": {"epoch": token["epoch"] + 1},
                                              "started": 1000, "wrapper_pid": os.getpid()})
        result = self.metrics()
        self.assertEqual(0, result["workers"]["concurrency"]["process_minutes"])
        self.assertEqual("exit_missing", result["workers"]["runs"][0]["state"])
        self.assertEqual("released", result["workers"]["runs"][0]["claim_state"])
        self.assertEqual(1, result["coverage"]["counts"]["worker_exit_missing"])

    def test_non_model_exit_contributes_no_worker_minutes(self):
        directory = self.worker("preflight-failure")
        write_json(directory / "exit.json", {"model_started": False, "exit_code": 125, "error": "restore"})
        result = self.metrics()["workers"]
        self.assertEqual(0, result["concurrency"]["process_minutes"])
        self.assertEqual("not_started", result["runs"][0]["state"])
        self.assertIsNone(result["runs"][0]["window_process_minutes"])

    def test_duplicate_run_identity_is_counted_once(self):
        self.worker("one", start=1000, duration=600)
        self.worker("copy", start=1000, duration=600)
        result = self.metrics()
        self.assertEqual(10, result["workers"]["concurrency"]["process_minutes"])
        self.assertEqual(1, result["workers"]["concurrency"]["peak"])
        self.assertEqual(1, result["coverage"]["counts"]["duplicate_worker_identity"])

    def test_incomplete_preflight_and_missing_request_have_unknown_time(self):
        directory = self.worker("preflight", exact=False)
        request = json.loads((directory / "request.json").read_text())
        request["preflight"] = {"passed": True}
        write_json(directory / "request.json", request)
        other = self.worker("missing-request", task="T2", exact=False)
        (other / "request.json").unlink()
        result = self.metrics()
        self.assertEqual(0, result["workers"]["concurrency"]["process_minutes"])
        self.assertEqual(2, result["workers"]["counts"]["unknown"])
        self.assertEqual(2, result["coverage"]["counts"]["worker_time_unknown"])

    def test_conflicting_exact_receipts_do_not_become_arbitrary_duration(self):
        self.worker("one", start=1100, duration=600)
        self.worker("conflict", start=1200, duration=600)
        result = self.metrics()
        self.assertEqual(0, result["workers"]["concurrency"]["process_minutes"])
        self.assertEqual("conflicting_receipts", result["workers"]["runs"][0]["state"])
        self.assertEqual(1, result["coverage"]["counts"]["conflicting_worker_identity"])

    def test_bad_typed_fields_are_reported_without_crashing(self):
        directory = self.worker("bad-fields")
        write_json(directory / "request.json", {"task": {"invalid": True}, "task_spec": {"work_kind": []}})
        self.validation("bad-fields", requested=1500, acquired=1400, finished=1600, state="finished")
        result = self.metrics()
        self.assertEqual("unknown", result["workers"]["runs"][0]["work_kind"])
        self.assertEqual(1, result["coverage"]["counts"]["validation_invalid_time"])
        self.assertEqual(0, result["validation"]["run"]["process_minutes"])

    def test_missing_outcome_and_overflow_timestamp_are_unknown(self):
        directory = self.worker("overflow", start=1200)
        write_json(directory / "exit.json", {"wrapper_started": 10 ** 400, "seconds": 60, "exit_code": False})
        result = self.metrics()
        self.assertEqual("returned_outcome_unknown", result["workers"]["runs"][0]["state"])
        self.assertEqual("approximate", result["workers"]["runs"][0]["timing"])
        self.assertEqual(1, result["coverage"]["counts"]["worker_outcome_unknown"])
        with self.assertRaises(ValueError):
            flow_metrics(self.root, self.tasks, self.board, hours=1e308, now=2200)

    def test_validation_overlap_and_unknown_open_duration(self):
        self.validation("one", requested=900, acquired=1300, finished=1600, state="finished", name="dotnet")
        self.validation("two", requested=1100, acquired=1500, finished=1800, state="finished", error="failed")
        self.validation("waiting", requested=1200, state="waiting", pid=os.getpid())
        self.validation("running", requested=1200, acquired=1700, state="running", pid=os.getpid())
        result = self.metrics()["validation"]
        self.assertEqual(3, result["wait"]["peak"])
        self.assertEqual(1200 / 60, result["wait"]["process_minutes"])
        self.assertAlmostEqual(700 / 60, result["wait"]["occupied_wall_minutes"], places=5)
        self.assertEqual(10, result["run"]["process_minutes"])
        self.assertEqual(1, result["counts"]["waiting"])
        self.assertEqual(1, result["counts"]["running"])
        self.assertEqual(1, result["counts"]["failed"])
        self.assertEqual(1, result["counts"]["finished_result_unknown"])
        self.assertEqual(1, result["counts"]["wait_time_unknown"])
        self.assertEqual(1, result["counts"]["run_time_unknown"])

    def test_validation_run_identity_is_deduplicated(self):
        record = {"id": "same-run", "requested": 1000, "acquired": 1100, "finished": 1700,
                  "state": "finished", "passed": True}
        self.validation("original", **record)
        self.validation("copy", **record)
        result = self.metrics()
        self.assertEqual(1, result["validation"]["counts"]["finished"])
        self.assertEqual(10, result["validation"]["run"]["process_minutes"])
        self.assertEqual(1, result["coverage"]["counts"]["duplicate_validation_identity"])

    def test_review_exact_return_proxy_and_unknown_age(self):
        self.worker("return", start=1000, duration=600)
        self.board.db.execute("INSERT INTO claims VALUES (?,?,?,?,?,?)", ("T1", "worker", 1, "submitted", 9999,
                                                                        json.dumps({"submitted_at": 1700})))
        self.board.db.execute("INSERT INTO claims VALUES (?,?,?,?,?,?)", ("T2", "worker", 1, "submitted", 9999, "{}"))
        exact = self.metrics()["review_queue"]
        self.assertEqual(2, exact["count"])
        self.assertAlmostEqual(500 / 60, exact["tasks"][0]["age_minutes"], places=5)
        self.assertEqual("submitted_at", exact["tasks"][0]["age_source"])
        self.assertEqual(1, exact["age_unknown"])
        self.board.db.execute("UPDATE claims SET details='{}' WHERE task='T1'")
        proxy = self.metrics()["review_queue"]["tasks"][0]
        self.assertEqual(10, proxy["age_minutes"])
        self.assertEqual("returned_proxy", proxy["age_source"])

    def test_submission_time_table_wins_and_legacy_database_is_supported(self):
        self.board.db.execute("CREATE TABLE IF NOT EXISTS submission_times "
                              "(task TEXT, epoch INTEGER, submitted REAL, PRIMARY KEY(task,epoch))")
        self.board.db.execute("INSERT INTO claims VALUES (?,?,?,?,?,?)", ("T1", "worker", 1, "submitted", 9999,
                                                                        json.dumps({"submitted_at": 1700})))
        self.board.db.execute("INSERT INTO submission_times VALUES ('T1',1,1600)")
        self.assertEqual(10, self.metrics()["review_queue"]["tasks"][0]["age_minutes"])
        self.board.db.execute("DROP TABLE submission_times")
        self.assertAlmostEqual(500 / 60, self.metrics()["review_queue"]["tasks"][0]["age_minutes"], places=5)

    def test_malformed_records_and_explicit_scan_limits_are_reported(self):
        directory = self.worker("bad")
        (directory / "request.json").write_text("{broken", encoding="utf-8")
        write_json(directory / "exit.json", {"exit_code": 0, "seconds": -20})
        self.validation("malformed", requested={"bad": "timestamp"}, state={"bad": "state"})
        self.validation("extra", requested=1100, finished=1200, state="not_started", error="timeout")
        with patch("workboard.throughput.MAX_RECORDS", 1), patch("workboard.throughput.MAX_WARNINGS", 1):
            result = self.metrics()
        self.assertTrue(result["coverage"]["scan_truncated"]["validation"])
        self.assertTrue(result["coverage"]["warnings_truncated"])
        self.assertEqual(1, len(result["warnings"]))
        self.assertGreaterEqual(result["coverage"]["counts"]["invalid_receipt"], 1)
        self.assertEqual(0, result["workers"]["concurrency"]["process_minutes"])

    def test_linked_checkout_uses_common_git_receipts_and_does_not_write(self):
        self.worker("shared", start=1000, duration=60)
        linked = self.root / ".worktrees/linked"
        self.git("worktree", "add", "--detach", str(linked), "HEAD")
        before = self.board.db.total_changes
        receipts = list((self.board.path.parent / "workboard-runs").rglob("*.json"))
        data = {p: (p.read_bytes(), p.stat().st_mtime_ns) for p in receipts}
        result = flow_metrics(linked, self.tasks, self.board, hours=1, now=2200)
        self.assertEqual(1, result["workers"]["concurrency"]["process_minutes"])
        self.assertEqual(before, self.board.db.total_changes)
        self.assertEqual(data, {p: (p.read_bytes(), p.stat().st_mtime_ns) for p in receipts})
