"""Synthetic failure/resume exercises the real batch and cache, never a numerical oracle."""
import importlib.util
import json
from pathlib import Path
import sys
import tempfile
from types import SimpleNamespace
import unittest
from unittest.mock import Mock, patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/capture"))
import burst_capture as burst
from warp_disrupt_actions import collector, read, save


class BurstBatchTests(unittest.TestCase):
    def test_failure_is_retained_resume_is_input_bound_and_publication_is_exact(self):
        native = collector("legacy")
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            data = root / "data"
            save(data / "manifest.json", {"source": {"buildNumber": 3503375, "sha256": "synthetic"}})
            cli = root / "cli/NEngine.Cli.dll"
            cli.parent.mkdir()
            (cli.parent / "NEngine.Core.dll").write_bytes(b"synthetic build")
            args = SimpleNamespace(legacy_root=root, work_root=root, cli=cli, reuse_capture=None)
            directory = root / "cases/ref/legacy/synthetic"
            directory.parent.mkdir(parents=True)
            cases = [{"id": c, "eft": "[Synthetic, input]", "skills": "all5"} for c in ("good", "bad")]
            imported = {"state": "converted", "fit": {"shipTypeId": 1, "items": [], "subsystems": [],
                        "implants": [], "boosters": [], "drones": [], "fighters": []}}
            analysis = {"staticCoverageComplete": True, "errors": [], "warnings": [], "coverage": [],
                "attributes": {k: {"key": k, "value": 1, "dependencies": []} for k in ("ship/1", "pilot/1")},
                "droneEntities": {}, "droneBay": {"maximumActive": 0, "bandwidthMegabitsPerSecond": 0},
                "weapons": {}, "drones": {}, "smartbombs": {}, "bombLaunchers": {}, "fighters": {},
                "metricReadouts": {"readings": {k: {"state": "available", "value": 1} for k in
                    ("capacitorRecharge.peakRecharge", "defense.effectiveHitpoints")}}}
            commands = []
            fail = True

            def run(command, cwd, env=None):
                if command[0] == "git":
                    return burst.COMMIT
                output = Path(command[-1])
                commands.append((output.parent.name, output.name))
                if fail and output.parent.name == "bad" and output.name == "sde-fit-ehp-thermal.json":
                    raise RuntimeError("synthetic retained failure")
                save(output, imported if command[2] == "sde-eft-import" else analysis)
                return ""

            original_main = native.main

            def main(options):
                return original_main(options + ["--data", str(data), "--workers", "1"])

            with patch.object(burst, "ROOT", root), patch.object(native, "ROOT", root), \
                    patch.object(burst, "collector", return_value=native), patch.object(native, "main", main), \
                    patch.object(native, "run", run), patch.object(native, "tables", return_value=(
                        {}, {}, set(), set(), {}, {})), patch("builtins.print"):
                make = lambda c, raw, gen: burst.receipt(c, raw, generator=gen)
                evidence = {"sdeSha256": "synthetic"}
                save(root / "cases/fits/good.json", {**cases[0], "eft": "different"})
                with self.assertRaisesRegex(AssertionError, "Existing input differs"):
                    burst.capture_batch(args, cases, directory, evidence, make)
                self.assertFalse(directory.exists())
                save(root / "cases/fits/good.json", cases[0])
                with self.assertRaisesRegex(ValueError, "BATCH_INCOMPLETE"):
                    burst.capture_batch(args, cases, directory, evidence, make)
                first, = root.glob("s2-legacy-*")
                self.assertEqual(["good"], read(first / "capture.json")["successes"])
                self.assertIn("synthetic retained failure", read(first / "failures.json")[0]["reason"])
                self.assertFalse(directory.exists())
                self.assertFalse((root / "cases/ref/legacy/good.json").exists())
                failure_bytes = (first / "failures.json").read_bytes()
                fail = False
                commands.clear()
                resumed = burst.capture_batch(args, cases, directory, evidence, make, reuse_capture=first)
                self.assertEqual([("bad", f"sde-fit-ehp-{d}.json") for d in
                                  ("thermal", "kinetic", "explosive")], commands)
                self.assertEqual(["bad", "good"], read(resumed / "capture.json")["successes"])
                self.assertEqual(failure_bytes, (first / "failures.json").read_bytes())
                original_reference = (root / "cases/ref/legacy/good.json").read_bytes()
                receipt_directory = root / "cases/ref/legacy/synthetic-receipt"
                reject_receipt = Mock(side_effect=AssertionError("synthetic receipt failure"))
                with self.assertRaisesRegex(AssertionError, "synthetic receipt failure"):
                    burst.capture_batch(args, cases, receipt_directory, evidence, reject_receipt)
                self.assertFalse(receipt_directory.exists())
                self.assertEqual(original_reference, (root / "cases/ref/legacy/good.json").read_bytes())
                (cli.parent / "NEngine.Core.dll").write_bytes(b"different synthetic build")
                with self.assertRaisesRegex(ValueError, "CACHE_GENERATOR"):
                    burst.capture_batch(args, cases, directory, evidence, make, reuse_capture=first)
                (cli.parent / "NEngine.Core.dll").write_bytes(b"synthetic build")
                bad = first / "bad/metrics.json"
                save(bad, {"reactiveArmorMode": "initial"})
                with self.assertRaisesRegex(ValueError, "BATCH_INCOMPLETE"):
                    burst.capture_batch(args, cases, directory, evidence, make, reuse_capture=first)
                rejected = [p for p in root.glob("s2-legacy-*") if (p / "failures.json").exists()
                            and p not in (first, resumed) and read(p / "failures.json")]
                self.assertIn("CACHE_INPUT: metrics context", read(rejected[0] / "failures.json")[0]["reason"])
                with self.assertRaises(SystemExit):
                    original_main(["--output", str(directory), "--legacy-root", str(root)])
                fake = root / "fake"
                save(fake / "capture.json", {"successes": ["bad", "good", "extra"], "failures": []})
                with patch.object(native, "main", return_value=fake):
                    with self.assertRaisesRegex(ValueError, "BATCH_INCOMPLETE"):
                        burst.capture_batch(args, cases, directory, evidence, make)

    def test_every_retained_receipt_preserves_format_and_closure(self):
        count = 0
        for family in ("armor", "shield", "skirmish", "mining", "information", "expedition"):
            spec = importlib.util.spec_from_file_location(family, ROOT / f"tools/capture/{family}_burst_self.py")
            wrapper = importlib.util.module_from_spec(spec)
            spec.loader.exec_module(wrapper)
            pattern = "expedition-receiver-*.json" if family == "expedition" else "*-self-*.json"
            for path in (ROOT / f"cases/ref/legacy/{family}-burst-self").glob(pattern):
                retained = read(path)
                case = retained["input"]
                raw = Path("synthetic")
                inputs = {"sde-fit.json": retained["analysis"], "fit-all5.json": retained["request"],
                          "metrics.json": retained["context"]}
                with patch.object(burst, "read", side_effect=lambda p: inputs[p.name]), \
                        patch.object(burst, "raw_hashes", return_value=retained.get("rawSha256")), \
                        patch.object(burst.hashlib, "sha256") as digest, patch.object(Path, "read_bytes"):
                    digest.return_value.hexdigest.return_value = retained.get("rawAnalysisSha256")
                    if family in ("shield", "information"):
                        observed = burst.receipt(case, raw, generator=retained["generator"])
                    elif family == "armor":
                        observed = wrapper.receipt(case, raw, retained["analysis"])
                    else:
                        observed = wrapper.receipt(case, raw)
                self.assertEqual(retained, observed)
                if family == "expedition" and case["id"].endswith("-active"):
                    with tempfile.TemporaryDirectory() as temporary:
                        staged = Path(temporary)
                        save(staged / path.name, read(ROOT / "cases/ref/legacy" / path.name))
                        wrapper.validate_pairs([case], staged, [observed])
                        online = read(path.with_name(path.name.replace("-active", "-online")))
                        with self.assertRaises(FileNotFoundError):
                            wrapper.validate_pairs([case, online["input"]], staged, [observed, online])
                        save(staged / (online["input"]["id"] + ".json"),
                             read(ROOT / "cases/ref/legacy" / (online["input"]["id"] + ".json")))
                        wrapper.validate_pairs([case, online["input"]], staged, [observed, online])
                self.assertEqual(path.read_bytes(),
                                 (json.dumps(observed, indent=2, allow_nan=False) + "\n").encode("utf-8"))
                for trace in observed["analysis"]["attributes"].values():
                    self.assertTrue(set(trace["dependencies"]) <= observed["analysis"]["attributes"].keys())
                count += 1
        self.assertEqual(172, count)

if __name__ == "__main__":
    unittest.main()
