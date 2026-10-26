"""No-write fake-provider/clock checks of the actual cleanup admission page reader."""
import asyncio
import copy
from pathlib import Path
import runpy
import time
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
evidence = runpy.run_path(str(ROOT / "tools/cleanup-evidence.py"))
reader = runpy.run_path(str(ROOT / "tools/cleanup_provider.py"))
STEP = reader["provider_step"]
CANDIDATE = "D:/AI/Temp/worker-issue81-validation"


def connection(kind, records=(), more=False):
    return {"data": {"repository": {kind: {
        "nodes": list(records), "pageInfo": {"hasNextPage": more, "endCursor": "next"}}}}}


class AdmissionPages(unittest.TestCase):
    def setUp(self):
        self.calls = []
        self.request = dict(PassId="pass", Step=0, Candidate=CANDIDATE, Cursor=None, StatePath="unused",
                            Snapshot={"Sessions": [{"id": "worker", "isTerminated": True,
                                                    "projectId": "p", "issueId": "81"}]},
                            MaxCalls=64, MaxEntries=10000, MaxReadBytes=8 * 1024**3,
                            DeadlineUtcMs=(time.time() + 15) * 1000)

    def fetch(self, args, deadline, usage, maximum):
        self.calls.append(args)
        self.assertLessEqual(deadline - 100, 15.01)
        usage["ReadBytes"] += 10
        self.assertLessEqual(usage["ReadBytes"], maximum)
        if args[0] != "graphql":
            if "issues/81?" not in args[0] and args[0].endswith("issues/81"):
                return {"state": "closed"}
            if "&page=1" in args[0]:
                return [{"html_url": "first", "body": "safe"}] * 100
            return [{"html_url": "second", "body": self.last_body}]
        kind = "pullRequests" if "pullRequests(" in args[2] else "issues"
        record = {"number": 610, "url": "issue", "title": "safe", "body": "safe",
                  "comments": {"nodes": [], "pageInfo": {"hasNextPage": True}}}
        return connection(kind, [record] if kind == "issues" else [])

    def step(self, fetch=None, clock=lambda: 100):
        return STEP(self.request, lambda _state: {"p": "owner/repo"}, evidence["owner_issues"],
                    evidence["referenced"], fetch=fetch or self.fetch, clock=clock)

    def advance(self, result):
        self.assertFalse(result["StopParent"])
        self.assertFalse(result["Complete"])
        self.assertEqual(result["State"], "pending")
        for key, limit in (("ApiCalls", "MaxCalls"), ("Entries", "MaxEntries"), ("ReadBytes", "MaxReadBytes")):
            self.request[limit] -= result["Usage"][key]
        self.request["Cursor"] = result["Cursor"]
        self.request["Step"] += 1

    def test_page_one_pending_then_page_two_resume_and_only_full_traversal_closes(self):
        self.last_body = "safe"
        for _ in range(3):  # owner, connection, discussion page1; each is a real production step.
            self.advance(self.step())
        self.assertEqual(self.request["Cursor"]["Work"][0]["Page"], 2)
        self.advance(self.step())
        result = self.step()  # final pullRequests connection, not just successful issue page2.
        self.assertEqual(result["State"], "closed-owner")
        self.assertTrue(result["Complete"])
        self.assertIsNone(result["Cursor"])
        self.assertEqual(sum("&page=1" in c[0] for c in self.calls), 1)
        self.assertEqual(sum("&page=2" in c[0] for c in self.calls), 1)
        self.assertEqual(self.request["MaxCalls"], 60)

    def test_page_two_match_retains_before_later_connection(self):
        self.last_body = "Keep worker-issue81-validation original"
        for _ in range(3):
            self.advance(self.step())
        result = self.step()
        self.assertEqual(result["State"], "protected")
        self.assertTrue(result["Complete"])
        self.assertEqual(len(self.calls), 4)

    def test_owner_open_and_unknown_still_cannot_enter_reference_traversal(self):
        result = self.step(lambda *args: {"state": "open"})
        self.assertEqual(result["State"], "open-issue")
        self.request["Snapshot"]["Sessions"] = []
        self.assertEqual(self.step()["State"], "unknown-owner")

    def test_timeout_malformed_page_and_scan_shortage_never_return_zero_use(self):
        def timeout(*_args):
            raise TimeoutError("unknown child receipt")
        for fetch in (timeout, lambda *_args: {}):
            result = self.step(fetch)
            self.assertTrue(result["StopParent"])
            self.assertIsNone(result["Usage"])
            self.assertFalse(result["Complete"])
        self.request["MaxEntries"] = 0
        self.assertTrue(self.step()["StopParent"])

    def test_expired_parent_and_exhausted_calls_do_not_fetch(self):
        for key, value in (("MaxCalls", 0), ("DeadlineUtcMs", 0)):
            request = copy.deepcopy(self.request)
            self.request[key] = value
            self.assertTrue(self.step()["StopParent"])
            self.assertEqual(self.calls, [])
            self.request = request

    def test_old_comments_generator_preserves_successful_page_before_failure(self):
        record = {"number": 610, "url": "i", "title": "t", "body": "b"}
        calls = []
        def fetch(route):
            calls.append(route)
            if "&page=2" in route:
                raise TimeoutError("page2")
            return [{"html_url": "p1", "body": "content"}] * 100
        with patch.dict(evidence["comments"].__globals__, gh=fetch):
            iterator = evidence["comments"](record, "owner/repo")
            self.assertEqual(len([next(iterator) for _ in range(102)]), 102)
            with self.assertRaises(TimeoutError):
                next(iterator)
        self.assertEqual(len(calls), 2)

    def test_cursor_cannot_cross_pass_or_candidate(self):
        self.request["Cursor"] = {"PassId": "old", "Candidate": CANDIDATE, "Work": []}
        self.assertTrue(self.step()["StopParent"])

    def test_existing_cli_bridge_uses_bounded_page_transport_with_both_pipes(self):
        class Stream:
            def __init__(self, data):
                self.data = data
            async def read(self, size):
                data, self.data = self.data[:size], self.data[size:]
                return data
        class Process:
            stdout = Stream(b'{"state":"closed"}')
            stderr = Stream(b'bounded diagnostic')
            returncode = 0
            async def wait(self):
                return 0
        async def start(*args, **kwargs):
            self.assertEqual(args[:3], ("gh", "api", "repos/owner/repo/issues/81"))
            return Process()
        namespace = evidence["read_admission_page"].__globals__
        with patch.dict(namespace, repositories=lambda _state: {"p": "owner/repo"}), \
                patch("asyncio.create_subprocess_exec", side_effect=start):
            result = evidence["read_admission_page"](self.request)
        self.assertEqual(result["State"], "pending")
        self.assertEqual(result["Usage"]["ApiCalls"], 1)
        self.assertEqual(result["Usage"]["ReadBytes"], 38)  # both EOF sentinels included

    def test_transport_timeout_stops_owned_fake_process_and_keeps_usage_unknown(self):
        class Stream:
            async def read(self, _size):
                return b""
        class Process:
            stdout = Stream()
            stderr = Stream()
            returncode = None
            killed = False
            async def wait(self):
                if not self.killed:
                    raise asyncio.TimeoutError("fake incomplete process wait")
                self.returncode = 1
                return 1
            def kill(self):
                self.killed = True
        process = Process()
        async def start(*_args, **_kwargs):
            return process
        namespace = evidence["read_admission_page"].__globals__
        with patch.dict(namespace, repositories=lambda _state: {"p": "owner/repo"}), \
                patch("asyncio.create_subprocess_exec", side_effect=start):
            result = evidence["read_admission_page"](self.request)
        self.assertTrue(result["StopParent"])
        self.assertIsNone(result["Usage"])
        self.assertTrue(process.killed)
        self.assertEqual(process.returncode, 1)


if __name__ == "__main__":
    unittest.main()
