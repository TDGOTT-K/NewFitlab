import hashlib
import os
import tempfile
import threading
import unittest
from collections import Counter
from pathlib import Path
from unittest.mock import patch

from support import BoardCase
from workboard.evidence import catalog, inspect, run_suite
from workboard.model import read_json, write_json
from workboard.source_snapshot import SourceReads


class SourceReadWorkerTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        self.addCleanup(self.temp.cleanup)

    def fixture(self, name, value=b"original"):
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(value)
        return path

    def test_exactly_four_concurrent_readers_and_no_fifth_before_release(self):
        paths = [self.fixture(str(i) + ".bin") for i in range(8)]
        release, four_started = threading.Event(), threading.Event()
        lock = threading.Lock()
        active, maximum, started = 0, 0, []
        original = Path.read_bytes

        def blocked(path):
            nonlocal active, maximum
            with lock:
                active += 1
                maximum = max(maximum, active)
                started.append(path)
                if active == 4:
                    four_started.set()
            try:
                if not release.wait(10):
                    raise AssertionError("test did not release source readers")
                return original(path)
            finally:
                with lock:
                    active -= 1

        with patch.object(Path, "read_bytes", blocked), SourceReads() as snapshot:
            try:
                self.assertEqual(4, snapshot.executor._max_workers)
                snapshot.hash_many(paths)
                self.assertTrue(four_started.wait(5), "four actual readers never started")
                with lock:
                    self.assertEqual(4, active)
                    self.assertEqual(4, len(started))
                    self.assertEqual(4, maximum)
            finally:
                release.set()
            for path in paths:
                self.assertEqual(hashlib.sha256(b"original").hexdigest(), snapshot.digest(path))
        self.assertEqual(8, len(started))
        self.assertEqual(4, maximum)
        self.assertEqual(0, active)

    def test_same_path_has_one_future_and_one_real_read_even_when_queued_repeatedly(self):
        path = self.fixture("same.bin")
        started, release = threading.Event(), threading.Event()
        original = Path.read_bytes
        reads = []

        def blocked(target):
            reads.append(target)
            started.set()
            if not release.wait(10):
                raise AssertionError("test did not release its source reader")
            return original(target)

        with patch.object(Path, "read_bytes", blocked), SourceReads() as snapshot:
            try:
                future = snapshot.submit(path)
                self.assertTrue(started.wait(5))
                snapshot.hash_many([path, Path(str(path)), path])
                self.assertIs(future, snapshot.submit(Path(str(path))))
                self.assertEqual([path], reads)
            finally:
                release.set()
            self.assertEqual(hashlib.sha256(b"original").hexdigest(), snapshot.digest(path))
            self.assertIs(future, snapshot.submit(path))
            self.assertEqual([path], reads)

    def test_future_propagates_original_read_failure_without_default_or_second_read(self):
        bad, good = self.fixture("bad.bin"), self.fixture("good.bin")
        error = OSError("actual source read failed")
        original = Path.read_bytes
        reads, lock = Counter(), threading.Lock()

        def read(path):
            with lock:
                reads[path] += 1
            if path == bad:
                raise error
            return original(path)

        with patch.object(Path, "read_bytes", read), SourceReads() as snapshot:
            snapshot.hash_many([bad, good, bad])
            future = snapshot.submit(bad)
            for _ in range(2):
                with self.assertRaises(OSError) as caught:
                    snapshot.digest(bad)
                self.assertIs(error, caught.exception)
                self.assertIs(future, snapshot.submit(bad))
            self.assertEqual(hashlib.sha256(b"original").hexdigest(), snapshot.digest(good))
        self.assertEqual({bad: 1, good: 1}, dict(reads))

    def test_context_shutdown_waits_for_actual_reader_and_rejects_new_work_after_exit(self):
        path, extra = self.fixture("read.bin"), self.fixture("extra.bin")
        started, release = threading.Event(), threading.Event()
        shutdown_started, finished = threading.Event(), threading.Event()
        original = Path.read_bytes
        snapshot = SourceReads()
        snapshot.__enter__()
        shutdown = snapshot.executor.shutdown
        shutdown_args, errors = [], []

        def blocked(target):
            started.set()
            if not release.wait(10):
                raise AssertionError("test did not release reader during shutdown")
            return original(target)

        def observe_shutdown(*args, **kwargs):
            shutdown_args.append((args, kwargs))
            shutdown_started.set()
            return shutdown(*args, **kwargs)

        def leave():
            try:
                snapshot.__exit__(None, None, None)
            except BaseException as error:
                errors.append(error)
            finally:
                finished.set()

        with patch.object(Path, "read_bytes", blocked), \
                patch.object(snapshot.executor, "shutdown", observe_shutdown):
            thread = threading.Thread(target=leave)
            try:
                future = snapshot.submit(path)
                self.assertTrue(started.wait(5))
                thread.start()
                self.assertTrue(shutdown_started.wait(5))
                self.assertEqual([((), {"wait": True})], shutdown_args)
                self.assertFalse(finished.is_set())
                self.assertFalse(future.done())
            finally:
                release.set()
                if thread.ident is not None:
                    thread.join(5)
                else:
                    shutdown(wait=True)
            self.assertTrue(finished.is_set())
            self.assertFalse(thread.is_alive())
            self.assertEqual([], errors)
            self.assertEqual(hashlib.sha256(b"original").hexdigest(), future.result().digest)
            with self.assertRaisesRegex(ValueError, "active catalog"):
                snapshot.submit(extra)
            self.assertEqual({}, snapshot.futures)
            self.assertEqual({}, snapshot.parsed_json)

    def test_exceptional_context_exit_also_shutdowns_actual_workers(self):
        path = self.fixture("source.bin")
        snapshot = SourceReads()
        with self.assertRaisesRegex(ValueError, "caller failed"):
            with snapshot:
                snapshot.hash_many([path])
                future = snapshot.submit(path)
                raise ValueError("caller failed")
        self.assertTrue(future.done())
        self.assertEqual({}, snapshot.futures)
        with self.assertRaisesRegex(ValueError, "active catalog"):
            snapshot.submit(self.fixture("new.bin"))

    def test_new_instance_reads_same_length_same_mtime_change_again(self):
        path = self.fixture("source.bin")
        stamp = path.stat()
        original = Path.read_bytes
        reads = []

        def observe(target):
            reads.append(target)
            return original(target)

        with patch.object(Path, "read_bytes", observe):
            with SourceReads() as first:
                first_digest = first.digest(path)
                first_future = first.submit(path)
            path.write_bytes(b"modified")
            os.utime(path, ns=(stamp.st_atime_ns, stamp.st_mtime_ns))
            self.assertEqual(stamp.st_size, path.stat().st_size)
            self.assertEqual(stamp.st_mtime_ns, path.stat().st_mtime_ns)
            with SourceReads() as second:
                self.assertNotEqual(first_digest, second.digest(path))
                self.assertIsNot(first_future, second.submit(path))
        self.assertEqual([path, path], reads)

    def test_lifetime_rejects_before_enter_after_exit_and_reopening(self):
        path = self.fixture("source.bin")
        snapshot = SourceReads()
        with self.assertRaisesRegex(ValueError, "active catalog"):
            snapshot.submit(path)
        with snapshot:
            snapshot.digest(path)
        with self.assertRaisesRegex(ValueError, "active catalog"):
            snapshot.digest(path)
        with self.assertRaisesRegex(ValueError, "cannot be reopened"):
            snapshot.__enter__()


class CatalogSourceWorkerArtifactTests(BoardCase):
    def receipt(self):
        spec = {"inputs": ["source.txt"], "command": ["python", "-c", "assert 2 == 2"],
                "timeout_seconds": 10}
        receipt = run_suite(self.root, "one", spec)
        self.assertTrue(receipt["passed"])
        return spec, receipt

    def test_unknown_failed_and_stale_receipts_still_read_each_artifact_independently(self):
        spec, good = self.receipt()
        artifact_name = next(iter(good["artifacts"]))
        artifact = self.root / artifact_name
        good_path = self.root / "evidence" / good["id"] / "result.json"
        for name, reason in (("unknown", "suite_changed"), ("failed", "failed"),
                             ("stale", "source_changed")):
            receipt = {**good, "id": name}
            if name == "unknown":
                receipt["suite"] = "removed"
            elif name == "failed":
                receipt["passed"] = False
            else:
                receipt["source"] = {"sha256": "different", "files": {}}
            write_json(self.root / "evidence" / name / "result.json", receipt)
        original = Path.read_bytes
        reads, lock = Counter(), threading.Lock()

        def observe(path):
            with lock:
                reads[path] += 1
            return original(path)

        with patch.object(Path, "read_bytes", observe):
            results = {entry["id"]: entry for entry in catalog(self.root, {"one": spec})}
        self.assertTrue(results[good["id"]]["current"])
        self.assertEqual(4, reads[artifact])
        for name, reason in (("unknown", "suite_changed"), ("failed", "failed"),
                             ("stale", "source_changed")):
            self.assertFalse(results[name]["current"])
            self.assertIn(reason, results[name]["reasons"])
        artifact.write_bytes(b"changed proof")
        with patch.object(Path, "read_bytes", observe):
            changed = {entry["id"]: entry for entry in catalog(self.root, {"one": spec})}
        self.assertEqual(8, reads[artifact])
        for entry in changed.values():
            self.assertFalse(entry["current"])
            self.assertIn("artifact_missing_or_changed:" + artifact_name, entry["reasons"])
        self.assertIn("artifact_missing_or_changed:" + artifact_name,
                      inspect(self.root, read_json(good_path), {"one": spec})["reasons"])
