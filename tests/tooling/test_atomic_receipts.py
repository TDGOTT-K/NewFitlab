import json
import os
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import support
from workboard.model import read_json, write_json


class AtomicReceiptTests(unittest.TestCase):
    def setUp(self):
        self.directory = tempfile.TemporaryDirectory(prefix="newfitlab-atomic-receipt-")
        self.addCleanup(self.directory.cleanup)
        self.path = Path(self.directory.name) / "receipt.json"
        self.original = {"state": "running", "passed": False}
        write_json(self.path, self.original)
        self.original_bytes = self.path.read_bytes()
        self.new = {"state": "finished", "passed": False, "error": "真实失败"}

    @staticmethod
    def denial(code):
        error = PermissionError("receipt is held by a reader")
        error.winerror = code
        return error

    def test_transient_windows_denial_preserves_old_bytes_until_atomic_success(self):
        replace = Path.replace
        for code in (5, 32, 33):
            with self.subTest(winerror=code):
                write_json(self.path, self.original)
                calls = []

                def blocked_then_released(temp, target):
                    calls.append(temp)
                    self.assertEqual(self.original_bytes, self.path.read_bytes())
                    self.assertEqual(self.new, read_json(temp))
                    if len(calls) == 1:
                        raise self.denial(code)
                    return replace(temp, target)

                with patch.object(Path, "replace", blocked_then_released), \
                        patch("workboard.model.time.sleep") as pause:
                    write_json(self.path, self.new)
                self.assertEqual(2, len(calls))
                pause.assert_called_once_with(0.05)
                self.assertEqual(self.new, read_json(self.path))
                self.assertFalse(self.path.with_suffix(".json.tmp").exists())

    def test_real_open_reader_and_released_handle_preserve_complete_receipt(self):
        replace = Path.replace
        held = self.path.open("r", encoding="utf-8")
        attempts = []

        def replace_with_reader(temp, target):
            attempts.append(temp)
            try:
                return replace(temp, target)
            except PermissionError as error:
                self.assertEqual(5, error.winerror)
                self.assertEqual(self.original_bytes, self.path.read_bytes())
                held.close()
                raise

        try:
            with patch.object(Path, "replace", replace_with_reader), patch("workboard.model.time.sleep"):
                write_json(self.path, self.new)
        finally:
            held.close()
        self.assertEqual(2 if os.name == "nt" else 1, len(attempts))
        self.assertEqual(self.new, read_json(self.path))

    def test_persistent_denial_is_bounded_and_retains_old_and_failed_new_bytes(self):
        error = self.denial(5)
        with patch.object(Path, "replace", side_effect=error) as replace, \
                patch("workboard.model.time.sleep") as pause:
            with self.assertRaises(PermissionError) as failure:
                write_json(self.path, self.new)
        self.assertIs(error, failure.exception)
        self.assertEqual(6, replace.call_count)
        self.assertEqual([0.05, 0.1, 0.2, 0.4, 0.8], [call.args[0] for call in pause.call_args_list])
        self.assertEqual(self.original_bytes, self.path.read_bytes())
        self.assertEqual(self.new, read_json(self.path.with_suffix(".json.tmp")))

    def test_other_permission_error_fails_without_retry(self):
        for error in (PermissionError("ordinary denial"), self.denial(1314)):
            with self.subTest(error=str(error)):
                with patch.object(Path, "replace", side_effect=error) as replace, \
                        patch("workboard.model.time.sleep") as pause:
                    with self.assertRaises(PermissionError) as failure:
                        write_json(self.path, self.new)
                self.assertIs(error, failure.exception)
                replace.assert_called_once()
                pause.assert_not_called()
                self.assertEqual(self.original_bytes, self.path.read_bytes())

    def test_other_io_error_is_not_hidden(self):
        error = OSError("storage failure")
        with patch.object(Path, "replace", side_effect=error) as replace, \
                patch("workboard.model.time.sleep") as pause:
            with self.assertRaises(OSError) as failure:
                write_json(self.path, self.new)
        self.assertIs(error, failure.exception)
        replace.assert_called_once()
        pause.assert_not_called()
        self.assertEqual(self.original_bytes, self.path.read_bytes())

    def test_invalid_json_value_cannot_replace_existing_receipt(self):
        with self.assertRaises(TypeError):
            write_json(self.path, {"invalid": object()})
        self.assertEqual(self.original_bytes, self.path.read_bytes())
        self.assertEqual(self.original, json.loads(self.path.read_text(encoding="utf-8")))
