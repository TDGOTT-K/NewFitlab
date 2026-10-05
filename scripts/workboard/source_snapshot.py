"""Bounded real source reads owned by one catalog call, never a persistent file cache."""
import hashlib
import json
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path


class SourceValue:
    def __init__(self, digest, data):
        self.digest = digest
        self.data = data


def _read_source(path, keep_bytes):
    data = path.read_bytes()
    return SourceValue(hashlib.sha256(data).hexdigest(), data if keep_bytes else None)


class SourceReads:
    """The caller alone manages futures; at most four workers only read bytes and hash them."""
    def __init__(self, json_paths=(), repeat_json_paths=()):
        self.json_paths = set(map(Path, json_paths))
        self.repeat_json_paths = set(map(Path, repeat_json_paths))
        self.parsed_json = {}
        self.futures = {}
        self.executor = None
        self._active = None

    def __enter__(self):
        if self._active is not None:
            raise ValueError("source snapshot cannot be reopened")
        self._active = True
        self.executor = ThreadPoolExecutor(max_workers=4)
        return self

    def __exit__(self, *args):
        self._active = False
        self.executor.shutdown(wait=True)
        self.futures.clear()
        self.parsed_json.clear()

    def submit(self, path):
        if self._active is not True:
            raise ValueError("source snapshot requires its active catalog operation")
        path = Path(path)
        if path not in self.futures:
            self.futures[path] = self.executor.submit(_read_source, path, path in self.json_paths)
        return self.futures[path]

    def hash_many(self, paths):
        # All original candidate and path checks finish before the caller submits this set.
        for path in paths:
            self.submit(path)

    def digest(self, path):
        return self.submit(path).result().digest

    def read_json(self, path):
        path = Path(path)
        if path not in self.json_paths:
            raise ValueError("JSON source not reserved before this snapshot")
        future = self.submit(path)
        if path in self.parsed_json:
            return self.parsed_json[path]
        value = future.result()
        if value.data is None:
            raise ValueError("single-use JSON source already parsed in this snapshot")
        parsed = json.loads(value.data.decode("utf-8-sig"))
        value.data = None
        if path in self.repeat_json_paths:
            self.parsed_json[path] = parsed
        return parsed
