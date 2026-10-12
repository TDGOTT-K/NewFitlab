"""Capture-side section regressions, using the exact classifier called by parse_fit."""
from pathlib import Path
import json
import runpy
import sys
import types
import unittest
from unittest.mock import patch

classify = runpy.run_path(str(Path(__file__).resolve().parents[2] / "tools/capture/pyfa/eft_cargo.py"))


def cargo(text):
    return classify["cargo_lines"](text.splitlines(), lambda name: {
        "Drone": "Drone", "Fighter": "Fighter", "Booster": "Implant", "Implant": "Implant",
        "Module": "Module", "Charge": "Charge", "Drone [1]": "Drone"}[name])


class EftCargoTests(unittest.TestCase):
    def test_mixed_cargo_classified_before_drone_and_implant_dispatch(self):
        self.assertEqual({6, 7, 8, 9, 10, 11}, cargo(
            "[Hull, fit]\nModule\n\nDrone x5\n\nBooster\nDrone x3\nBooster x1\n"
            "Charge x40\nModule x2\nFighter x4\nImplant x1"))

    def test_single_cargo_booster_and_explicit_minion_only_cargo(self):
        self.assertEqual({1}, cargo("[Hull, fit]\nBooster x1"))
        for name in ("Drone", "Fighter", "Implant"):
            self.assertEqual({1, 2}, cargo(f"[Hull, fit]\n[Cargo]\n{name} x2"))
        self.assertEqual({3}, cargo("[Hull, fit]\nBooster\n\nDrone x2"))

    def test_legitimate_bays_and_mutation_suffix_keep_counts_and_paths(self):
        self.assertEqual(set(), cargo("[Hull, fit]\nModule\nDrone x5 [1]\n\nFighter x3\n\nImplant"))
        for name in ("Drone", "Fighter"):
            self.assertEqual({3}, cargo(f"[Hull, fit]\n{name} x5\n\n{name} x2"))

    def test_unknown_cargo_is_not_silently_ignored(self):
        with self.assertRaises(KeyError):
            cargo("[Hull, fit]\n[Cargo]\nUnknown x1")

    def test_capture_admits_only_installed_entities_and_audits_all_cargo(self):
        root = Path(__file__).resolve().parents[2] / "tools/capture/pyfa"
        with patch.object(sys, "path", [str(root), *sys.path]):
            capture = runpy.run_path(str(root / "capture.py"))
        values = [("Hull", "Ship"), ("Module", "Module"), ("Drone", "Drone"), ("Booster", "Implant"),
                  ("Charge", "Charge"), ("Fighter", "Fighter")]
        items = {name: types.SimpleNamespace(ID=n, name=name, category=types.SimpleNamespace(name=kind),
                 group=types.SimpleNamespace(name=name, ID=1), attributes={}, isAbyssal=False)
                 for n, (name, kind) in enumerate(values)}

        class Entity:
            def __init__(self, item, **kwargs):
                self.item, self.slot = item, 2
                self.amount = self.amountActive = 0

            def getModifiedItemAttr(self, *args):
                return 5

            def isValidState(self, state):
                return True

            def isDealingDamage(self, **kwargs):
                return False

        class Fit:
            fitted_max = 25

            def __init__(self, ship, name):
                self.ship = ship
                self.modules, self.drones, self.implants = [], [], []
                self.boosters, self.cargo, self.fighters = [], [], []
                self.extraAttributes = {"maxActiveDrones": 5}

            def calculateModifiedAttributes(self):
                for fighter in self.fighters:
                    fighter.fighterSquadronMaxSize = self.fitted_max

        class Fighter(Entity):
            fighterSquadronMaxSize = 6

            @property
            def amount(self):
                return self.fighterSquadronMaxSize if self._amount == -1 else self._amount

            @amount.setter
            def amount(self, value):
                self._amount = -1 if value >= self.fighterSquadronMaxSize else value

        eos = types.ModuleType("eos")
        eos.db = types.SimpleNamespace(getItem=lambda name, **kwargs: items.get(name))
        modules = {"eos": eos, "eos.db": eos.db, "eos.const": types.SimpleNamespace(
            FittingModuleState=types.SimpleNamespace(OFFLINE=0, ONLINE=1, ACTIVE=2, OVERHEATED=3),
            FittingSlot=types.SimpleNamespace(LOW=0, MED=1, HIGH=2, RIG=3, SUBSYSTEM=4))}
        for kind in ("Booster", "Cargo", "Drone", "Fighter", "Implant", "Module",
                     "Ship", "Citadel", "Fit", "Character"):
            cls = {"Fit": Fit, "Fighter": Fighter,
                   "Character": types.SimpleNamespace(getAll5=lambda: None)}.get(kind, Entity)
            modules["eos.saveddata." + kind.lower()] = types.SimpleNamespace(**{kind: cls})
        case = {"id": "capture-cargo", "skills": "all5", "eft": "[Hull, fit]\nModule\n\nDrone x5\n\n"
                "Booster\n\nDrone x3\nBooster x1\nCharge x40\nModule x2\nFighter x4"}
        with patch.dict(sys.modules, modules):
            fit, paths, audited = capture["parse_fit"](case)
            self.assertEqual({"ship", "high:0", "drone:0", "booster:0"}, set(paths))
            self.assertEqual([3, 1, 40, 2, 4], [s.amount for s in fit.cargo])
            self.assertEqual(5, fit.drones[0].amount)
            self.assertEqual({i.ID for i in items.values()}, set(audited))
            self.assertEqual({}, capture["total_exclusions"](fit, audited))
            modules["eos.saveddata.citadel"].Citadel = type("Citadel", (Entity,), {})
            items["Hull"].category.name = "Structure"
            structure, _, _ = capture["parse_fit"]({**case, "eft": "[Hull, structure]"})
            self.assertIsInstance(structure.ship, modules["eos.saveddata.citadel"].Citadel)
            items["Hull"].category.name = "Ship"
            bay, bay_paths, audited = capture["parse_fit"]({**case,
                "eft": "[Hull, fit]\nFighter x25\n\nCharge x40\nFighter x2"})
            self.assertEqual({"ship", "drone:0"}, set(bay_paths))
            self.assertEqual(25, bay.fighters[0].amount)
            self.assertIs(bay, bay.fighters[0].owner)
            self.assertEqual([40, 2], [s.amount for s in bay.cargo])
            self.assertIn("dps.total", capture["total_exclusions"](bay, audited))
            # Assign after fitted size changes: six must not follow the old full-squadron sentinel to 25.
            partial, _, _ = capture["parse_fit"]({**case, "eft": "[Hull, fit]\nFighter x6"})
            self.assertEqual(6, partial.fighters[0].amount)
            with self.assertRaisesRegex(ValueError, "FIGHTER_QUANTITY:.*requested 26, observed 25"):
                capture["parse_fit"]({**case, "eft": "[Hull, fit]\nFighter x26"})
            with self.assertRaisesRegex(ValueError, "Unknown Pyfa item"):
                capture["parse_fit"]({**case, "eft": "[Hull, fit]\n[Cargo]\nUnknown x1"})
            # Exercise the real parse/finish/audit boundary without requiring an eos database in CI.
            with patch.object(sys, "path", [str(root.parent), str(root), *sys.path]):
                audit = types.SimpleNamespace(**runpy.run_path(str(root.parent / "recorded_cargo.py")))
            collector = types.SimpleNamespace(**capture)
            receipt = json.loads((root.parents[2] / "cases/ref/pyfa/cargo-projection/kb-45649.json").read_text())
            for row in receipt["cargo"]:
                items[row["name"]] = types.SimpleNamespace(ID=row["typeId"], name=row["name"],
                    category=types.SimpleNamespace(name="Charge"), attributes={}, isAbyssal=False,
                    group=types.SimpleNamespace(ID=1))
            for tid, name in zip((40557, 40560, 40561), ("Dragonfly II", "Ametat II", "Malleus II")):
                items[name] = types.SimpleNamespace(ID=tid, name=name,
                    category=types.SimpleNamespace(name="Fighter"), attributes={}, isAbyssal=False,
                    group=types.SimpleNamespace(ID=1))
            komodo = {**case, "id": "kb-45649", "eft": "[Hull, fit]\nModule\n\n"
                "Dragonfly II x9\nAmetat II x6\nMalleus II x6\n\n" + "\n".join(
                    f"{r['name']} x{r['quantity']}" for r in receipt["cargo"])}
            Fit.fitted_max = 6
            with self.assertRaisesRegex(ValueError, "FIGHTER_QUANTITY:.*requested 9, observed 6"):
                collector.parse_fit(komodo)
            rejected, _, gap = audit.projection(komodo, collector, None)
            self.assertEqual(receipt["cargo"], gap["cargo"])
            self.assertEqual([9, 6, 6], [r["quantity"] for r in gap["recordedFighters"]])
            self.assertTrue(all(f.owner is rejected for f in rejected.fighters))
            self.assertFalse(gap["referenceCertified"])
            self.assertEqual("parse_fit/finish_fit", gap["blocker"]["stage"])
            with patch.object(collector, "parse_fit", side_effect=ValueError("FIGHTER_QUANTITY: unexpected")):
                with self.assertRaisesRegex(AssertionError, "unexpected"):
                    audit.projection(komodo, collector, None)
            with patch.object(collector, "parse_fit", side_effect=RuntimeError("unexpected calculation failure")):
                with self.assertRaisesRegex(RuntimeError, "unexpected calculation failure"):
                    audit.projection(komodo, collector, None)
            with patch.object(collector, "parse_fit", return_value=(rejected, {}, {})):
                with self.assertRaisesRegex(AssertionError, "must reject"):
                    audit.projection(komodo, collector, None)
            parse = collector._parse_fit
            def corrupted(case, sde):
                result = parse(case, sde)
                if field == "cargo":
                    result[0].cargo[-1].amount -= 1
                else:
                    result[3]["drone:0"] = 8
                return result
            for field in ("cargo", "fighters"):
                with patch.object(collector, "_parse_fit", corrupted), self.assertRaises(AssertionError):
                    audit.projection(komodo, collector, None)
            Fit.fitted_max = 9
            with self.assertRaisesRegex(AssertionError, "now capturable"):
                audit.projection(komodo, collector, None)


if __name__ == "__main__":
    unittest.main()
