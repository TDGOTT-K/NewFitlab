"""Projection regressions use a small input specimen, not hand-authored combat reference answers."""
import copy
import importlib.util
from pathlib import Path
import unittest

PATH = Path(__file__).resolve().parents[2] / "tools/capture/legacy-bench/convert.py"
SPEC = importlib.util.spec_from_file_location("legacy_bench_convert", PATH)
BENCH = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(BENCH)
SUMMARY_SPEC = importlib.util.spec_from_file_location("legacy_bench_summary", PATH.with_name("summarize.py"))
SUMMARY = importlib.util.module_from_spec(SUMMARY_SPEC)
SUMMARY_SPEC.loader.exec_module(SUMMARY)


def specimen():
    refs = {"signature": 35, "lockRange": 22500, "capacitor": 250, "lockDuration": 1,
            "damage": 15, "cycle": 1.242, "cost": 0, "range": 1280, "tracking": 437,
            "resolution": 40000, "falloff": 6450, "reload": 10}
    def ref(key):
        return "test/" + key
    ability = {"id": "gun1", "mechanism": "direct", "effects": [],
               "stats": {k: ref(v) for k, v in {"damage": "damage", "cycle": "cycle",
                                               "capacitorCost": "cost", "range": "range"}.items()},
               "turret": {"trackingRef": ref("tracking"), "signatureResolutionRef": ref("resolution"),
                          "falloffRef": ref("falloff")}, "reload": {"capacity": 200, "reserve": 0,
                          "durationRef": ref("reload"), "automatic": False, "cargoKey": None},
               "ammo": 3, "ammoPerActivation": 1, "damageProfile": {"em": 0, "explosive": 1,
                                                                      "kinetic": 0, "thermal": 0}}
    ship = {"id": "ship0", "team": "red", "position": {"x": 0, "y": 0, "z": 0},
            "velocity": {"x": 0, "y": 0, "z": 0}, "abilities": [ability],
            "capacitorRecharge": {"capacity": 250, "rechargeSeconds": 125},
            "shieldRecharge": {"capacity": 450, "rechargeSeconds": 625},
            "defense": {"layers": [{"name": name, "capacity": 450, "hitpoints": 450,
                                   "resonances": {"em": 1, "explosive": 1, "kinetic": 1, "thermal": 1}}
                                  for name in ("shield", "armor", "hull")]},
            **{k + "Ref": ref(v) for k, v in {"signatureRadius": "signature", "lockRange": "lockRange",
                                            "capacitor": "capacitor", "lockDuration": "lockDuration"}.items()}}
    scenario = {"id": "fleet-script-2", "seed": 17, "timeLimitUs": 8_000_000, "ships": [ship],
                "attributes": {"objects": [{"id": "test", "attributes": {
                    key: {"base": {"op": "constant", "value": value}} for key, value in refs.items()}}]}}
    fit = {"shipTypeId": 587, "omittedSkills": "untrained", "skills": {"3327": 5},
           "items": [{"id": "gun1", "slotIndex": 0, "typeId": 484, "chargeTypeId": 178}]}
    return scenario, {"participants": [{"id": "ship0", "fit": fit}]}


class ProjectionTests(unittest.TestCase):
    def test_values_units_and_explicit_lock_gap(self):
        scenario, request = specimen()
        result = BENCH.convert(scenario, request)
        ship = result["scenario"]["ships"][0]
        self.assertEqual(1_242_000, ship["modules"][0]["cycleUs"])
        self.assertEqual(10_000_000, ship["modules"][0]["reloadDurationUs"])
        self.assertEqual(["ship1"], ship["lockedTargets"])
        self.assertEqual(0, result["fits"][0]["skills"]["defaultLevel"])
        self.assertIn("not implemented", result["mapping"]["lockGap"])

    def test_nonconstant_and_moving_inputs_rejected(self):
        scenario, request = specimen()
        invalid = copy.deepcopy(scenario)
        invalid["attributes"]["objects"][0]["attributes"]["cycle"]["base"]["op"] = "multiply"
        with self.assertRaisesRegex(ValueError, "Nonconstant"):
            BENCH.convert(invalid, request)
        scenario["ships"][0]["velocity"]["y"] = 1
        with self.assertRaisesRegex(ValueError, "stationary"):
            BENCH.convert(scenario, request)

    def test_unmapped_fields_remain_visible(self):
        scenario, request = specimen()
        scenario["newPolicy"] = "future"
        scenario["ships"][0]["newShipField"] = 7
        result = BENCH.convert(scenario, request)["mapping"]["unmappedFields"]
        self.assertIn("newPolicy", result["scenario"])
        self.assertIn("newShipField", result["ships/ship0"])

    def test_other_fit_not_guessed(self):
        scenario, request = specimen()
        request["participants"][0]["fit"]["items"][0]["typeId"] = 999
        with self.assertRaisesRegex(ValueError, "Unsupported fit item"):
            BENCH.convert(scenario, request)

    def test_overlapping_worker_time_not_double_subtracted(self):
        def stage(ms, allocated=0):
            return {"milliseconds": ms, "allocatedBytes": allocated}
        cli = {"role": "cli", "stages": {"simulation.run": stage(100, 1000),
               "controller.roundtrip": stage(40, 100), "simulation.observation": stage(10),
               "process.managed-main": stage(120, 1200)}}
        worker = {"role": "worker", "stages": {"worker.observation-prepare": stage(20),
                  "worker.strategy-and-output-encode": stage(5), "process.managed-main": stage(40, 500)}}
        result = SUMMARY.legacy_metrics({"wallMs": 125, "profiles": [cli, worker, worker]})
        self.assertEqual(60, result["engineMs"])
        self.assertEqual(50, result["coreMs"])
        self.assertEqual(900, result["engineAllocatedBytes"])
        self.assertEqual(2200, result["managedMainAllocatedBytes"])


if __name__ == "__main__":
    unittest.main()
