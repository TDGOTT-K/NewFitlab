"""Collector routing regressions reuse retained captures; no native execution or answer writes."""
import copy
import gzip
import importlib.util
import json
from pathlib import Path
from types import SimpleNamespace
import unittest
from unittest.mock import Mock, patch

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("combat_capture", ROOT / "tools/capture/combat/capture.py")
CAPTURE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(CAPTURE)


class CombatCaptureFamiliesTests(unittest.TestCase):
    def test_retained_heat_orbit_and_carrier_exports_keep_distinct_paths_and_provenance(self):
        paths = sorted((ROOT / "cases/combat/commands").glob("combat-heat-*.json"))
        paths += sorted((ROOT / "cases/combat").glob("combat-drone-orbit-*.json"))
        paths += sorted((ROOT / "cases/combat").glob("combat-drone-carrier-*.json"))
        self.assertEqual(40, len(paths))
        for path in paths:
            with self.subTest(case=path.stem):
                scenario = CAPTURE.legacy.read(path)
                carrier = CAPTURE.carrier_loss({"id": path.stem})
                raw_path = ROOT / f"cases/ref/legacy/combat-raw/{path.stem}.json"
                if carrier:
                    raw_path = raw_path.with_suffix(".json.gz")
                    raw = json.loads(gzip.decompress(raw_path.read_bytes()))
                else:
                    raw = CAPTURE.legacy.read(raw_path)
                reference = CAPTURE.legacy.read(ROOT / f"cases/ref/legacy/{path.stem}.json")
                config = {k: scenario[k] for k in ("id", "schemaVersion", "group")}
                heat = "heatFits" in raw["setup"]
                if "sourceHeat" in raw["setup"]:
                    config["sourceHeat"] = raw["setup"]["sourceHeat"]
                if "captureFamily" in scenario:
                    config["captureFamily"] = scenario["captureFamily"]
                    raw_config = raw["config"]
                elif carrier:
                    raw_config = raw["sourceConfig"]
                else:
                    raw_config = config
                core = Mock()
                core.read_bytes.return_value = b"unchanged native build"
                with patch.object(CAPTURE.legacy, "read", return_value=copy.deepcopy(raw["capture"])), \
                        patch.object(CAPTURE.heat_projection, "project") as project, \
                        patch.object(CAPTURE, "write") as write, patch("builtins.print"):
                    CAPTURE.export(raw_config, raw["request"], raw["setup"], ROOT, core,
                        CAPTURE.legacy.FROZEN_COMMIT,
                        {"source": {"sha256": reference["generator"]["sourceSha256"]}},
                        SimpleNamespace(validate=True), ROOT)
                self.assertEqual(int(heat), project.call_count)
                case_call, reference_call, raw_call = write.call_args_list
                self.assertEqual(path, case_call.args[0])
                self.assertEqual(scenario, case_call.args[1])
                expected = copy.deepcopy(reference)
                expected["generator"]["coreDllSha256"] = CAPTURE.digest(core.read_bytes())
                self.assertEqual(expected, reference_call.args[1])
                self.assertEqual(raw_path, raw_call.args[0])
                self.assertEqual(raw, raw_call.args[1])
                self.assertEqual(heat and scenario["schemaVersion"] == 21, raw_call.kwargs["compact"])

    def test_source_burnout_and_drone_orbit_entrypoints_cannot_be_combined(self):
        for flags in (("--source-burnout", "--drone-orbit"), ("--source-heat", "--carrier-loss"),
                      ("--drone-orbit", "--carrier-loss")):
            with self.subTest(flags=flags), patch("sys.argv", ["capture.py", *flags]), \
                    patch.object(CAPTURE.legacy, "build") as build, patch("sys.stderr"):
                with self.assertRaises(SystemExit) as error:
                    CAPTURE.main()
                self.assertEqual(2, error.exception.code)
                build.assert_not_called()

    def test_runtime_derived_burnout_configs_keep_all_fourteen_original_bindings(self):
        authored = CAPTURE.legacy.read(ROOT / "tools/capture/combat/source_heat_scenarios.json")
        self.assertEqual(17, len(authored))
        sources = [c for c in authored if c["id"].startswith("combat-heat-source-")
                   and not c["id"].endswith("injector")]
        arguments = ["capture.py", "--source-burnout", "--offline-stage", "extract", "--work", str(ROOT)]
        for config in sources:
            arguments += ["--case", config["id"] + "-burnout"]
        with patch("sys.argv", arguments), patch.object(CAPTURE, "offline_extract") as extract, \
                patch.object(CAPTURE.legacy, "build") as build:
            CAPTURE.main()
        generated = extract.call_args.args[1]
        self.assertEqual(14, len(generated))
        self.assertEqual([s["id"] + "-burnout" for s in sources], [c["id"] for c in generated])
        for config in generated:
            raw = CAPTURE.legacy.read(ROOT / f"cases/ref/legacy/combat-raw/{config['id']}.json")
            self.assertEqual(raw["request"]["seed"], config["seed"])
            for key in ("heatCommands", "sourceHeat", "observeAtUs", "requiredBurnouts"):
                self.assertEqual(raw["setup"][key], config[key])
        build.assert_not_called()


if __name__ == "__main__":
    unittest.main()
