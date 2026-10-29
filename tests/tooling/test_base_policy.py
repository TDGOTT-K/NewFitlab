"""Pure storage-overlay checks: no fixtures, cleanup, engine execution or reference mutation."""
from pathlib import Path
import sys
import unittest
from unittest.mock import MagicMock, patch

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))
from ci_base_policy import prepare, storage_overlay


class BasePolicyTests(unittest.TestCase):
    def test_only_floor_changes_and_checkout_newlines_are_preserved(self):
        for newline in (b"\n", b"\r\n"):
            base = b"SCRATCH_LIMIT = 40 * GIB\nSCRATCH_FREE = 50 * GIB\n# keep guards\n"
            head = base.replace(b"50 * GIB", b"10 * GIB")
            working = base.replace(b"\n", newline)
            self.assertEqual(storage_overlay(base, head, working), head.replace(b"\n", newline))

    def test_already_migrated_base_is_unchanged(self):
        base = b"SCRATCH_FREE = 10 * GIB\n# baseline guards\n"
        self.assertEqual(storage_overlay(base, base, base), base)

    def test_other_pinned_policy_changes_are_not_imported_into_legacy_base(self):
        base = b"SCRATCH_FREE = 50 * GIB\nSCRATCH_LIMIT = 40 * GIB\n"
        head = base.replace(b"50 * GIB", b"10 * GIB").replace(b"40 * GIB", b"41 * GIB")
        with self.assertRaisesRegex(ValueError, "not exclusively"):
            storage_overlay(base, head, base)

    def test_dirty_baseline_or_unapproved_floor_is_rejected(self):
        base = b"SCRATCH_FREE = 50 * GIB\n"
        head = base.replace(b"50 * GIB", b"10 * GIB")
        for source, policy, working in (
            (base, head, base + b"# changed\n"), (base, base, base),
            (base.replace(b"50", b"20"), head, base.replace(b"50", b"20")),
            (base + base, head, base + base),
        ):
            with self.assertRaises(ValueError):
                storage_overlay(source, policy, working)

    def test_unpinned_revisions_are_rejected_before_any_filesystem_action(self):
        for base, head in (("main", "a" * 40), ("a" * 40, "HEAD"), ("a" * 39, "b" * 40)):
            with self.assertRaisesRegex(ValueError, "full pinned commit IDs"):
                prepare(None, base, head)

    def test_preparation_checks_pristine_base_and_writes_only_approved_file(self):
        base = b"SCRATCH_FREE = 50 * GIB\n"
        head = base.replace(b"50", b"10")
        root = MagicMock()
        target = root.__truediv__.return_value
        target.read_bytes.return_value = base
        responses = [b"a" * 40 + b"\n", b"", base, head, b"tools/check_storage.py\n"]
        with patch("ci_base_policy.git", side_effect=responses) as git, patch("builtins.print"):
            prepare(root, "a" * 40, "b" * 40)
        root.__truediv__.assert_called_once_with("tools/check_storage.py")
        target.write_bytes.assert_called_once_with(head)
        self.assertEqual((root, "diff", "--name-only", "a" * 40), git.call_args.args)
        target.write_bytes.reset_mock()
        with patch("ci_base_policy.git", side_effect=[b"a" * 40 + b"\n", b"other.py\n"]):
            with self.assertRaisesRegex(ValueError, "not pristine"):
                prepare(root, "a" * 40, "b" * 40)
        target.write_bytes.assert_not_called()


if __name__ == "__main__":
    unittest.main()
