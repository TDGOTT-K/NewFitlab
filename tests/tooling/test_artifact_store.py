"""Mocked filesystem only: never creates artifact trees or inspects the live scratch root."""
from contextlib import contextmanager, ExitStack
import importlib.util
import io
import json
from pathlib import Path, PureWindowsPath
import stat
import subprocess
import sys
import time
from types import SimpleNamespace
import unittest
from unittest.mock import patch

from test_artifact_lifecycle import registration

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))
SPEC = importlib.util.spec_from_file_location("artifact_store", Path(sys.path[0]) / "artifact-store.py")
store = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(store)


class MemoryStore:
    def __init__(self):
        self.record = registration()
        self.path = Path(self.record["path"])
        self.files = {}
        self.read_requests = []
        self.directories = {self.key(p): self.info(True) for p in self.path.parents}

    @staticmethod
    def key(path):
        return str(PureWindowsPath(str(path))).lower()

    @staticmethod
    def info(directory=False, attributes=0, inode=0x1234, size=0):
        return SimpleNamespace(st_file_attributes=attributes, st_mode=stat.S_IFDIR if directory else stat.S_IFREG,
                               st_ino=inode, st_dev=0xe, st_size=size)

    def lstat(self, path):
        key = self.key(path)
        if key in self.files:
            return self.info(size=len(self.files[key]))
        if key in self.directories:
            return self.directories[key]
        raise FileNotFoundError(str(path))

    def mkdir(self, path, **options):
        self.assert_exclusive = options == {"parents": True, "exist_ok": False}
        key = self.key(path)
        if key in self.directories:
            raise FileExistsError(str(path))
        self.directories[key] = self.info(True)

    @contextmanager
    def open(self, path, mode):
        key = self.key(path)
        if mode == "rb":
            source = io.BytesIO(self.files[key])
            original_read = source.read
            def read(count):
                self.read_requests.append(count)
                return original_read(count)
            source.read = read
            yield source
        else:
            if mode != "xb" or key in self.files:
                raise FileExistsError(str(path))
            output = io.BytesIO()
            output.fileno = lambda: 17
            self.files[key] = b""
            try:
                yield output
            finally:
                self.files[key] = output.getvalue()

    def replace(self, source, target):
        self.files[self.key(target)] = self.files.pop(self.key(source))

    def seed(self, record=None):
        self.directories[self.key(self.path)] = self.info(True)
        self.files[self.key(self.path / store.MARKER)] = json.dumps(record or self.record).encode()

    @contextmanager
    def patched(self):
        with ExitStack() as stack:
            for name in ("lstat", "mkdir", "open"):
                mocked = stack.enter_context(patch.object(Path, name, autospec=True, side_effect=getattr(self, name)))
                if name == "lstat":
                    self.stat_mock = mocked
                if name == "open":
                    self.open_mock = mocked
            stack.enter_context(patch.object(store.os, "fsync"))
            stack.enter_context(patch.object(store.os, "replace", side_effect=self.replace))
            self.guard = stack.enter_context(patch.object(store, "scratch_snapshot"))
            yield self

    def decide(self, **remaining):
        self.response = store.request({"operation": "decide", "path": str(self.path), "nowUtc": 999,
                                       "remaining": {"seconds": 15, "scans": 32, "readBytes": 16385,
                                                     "deadlineUtcMilliseconds": int(time.time() * 1000) + 15000}
                                       | remaining})
        return self.response["result"]

    def create(self):
        fields = ("owner", "run", "path", "category", "regeneration", "writer", "references")
        values = {name: self.record[name] for name in fields}
        values.update(artifact_id=self.record["artifactId"], created_utc=100, retain_until_utc=200)
        return store.create_record(values)


class ArtifactStoreTests(unittest.TestCase):
    def test_frozen_reader_and_owned_helper_boundaries_with_in_memory_mocks(self):
        script = Path(__file__).with_name("test_artifact_reader.ps1")
        result = subprocess.run(["pwsh", "-NoProfile", "-NonInteractive", "-File", str(script)],
                                text=True, capture_output=True, timeout=15)
        self.assertEqual(0, result.returncode, result.stderr + result.stdout)
        self.assertIn("no physical I/O", result.stdout)

    def test_record_reader_status_identity_and_ledger_without_decision_or_writes(self):
        for variant in ("record", "missing", "invalid", "unknown", "no-budget"):
            with self.subTest(variant=variant), MemoryStore().patched() as fs:
                fs.seed()
                marker = fs.key(fs.path / store.MARKER)
                if variant == "missing":
                    del fs.files[marker]
                elif variant == "invalid":
                    fs.files[marker] = b"{}"
                elif variant == "unknown":
                    fs.open_mock.side_effect = OSError("Read denied")
                result = store.request({"operation": "record", "path": str(fs.path / store.MARKER),
                                        "remaining": {"seconds": 15, "scans": 0 if variant == "no-budget" else 32,
                                                      "readBytes": 16385,
                                                      "deadlineUtcMilliseconds": int(time.time() * 1000) + 15000}})
                self.assertEqual("unknown" if variant == "no-budget" else variant, result["result"]["Status"])
                self.assertEqual({"Status", "Record", "Detail"}, result["result"].keys())
                self.assertEqual(fs.stat_mock.call_count + fs.open_mock.call_count, result["usage"]["scans"])
                self.assertEqual(fs.record if variant == "record" else None, result["result"]["Record"])
                self.assertNotIn("candidate", result["result"])
                fs.guard.assert_not_called()

    def test_powershell_bridge_and_ne_hook_with_in_memory_mocks(self):
        script = Path(__file__).with_name("test_artifact_bridge.ps1")
        result = subprocess.run(["pwsh", "-NoProfile", "-NonInteractive", "-File", str(script)],
                                text=True, capture_output=True, timeout=15)
        self.assertEqual(0, result.returncode, result.stderr + result.stdout)
        self.assertIn("no physical I/O", result.stdout)

    def test_exclusive_registration_binds_observed_identity_and_never_adopts(self):
        with MemoryStore().patched() as fs:
            self.assertEqual(fs.record, fs.create())
            self.assertTrue(fs.assert_exclusive)
            self.assertEqual("active-writer", fs.decide()["reason"])
            self.assertLessEqual(len(next(iter(fs.files.values()))), store.model.MAX_BYTES)
            fs.guard.assert_called_once_with(store.ROOT, 2 * store.model.MAX_BYTES)
            before = fs.files.copy()
            with self.assertRaises(FileExistsError):
                fs.create()
            self.assertEqual(before, fs.files)

    def test_admission_failure_writes_nothing_and_no_other_volume_is_considered(self):
        with MemoryStore().patched() as fs:
            fs.guard.side_effect = OSError("Whole-root admission rejected")
            with self.assertRaisesRegex(OSError, "admission"):
                fs.create()
            self.assertNotIn(fs.key(fs.path), fs.directories)
            self.assertEqual({}, fs.files)

    def test_close_preserves_references_then_explicit_release_allows_candidate(self):
        with MemoryStore().patched() as fs:
            fs.seed(fs.record | {"references": ["PR890"]})
            command = {"path": str(fs.path), "lease": "owned-lease"}
            closed = store.request(command | {"operation": "close", "outcome": "success"})
            self.assertEqual(["PR890"], closed["references"])
            self.assertEqual("explicit-reference", fs.decide()["reason"])
            store.request(command | {"operation": "dereference", "reference": "PR890"})
            self.assertEqual((True, False), (fs.decide()["candidate"], fs.decide()["deletionAuthority"]))

    def test_unknown_missing_oversized_path_identity_and_reparse_metadata_retain(self):
        for variant in ("missing", "invalid", "oversized", "path", "identity", "link", "directory-link"):
            with self.subTest(variant=variant), MemoryStore().patched() as fs:
                closed = fs.record | {"state": "closed", "outcome": "success"}
                if variant == "path":
                    closed = closed | {"path": str(fs.path.parent / "other")}
                if variant == "identity":
                    closed = closed | {"identity": {"device": "e", "fileId": "4321"}}
                if variant != "missing":
                    fs.seed(closed)
                marker = fs.key(fs.path / store.MARKER)
                if variant in ("invalid", "oversized"):
                    fs.files[marker] = b"{" if variant == "invalid" else b" " * (store.model.MAX_BYTES + 1)
                if variant == "link":
                    original = fs.lstat
                    def linked(path):
                        return fs.info(attributes=0x400) if fs.key(path) == marker else original(path)
                    fs.stat_mock.side_effect = linked
                    self.assertFalse(fs.decide()["candidate"])
                else:
                    if variant == "directory-link":
                        fs.directories[fs.key(fs.path.parent)] = fs.info(True, attributes=0x400)
                    self.assertFalse(fs.decide()["candidate"])
                self.assertFalse(fs.decide()["deletionAuthority"])
                fs.guard.assert_not_called()

    def test_failed_atomic_update_retains_even_when_old_record_was_eligible(self):
        for failure in ("fsync", "replace"):
            with self.subTest(failure=failure), MemoryStore().patched() as fs:
                self.failed_update(fs, failure)

    def failed_update(self, fs, failure):
        fs.seed(fs.record | {"state": "closed", "outcome": "success"})
        self.assertTrue(fs.decide()["candidate"])
        with patch.object(store.os, failure, side_effect=OSError("Atomic update denied")):
            with self.assertRaisesRegex(OSError, "denied"):
                store.request({"operation": "reference", "path": str(fs.path),
                               "lease": "owned-lease", "reference": "new-reference"})
        self.assertIn(fs.key(fs.path / store.PENDING), fs.files)
        self.assertFalse(fs.decide()["candidate"])

    def test_fixed_root_category_and_identity_reject_before_any_write(self):
        with MemoryStore().patched() as fs:
            for path in ("D:/bulk/new", str(fs.path.parent), str(fs.path / ".." / "legacy"),
                         "E:/AO-Scratch-NewFitlab/gui/temp/session/run/artifact"):
                with self.subTest(path=path), self.assertRaises(ValueError):
                    store.checked_path(path)
            self.assertEqual({}, fs.files)
            fs.guard.assert_not_called()

    def test_zero_time_scan_and_read_allowances_stop_before_corresponding_io(self):
        for remaining in ({"seconds": 0}, {"scans": 0}, {"readBytes": 0}):
            with self.subTest(remaining=remaining), MemoryStore().patched() as fs:
                fs.seed()
                self.assertFalse(fs.decide(**remaining)["candidate"])
                self.assertEqual([], fs.read_requests)
                self.assertEqual(0, fs.open_mock.call_count)
                self.assertEqual(fs.stat_mock.call_count, fs.response["usage"]["scans"])
                self.assertEqual(0, fs.response["usage"]["readBytes"])
                if "readBytes" not in remaining:
                    self.assertEqual(0, fs.stat_mock.call_count)

    def test_exact_boundary_counts_all_queries_missing_pending_and_read_sentinel(self):
        with MemoryStore().patched() as fs:
            fs.seed(fs.record | {"state": "closed", "outcome": "success"})
            self.assertTrue(fs.decide()["candidate"])
            scans = fs.response["usage"]["scans"]
            read_bytes = len(fs.files[fs.key(fs.path / store.MARKER)]) + 1
            self.assertEqual(fs.stat_mock.call_count + fs.open_mock.call_count, scans)
            self.assertEqual([read_bytes], fs.read_requests)
            self.assertEqual(read_bytes, fs.response["usage"]["readBytes"])
            self.assertTrue(fs.decide(scans=scans, readBytes=read_bytes)["candidate"])
            self.assertFalse(fs.decide(scans=scans - 1, readBytes=read_bytes)["candidate"])
            self.assertEqual(scans - 1, fs.response["usage"]["scans"])
            fs.open_mock.reset_mock()
            self.assertFalse(fs.decide(scans=scans, readBytes=read_bytes - 1)["candidate"])
            fs.open_mock.assert_not_called()
            self.assertEqual(0, fs.response["usage"]["readBytes"])

    def test_missing_and_io_exceptions_still_return_precharged_usage(self):
        with MemoryStore().patched() as fs:
            self.assertFalse(fs.decide()["candidate"])
            self.assertGreater(fs.response["usage"]["scans"], 0)
            self.assertEqual(fs.stat_mock.call_count, fs.response["usage"]["scans"])
            fs.seed()
            fs.open_mock.side_effect = OSError("Read denied")
            fs.stat_mock.reset_mock()
            self.assertFalse(fs.decide()["candidate"])
            self.assertEqual(fs.stat_mock.call_count + 1, fs.response["usage"]["scans"])
            self.assertEqual(len(fs.files[fs.key(fs.path / store.MARKER)]) + 1, fs.response["usage"]["readBytes"])
            self.assertEqual([], fs.read_requests)

    def test_no_implicit_allowances_and_expiry_after_first_query_is_accounted(self):
        with MemoryStore().patched() as fs:
            for remaining in (None, {}, {"seconds": 1, "scans": True, "readBytes": 100}):
                command = {"operation": "decide", "path": str(fs.path), "nowUtc": 999}
                if remaining is not None:
                    command["remaining"] = remaining
                with self.assertRaises((ValueError, KeyError)):
                    store.request(command)
            fs.stat_mock.assert_not_called()
            with patch.object(store.time, "monotonic", side_effect=[100, 100.1, 100.6, 100.7]):
                self.assertFalse(fs.decide(seconds=0.5)["candidate"])
            self.assertEqual(1, fs.response["usage"]["scans"])
            self.assertEqual(1, fs.stat_mock.call_count)

    def test_parent_deadline_includes_startup_and_size_sentinel_detects_growth(self):
        with MemoryStore().patched() as fs:
            fs.seed()
            self.assertFalse(fs.decide(deadlineUtcMilliseconds=1)["candidate"])
            fs.stat_mock.assert_not_called()
            self.assertEqual(0, fs.response["usage"]["readBytes"])
            original = fs.lstat
            def smaller(path):
                info = original(path)
                if fs.key(path) == fs.key(fs.path / store.MARKER):
                    info.st_size -= 1
                return info
            fs.stat_mock.side_effect = smaller
            self.assertFalse(fs.decide()["candidate"])
            self.assertEqual("missing-unknown-or-identity-mismatch", fs.response["result"]["reason"])
            self.assertEqual(fs.read_requests[0], fs.response["usage"]["readBytes"])


if __name__ == "__main__":
    unittest.main()
