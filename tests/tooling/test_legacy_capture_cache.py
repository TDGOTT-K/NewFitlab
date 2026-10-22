"""Cache-context regressions use synthetic inputs, not numerical reference answers."""
import importlib.util
import json
from pathlib import Path
import tempfile
import unittest

PATH = Path(__file__).resolve().parents[2] / "tools/capture/legacy_cache.py"
SPEC = importlib.util.spec_from_file_location("legacy_cache", PATH)
CACHE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(CACHE)


class CacheInputTests(unittest.TestCase):
    def test_reception_and_each_ehp_context_must_match_in_both_directions(self):
        with tempfile.TemporaryDirectory() as temporary:
            previous, current = Path(temporary) / "previous", Path(temporary) / "current"
            previous.mkdir()
            current.mkdir()
            eft = "[Prophecy, synthetic cache input]"
            (previous / "source.eft").write_text(eft, encoding="utf-8")
            for directory in (previous, current):
                (directory / "fit-all5.json").write_text('{}', encoding="utf-8")
            read = lambda path: json.loads(path.read_text(encoding="utf-8"))
            for damage in (None, "em", "thermal", "kinetic", "explosive"):
                filename = f"metrics-ehp-{damage}.json" if damage else "metrics.json"
                context = {"reactiveArmorMode": "initial"}
                if damage:
                    context["incomingDamage"] = {d: int(d == damage)
                        for d in ("em", "thermal", "kinetic", "explosive")}
                for reception in (False, True):
                    expected = dict(context, areaEffectMode="assume_self_reception") if reception else context
                    options = ("--fit", current / "fit-all5.json", "--metrics", current / filename)
                    for directory in (previous, current):
                        (directory / filename).write_text(json.dumps(expected), encoding="utf-8")
                    CACHE.validate_inputs(previous, current, eft, "sde-fit", options, read)
                    different = context if reception else dict(context, areaEffectMode="assume_self_reception")
                    (previous / filename).write_text(json.dumps(different), encoding="utf-8")
                    with self.assertRaisesRegex(ValueError, "CACHE_INPUT: metrics context"):
                        CACHE.validate_inputs(previous, current, eft, "sde-fit", options, read)
                if damage:
                    (previous / filename).write_text(json.dumps(dict(expected, incomingDamage={})), encoding="utf-8")
                    with self.assertRaisesRegex(ValueError, "CACHE_INPUT: metrics context"):
                        CACHE.validate_inputs(previous, current, eft, "sde-fit", options, read)
            CACHE.validate_inputs(previous, current, eft, "sde-eft-import", (), read)
            (previous / "fit-all5.json").write_text('{"different":true}', encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "CACHE_INPUT: native fit"):
                CACHE.validate_inputs(previous, current, eft, "sde-warp-time", (), read)
            with self.assertRaisesRegex(ValueError, "CACHE_INPUT: EFT"):
                CACHE.validate_inputs(previous, current, "different EFT", "sde-eft-import", (), read)


if __name__ == "__main__":
    unittest.main()
