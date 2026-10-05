import hashlib
import os
import tempfile
import threading
import unittest
from collections import Counter
from pathlib import Path
from unittest.mock import patch

import support
from workboard.source_snapshot import SourceReads


class SourceReadJsonWorkerTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        self.addCleanup(self.temp.cleanup)

    def fixture(self, name, value):
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(value)
        return path

    def test_tasks_and_receipt_parse_and_digest_bind_the_same_actual_future_bytes(self):
        tasks_bytes = b'\xef\xbb\xbf{"tasks":[{"id":"T1"}]}'
        receipt_bytes = b'{"id":"one","passed":true}'
        tasks = self.fixture("docs/plan/tasks.json", tasks_bytes)
        receipt = self.fixture("evidence/one/result.json", receipt_bytes)
        original = Path.read_bytes
        reads, lock = Counter(), threading.Lock()

        def observe(path):
            with lock:
                reads[path] += 1
            return original(path)

        with patch.object(Path, "read_bytes", observe), \
                SourceReads([tasks, receipt], repeat_json_paths=[tasks]) as snapshot:
            snapshot.hash_many([tasks, receipt])
            tasks_future, receipt_future = snapshot.submit(tasks), snapshot.submit(receipt)
            self.assertEqual(hashlib.sha256(tasks_bytes).hexdigest(), snapshot.digest(tasks))
            self.assertEqual(hashlib.sha256(receipt_bytes).hexdigest(), snapshot.digest(receipt))
            # Actual disk contents change after the original Future has completed.
            tasks.write_bytes(b'{"tasks":[{"id":"T2"}]}')
            receipt.write_bytes(b'{"id":"two","passed":false}')
            parsed_tasks = snapshot.read_json(tasks)
            self.assertEqual({"tasks": [{"id": "T1"}]}, parsed_tasks)
            self.assertEqual({"id": "one", "passed": True}, snapshot.read_json(receipt))
            self.assertIsNone(tasks_future.result().data)
            self.assertIsNone(receipt_future.result().data)
            self.assertIs(parsed_tasks, snapshot.read_json(tasks))
            self.assertEqual(hashlib.sha256(tasks_bytes).hexdigest(), snapshot.digest(tasks))
            self.assertEqual(hashlib.sha256(receipt_bytes).hexdigest(), snapshot.digest(receipt))
            self.assertIs(tasks_future, snapshot.submit(tasks))
            self.assertIs(receipt_future, snapshot.submit(receipt))
            self.assertEqual({tasks: 1, receipt: 1}, dict(reads))
            with self.assertRaisesRegex(ValueError, "already parsed"):
                snapshot.read_json(receipt)
            self.assertEqual({tasks: 1, receipt: 1}, dict(reads))

    def test_json_read_failure_propagates_and_unreserved_parse_never_reads(self):
        reserved = self.fixture("tasks.json", b'{"tasks":[]}')
        unreserved = self.fixture("other.json", b'{}')
        error = OSError("JSON actual open failed")
        reads = []

        def broken(path):
            reads.append(path)
            raise error

        with patch.object(Path, "read_bytes", broken), SourceReads([reserved]) as snapshot:
            with self.assertRaisesRegex(ValueError, "not reserved"):
                snapshot.read_json(unreserved)
            self.assertEqual([], reads)
            with self.assertRaises(OSError) as caught:
                snapshot.read_json(reserved)
            self.assertIs(error, caught.exception)
            with self.assertRaises(OSError) as caught:
                snapshot.digest(reserved)
            self.assertIs(error, caught.exception)
            self.assertEqual([reserved], reads)

    def test_next_json_snapshot_parses_same_length_same_mtime_change_fresh(self):
        path = self.fixture("tasks.json", b'{"tasks":["T1"]}')
        stamp = path.stat()
        with SourceReads([path], repeat_json_paths=[path]) as first:
            before = first.read_json(path)
            digest = first.digest(path)
        path.write_bytes(b'{"tasks":["T2"]}')
        os.utime(path, ns=(stamp.st_atime_ns, stamp.st_mtime_ns))
        self.assertEqual(stamp.st_size, path.stat().st_size)
        self.assertEqual(stamp.st_mtime_ns, path.stat().st_mtime_ns)
        with SourceReads([path], repeat_json_paths=[path]) as second:
            self.assertEqual({"tasks": ["T1"]}, before)
            self.assertEqual({"tasks": ["T2"]}, second.read_json(path))
            self.assertNotEqual(digest, second.digest(path))
