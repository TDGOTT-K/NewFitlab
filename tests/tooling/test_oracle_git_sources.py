import importlib.util
import subprocess
import threading
from unittest.mock import patch

from support import BoardCase, REPO


spec = importlib.util.spec_from_file_location("oracle_patch_sources", REPO / "docs/requests/T105/oracle_patch.py")
oracle = importlib.util.module_from_spec(spec)
spec.loader.exec_module(oracle)


class OracleGitSourceTests(BoardCase):
    def setUp(self):
        super().setUp()
        self.names = ["One.cs", "Two.cs", "Hyperbolic/Asinh.cs", "Four.cs", "Five.cs"]
        self.sources = ["src/NEngine.Kernel/Determinism/" + name for name in self.names]
        for index, source in enumerate(self.sources):
            target = self.root / source
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_text("original " + str(index), encoding="utf-8")
        self.git("add", *self.sources)
        self.git("commit", "-qm", "shared initial sources")
        for index in (0, 1):
            (self.root / self.sources[index]).write_text("new source " + str(index), encoding="utf-8")
            self.git("add", self.sources[index])
            self.git("commit", "-qm", "source " + str(index))
        self.fixed = self.git("log", "-1", "--format=%H", "--", self.sources[2])
        self.math = patch.object(oracle, "MATH", dict.fromkeys(self.names))
        self.hyper = patch.object(oracle, "HYPERBOLIC", {self.names[2]: (0, "unused")})
        self.commit = patch.object(oracle, "HYPERBOLIC_COMMIT", self.fixed)
        for override in (self.math, self.hyper, self.commit):
            override.start()
            self.addCleanup(override.stop)

    def sequential(self):
        result = {}
        for index, source in enumerate(self.sources):
            commit = self.git("log", "-1", "--format=%H", "--", source)
            if index == 2:
                commit = self.fixed
            result[source] = (commit, self.git("rev-parse", commit + ":" + source))
        return result

    def test_real_git_matches_per_path_history_and_preserves_input_order(self):
        self.assertEqual("Board Test", self.git("config", "--local", "user.name"))
        self.assertEqual("test@local.invalid", self.git("config", "--local", "user.email"))
        self.assertEqual("Board Test <test@local.invalid>", self.git("log", "-1", "--format=%an <%ae>"))
        expected = self.sequential()
        actual = oracle.math_identities(self.root)
        self.assertEqual(list(expected.items()), list(actual.items()))
        self.assertEqual(3, len({pair[0] for pair in actual.values()}))

    def test_next_call_reads_new_commits_but_hyperbolic_keeps_fixed_identity(self):
        before = oracle.math_identities(self.root)
        for source in (self.sources[0], self.sources[1], self.sources[2]):
            (self.root / source).write_text("changed", encoding="utf-8")
        self.git("add", *self.sources[:3])
        self.git("commit", "-qm", "shared newer source")
        actual = oracle.math_identities(self.root)
        self.assertEqual(self.sequential(), actual)
        self.assertNotEqual(before[self.sources[0]], actual[self.sources[0]])
        self.assertEqual(actual[self.sources[0]][0], actual[self.sources[1]][0])
        self.assertEqual(before[self.sources[2]], actual[self.sources[2]])

    def test_reads_use_bounded_workers_and_one_real_bulk_blob_lookup(self):
        expected = self.sequential()
        calls = []
        lock = threading.Lock()
        active = maximum = 0
        original = oracle.run
        def observed(*args):
            nonlocal active, maximum
            with lock:
                calls.append(args)
                active += 1
                maximum = max(maximum, active)
            try:
                return original(*args)
            finally:
                with lock:
                    active -= 1
        with patch.object(oracle, "run", observed):
            self.assertEqual(expected, oracle.math_identities(self.root))
        self.assertLessEqual(maximum, 4)
        self.assertEqual(len(self.sources), sum(args[3] == "log" for args in calls))
        bulk = [args for args in calls if args[3] == "rev-parse"]
        self.assertEqual(1, len(bulk))
        self.assertEqual(len(self.sources), len(bulk[0][4:]))

    def test_missing_git_reference_fails_and_does_not_return_partial_identity(self):
        with patch.object(oracle, "HYPERBOLIC_COMMIT", "0" * 40):
            with self.assertRaises(subprocess.CalledProcessError):
                oracle.math_identities(self.root)
