"""Recorded loss conversion boundaries; no killboard, SDE or oracle dependency."""
from pathlib import Path
import runpy
import unittest

convert = runpy.run_path(str(Path(__file__).resolve().parents[2] / "tools/capture/import_kb_fits.py"))
TYPES = {1: ("Hull", 6), 2: ("Module", 7), 3: ("Charge", 8), 4: ("Drone", 18),
         5: ("Fighter", 87), 6: ("Cargo", 17), 7: ("Abyssal Module", 7)}


def row(items, eft=None):
    return {"shipTypeId": 1, "source": {"kind": "loss", "killmailId": 123,
            "killmailUrl": "https://zkillboard.com/kill/123/", "killmailHash": "hash"},
            "fit": {"eft": eft, "items": items}}


def item(tid, flag, destroyed=1, dropped=0, children=None):
    return {"item_type_id": tid, "flag": flag, "quantity_destroyed": destroyed,
            "quantity_dropped": dropped, "items": children or []}


class KillmailEftTests(unittest.TestCase):
    def test_empty_hull_and_provenance(self):
        case = convert["make_case"](row([]), TYPES)
        self.assertEqual("[Hull, Recorded loss 123]", case["eft"])
        self.assertIn("https://zkillboard.com/kill/123/", case["source"])
        self.assertIn("killmail 123, hash hash", case["source"])

    def test_all_rack_boundaries_and_empty_slots(self):
        for first, last, rack in convert["RACKS"]:
            eft = convert["killmail_eft"](row([item(2, first), item(7, last)]), TYPES)
            self.assertEqual(last - first - 1, eft.count(f"[Empty {rack} slot]"))
            self.assertIn("\nModule\n", eft)
            self.assertTrue(eft.endswith("Abyssal Module"))

    def test_quantity_merging_charges_bays_and_nested_cargo(self):
        items = [item(2, 27), item(3, 27, 2, 4), item(4, 87, 2, 3), item(5, 158, 1, 2),
                 item(6, 5, 2, 1, [item(2, 11), item(6, 0, 7)]), item(6, 155, 5), item(6, 174, 4)]
        eft = convert["killmail_eft"](row(items), TYPES)
        self.assertIn("Module, Charge", eft)
        self.assertIn("Drone x5", eft)
        self.assertIn("Fighter x3", eft)
        self.assertIn("Module x1", eft)
        self.assertIn("Cargo x19", eft)
        self.assertNotIn("Empty Low", eft)
        self.assertEqual(eft, convert["killmail_eft"](row(list(reversed(items))), TYPES))

    def test_existing_eft_unchanged_and_invalid_slot_not_invented(self):
        self.assertEqual("existing EFT", convert["make_case"](row([], "existing EFT"), TYPES)["eft"])
        with self.assertRaisesRegex(ValueError, "Unrepresentable recorded slot"):
            convert["killmail_eft"](row([item(2, 11, 2)]), TYPES)
        with self.assertRaises(KeyError):
            convert["killmail_eft"](row([item(999, 11)]), TYPES)


if __name__ == "__main__":
    unittest.main()
