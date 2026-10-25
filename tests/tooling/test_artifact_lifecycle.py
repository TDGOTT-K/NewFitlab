"""Pure lifecycle contract checks: no temporary trees, registry writes or host cleanup."""
import copy
import json
from pathlib import Path
import runpy
import subprocess
import sys
import unittest

MODEL = runpy.run_path(str(Path(__file__).resolve().parents[2] / "tools/artifact_lifecycle.py"))


def registration(**overrides):
    values = dict(owner="newfitlab-808", run="issue890-model", artifact_id="new-artifact-1",
                  path="E:/AO-Scratch-NewFitlab/engine/temp/newfitlab-808/issue890-model/new-artifact-1",
                  category="temporary", regeneration="Recreate from the pinned disposable producer input",
                  created_utc=100, retain_until_utc=200,
                  writer={"lease": "owned-lease", "pid": 123, "startedUtcTicks": 456}, references=[],
                  identity={"device": "e", "fileId": "1234"})
    return MODEL["create"](**(values | overrides))


class ArtifactLifecycleTests(unittest.TestCase):
    def test_new_active_writer_never_expires_or_infers_process_death(self):
        record = registration()
        before = copy.deepcopy(record)
        for now in (100, 200, 999999999):
            result = MODEL["decision"](record, now)
            self.assertFalse(result["candidate"])
            self.assertFalse(result["deletionAuthority"])
            self.assertEqual("active-writer", result["reason"])
        self.assertEqual(before, record)

    def test_close_deadline_and_repeat_run_idempotence(self):
        active = registration()
        closed = MODEL["transition"](active, "owned-lease", "close", outcome="success")
        self.assertEqual("active", active["state"])
        self.assertEqual(closed, MODEL["transition"](closed, "owned-lease", "close", outcome="success"))
        self.assertFalse(MODEL["decision"](closed, 199)["candidate"])
        self.assertTrue(MODEL["decision"](closed, 200)["candidate"])
        self.assertFalse(MODEL["decision"](closed, 200)["deletionAuthority"])

    def test_explicit_references_require_lease_and_explicit_release(self):
        record = registration(references=["TDGOTT-K/NewFitlab#890"])
        closed = MODEL["transition"](record, "owned-lease", "close", outcome="success")
        self.assertEqual("explicit-reference", MODEL["decision"](closed, 999)["reason"])
        same = MODEL["transition"](closed, "owned-lease", "reference", reference=record["references"][0])
        self.assertEqual(closed, same)
        released = MODEL["transition"](same, "owned-lease", "dereference", reference=record["references"][0])
        self.assertTrue(MODEL["decision"](released, 999)["candidate"])
        self.assertEqual(released, MODEL["transition"](released, "owned-lease", "dereference",
                                                     reference=record["references"][0]))
        with self.assertRaisesRegex(ValueError, "lease mismatch"):
            MODEL["transition"](closed, "other-lease", "dereference", reference=record["references"][0])

    def test_failure_evidence_cannot_be_reclassified_by_closing_again(self):
        failed = MODEL["transition"](registration(), "owned-lease", "close", outcome="failed")
        self.assertEqual("unresolved-failed-run", MODEL["decision"](failed, 999)["reason"])
        with self.assertRaisesRegex(ValueError, "cannot be rewritten"):
            MODEL["transition"](failed, "owned-lease", "close", outcome="success")

    def test_unknown_historical_categories_and_malformed_records_reject(self):
        for category in ("raw", "diagnostics", "source", "sdk", "sde", "oracle", "oldnettrace", "unknown"):
            with self.subTest(category=category), self.assertRaises(ValueError):
                registration(category=category)
        for overrides in ({"regeneration": ""}, {"retain_until_utc": 99}, {"created_utc": True},
                          {"references": ["same", "same"]}, {"references": [str(i) for i in range(33)]},
                          {"path": "E:/root/../historical"}, {"path": "relative"}, {"owner": "../legacy"}):
            with self.subTest(overrides=overrides), self.assertRaises(ValueError):
                registration(**overrides)
        for overrides in ({"schemaVersion": "old"}, {"outcome": "success"}, {"extra": True}):
            with self.assertRaises(ValueError):
                MODEL["decision"](registration() | overrides, 999)

    def test_json_request_roundtrip_is_metadata_not_physical_acceptance(self):
        original = registration()
        closed = MODEL["request"](json.loads(json.dumps({"operation": "close", "record": original,
                                                       "lease": "owned-lease", "outcome": "success"})))
        result = MODEL["request"]({"operation": "decide", "record": closed, "nowUtc": 200})
        self.assertEqual((True, False), (result["candidate"], result["deletionAuthority"]))
        self.assertEqual(original["path"], result["path"])

    def test_actual_stdio_boundary_is_bounded_and_rejects_unknown_records(self):
        command = [sys.executable, "-B", str(Path(MODEL["__file__"]))]
        payload = json.dumps({"operation": "decide", "record": registration(), "nowUtc": 999})
        result = subprocess.run(command, input=payload, text=True, capture_output=True, timeout=10)
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual("active-writer", json.loads(result.stdout)["reason"])
        for payload in ("{}", "null", "{" + " " * MODEL["MAX_REQUEST_BYTES"],
                        json.dumps({"operation": "decide", "record": {}, "nowUtc": 999})):
            result = subprocess.run(command, input=payload, text=True, capture_output=True, timeout=10)
            self.assertEqual(2, result.returncode)
            self.assertEqual("", result.stdout)
            self.assertIn("error", json.loads(result.stderr))


if __name__ == "__main__":
    unittest.main()
