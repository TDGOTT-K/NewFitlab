"""Real Git checks preserve literal untracked-input rejection for Windows-sized reference pins."""
import os
import subprocess
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from workboard import integration


class UntrackedPinPathsTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix="untracked-pins-")
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.git("init", "-q")
        self.git("config", "core.ignorecase", "false")

    def git(self, *args):
        return subprocess.check_output(["git", "-C", str(self.root), *args])

    def write(self, name):
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text("untracked input\n", encoding="utf-8")

    def original(self, paths):
        data = self.git("ls-files", "--others", "--exclude-standard", "-z", "--",
                        *[":(literal)" + p for p in paths])
        return sorted(p for p in data.decode("utf-8").split("\0") if p)

    def test_literal_files_directories_unicode_and_ignored_names_match_original_git(self):
        names = ["inputs/a.txt", "inputs/a.txt.more", "inputs/[item].txt", "inputs/i.txt",
                 "inputs/模块 ü 空格.txt", "inputs/sub/one.txt", "inputs/sub/deep/two.txt",
                 "inputs/submarine/three.txt", "other/unrelated.txt"]
        for name in names:
            self.write(name)
        self.write("ignored.txt")
        (self.root / ".gitignore").write_text("ignored.txt\n", encoding="utf-8")
        self.git("add", ".gitignore", "inputs/i.txt")
        scopes = [[], [""], ["inputs/a.txt"], ["inputs/a.txt/"], ["inputs/[item].txt"],
                  ["inputs/模块 ü 空格.txt"], ["inputs/sub"], ["inputs/sub/"], ["INPUTS/sub/"],
                  ["inputs/missing"], ["ignored.txt"], ["inputs/i.txt"], ["inputs"],
                  ["inputs/sub/", "inputs/[item].txt"]]
        for paths in scopes:
            with self.subTest(paths=paths):
                self.assertEqual(self.original(paths), integration.untracked_paths(self.root, paths))

    def test_complete_large_pin_bounds_argv_and_detects_last_literal_input(self):
        paths = [f"inputs/reference/{'x' * 40}-{i:04d}.json" for i in range(5887)]
        argv = ["git", "-C", str(self.root), "ls-files", "--others", "--exclude-standard", "--",
                *[":(literal)" + p for p in paths]]
        self.assertGreater(len(subprocess.list2cmdline(argv).encode("utf-16-le")) // 2, 32767)
        if os.name == "nt":
            with self.assertRaises(OSError) as error:
                subprocess.check_output(argv)
            self.assertEqual(206, error.exception.winerror)
        self.write("other/unrelated.txt")
        self.assertEqual([], integration.untracked_paths(self.root, paths))
        self.write(paths[-1])
        check_output = subprocess.check_output
        with patch.object(integration.subprocess, "check_output", wraps=check_output) as calls:
            self.assertEqual([paths[-1]], integration.untracked_paths(self.root, paths))
        self.assertGreater(calls.call_count, 1)
        seen = []
        for call in calls.call_args_list:
            actual = call.args[0]
            self.assertEqual(["git", "-C", str(self.root), "ls-files", "--others",
                              "--exclude-standard", "-z", "--"], actual[:8])
            self.assertLessEqual(len(subprocess.list2cmdline(actual).encode("utf-16-le")) // 2, 16000)
            seen.extend(actual[8:])
        self.assertEqual([":(literal)" + p for p in paths], seen)
