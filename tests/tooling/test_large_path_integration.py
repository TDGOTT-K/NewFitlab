"""Real Git regressions for literal tree scopes and Windows-sized integration mappings."""
import os
import subprocess
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from workboard import integration


class LargePathIntegrationTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix="integration-paths-")
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.git("init", "-q")
        self.git("config", "user.name", "Integration regression")
        self.git("config", "user.email", "integration@example.invalid")
        self.git("config", "core.ignorecase", "false")
        # Tree-only fixtures also cover names Git can store but Windows cannot check out.
        self.git("config", "core.protectNTFS", "false")
        self.old_blob = self.git("hash-object", "-w", "--stdin", data=b"old\n").decode().strip()
        self.new_blob = self.git("hash-object", "-w", "--stdin", data=b"new\n").decode().strip()
        self.task = {"write": ["outputs/"]}

    def git(self, *args, data=None):
        return subprocess.run(["git", "-C", str(self.root), *args], input=data,
                              capture_output=True, check=True).stdout

    def commit(self, entries, parent=None, message="fixture"):
        # Plumbing creates real trees/modes without Windows filesystem checkout restrictions.
        self.git("read-tree", "--empty")
        records = b"".join(f"{mode} {oid}\t{name}\0".encode("utf-8")
                           for name, (mode, oid) in sorted(entries.items()))
        if records:
            self.git("update-index", "-z", "--index-info", data=records)
        tree = self.git("write-tree").decode().strip()
        args = ["commit-tree", tree, "-m", message]
        if parent:
            args += ["-p", parent]
        return self.git(*args).decode().strip()

    def head(self, commit):
        self.git("update-ref", "HEAD", commit)

    def original_entries(self, revision, scopes):
        result = self.git("ls-tree", "-r", "-z", "--full-tree", revision, "--",
                          *[":(literal)" + p for p in scopes])
        return sorted(p for p in result.decode("utf-8").split("\0") if p)

    def test_literal_scopes_match_real_git_and_preserve_complete_entries(self):
        names = ["outputs/a.txt", "outputs/a.txt.more", "outputs/[item].txt", "outputs/i.txt",
                 "outputs/(模块) ü 空格 🚀.txt", "outputs/tab\tname.txt", "outputs/sub/one.txt",
                 "outputs/sub/deep/two.txt", "outputs/submarine/three.txt", "Outputs/a.txt",
                 "other/output.txt"]
        entries = {name: ("100644", self.new_blob) for name in names}
        entries["outputs/sub/one.txt"] = ("100755", self.old_blob)
        link_commit = self.commit({}, message="submodule target")
        entries["outputs/link"] = ("160000", link_commit)
        revision = self.commit(entries)
        scopes = [[], [""], ["outputs/a.txt"], ["outputs/a.txt/"], ["outputs/[item].txt"],
                  ["outputs/(模块) ü 空格 🚀.txt"], ["outputs/tab\tname.txt"], ["outputs/sub"],
                  ["outputs/sub/"], ["Outputs/a.txt"], ["outputs/missing"],
                  ["outputs/link"], ["outputs/link/"], ["outputs/link//"], ["outputs/link/child"], ["outputs"],
                  ["outputs/sub/", "outputs/[item].txt", "outputs/sub"]]
        for selection in scopes:
            with self.subTest(scopes=selection):
                actual = integration.tree_entries(self.root, revision, selection)
                self.assertEqual(self.original_entries(revision, selection), actual)
        selected = integration.tree_entries(self.root, revision, ["outputs/sub"])
        self.assertEqual(2, len(selected))
        self.assertIn(f"100755 blob {self.old_blob}\toutputs/sub/one.txt", selected)
        self.assertEqual([f"100644 blob {self.new_blob}\toutputs/[item].txt"],
                         integration.tree_entries(self.root, revision, ["outputs/[item].txt"]))
        self.assertEqual(len(entries), len(integration.tree_entries(self.root, revision, [])))
        self.assertEqual([f"160000 commit {link_commit}\toutputs/link"],
                         integration.tree_entries(self.root, revision, ["outputs/link"]))

    def large_mapping(self):
        names = [f"outputs/装配(样本)/{'x' * 40}-{i:04d}.json" for i in range(3718)]
        edited, deleted, mode = "outputs/[edited].txt", "outputs/deleted.txt", "outputs/mode.txt"
        before = {edited: ("100644", self.old_blob), deleted: ("100644", self.old_blob),
                  mode: ("100644", self.old_blob)}
        self.base = self.commit(before, message="base")
        self.worker_entries = {name: ("100644", self.new_blob) for name in names}
        self.worker_entries.update({edited: ("100644", self.new_blob), mode: ("100755", self.old_blob)})
        self.worker = self.commit(self.worker_entries, self.base, "worker changes")
        independent = {**before, "independent.txt": ("100644", self.old_blob)}
        mainline = self.commit(independent, self.base, "independent mainline")
        self.integrated_entries = {**self.worker_entries, "independent.txt": ("100644", self.old_blob)}
        self.integrated = self.commit(self.integrated_entries, mainline, "integrated worker outputs")
        self.head(self.integrated)
        self.details = {"base": self.base, "head": self.worker}
        paths = integration.changed_paths(self.root, self.base, self.worker)
        self.assertEqual(3721, len(paths))
        argv = ["git", "-C", str(self.root), "ls-tree", "-r", "-z", "--full-tree", self.worker, "--",
                *[":(literal)" + p for p in paths]]
        self.command_units = len(subprocess.list2cmdline(argv).encode("utf-16-le")) // 2
        self.assertGreater(self.command_units, 32767)
        return argv

    def test_large_exact_mapping_bounds_ls_tree_argv_and_matches_every_changed_entry(self):
        old_argv = self.large_mapping()
        self.assertNotEqual(self.worker, self.integrated)
        # Real Windows proves the original regression; the test still runs real Git on other OSes.
        if os.name == "nt":
            with self.assertRaises(OSError) as error:
                subprocess.check_output(old_argv)
            self.assertEqual(206, error.exception.winerror)
        check_output = subprocess.check_output
        with patch.object(integration.subprocess, "check_output", wraps=check_output) as calls:
            mapping = integration.verify_integration(self.root, self.task, self.details, self.integrated)
        self.assertEqual({"worker_head": self.worker, "integrated_head": self.integrated, "base": self.base},
                         mapping)
        ls_tree = [call.args[0] for call in calls.call_args_list if "ls-tree" in call.args[0]]
        self.assertEqual(3, len(ls_tree))
        for argv in ls_tree:
            self.assertEqual(["git", "-C", str(self.root), "ls-tree", "-r", "-z", "--full-tree"], argv[:-1])
            self.assertLess(len(subprocess.list2cmdline(argv).encode("utf-16-le")) // 2, 32767)
        worker_entries = integration.tree_entries(self.root, self.worker, [])
        changed = integration.changed_paths(self.root, self.base, self.worker)
        self.assertEqual(worker_entries, integration.tree_entries(self.root, self.integrated, changed))
        self.assertEqual(3720, len(worker_entries))

    def test_large_mapping_rejects_blob_mode_deletion_and_missing_new_output(self):
        self.large_mapping()
        variants = {
            "blob": {**self.integrated_entries, "outputs/[edited].txt": ("100644", self.old_blob)},
            "mode": {**self.integrated_entries, "outputs/mode.txt": ("100644", self.old_blob)},
            "deletion": {**self.integrated_entries, "outputs/deleted.txt": ("100644", self.old_blob)},
            "missing_new": dict(self.integrated_entries),
        }
        del variants["missing_new"][next(p for p in self.worker_entries if p.endswith("0000.json"))]
        for reason, entries in variants.items():
            with self.subTest(reason=reason):
                bad = self.commit(entries, self.integrated, reason)
                self.head(bad)
                with self.assertRaisesRegex(ValueError, "content/mode/deletion differs"):
                    integration.verify_integration(self.root, self.task, self.details, bad)
                with self.assertRaisesRegex(ValueError, "content/mode/deletion differs"):
                    integration.verify_integration(self.root, self.task, self.details, self.integrated)
        self.head(self.integrated)
        self.assertEqual(self.integrated,
                         integration.verify_integration(self.root, self.task, self.details,
                                                        self.integrated)["integrated_head"])


if __name__ == "__main__":
    unittest.main()
