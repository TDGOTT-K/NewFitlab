"""#920: new-only rapid-light/heavy initial-cycle controls through pinned native Pyfa APIs.

Reuse the verified deletion-free parser/scalar, read-only gamedata and in-memory saveddata.
No older recapture, reference answers written by hand, replacement math or sustained/reload model.
"""
import argparse
import importlib.util
import json
from pathlib import Path

spec = importlib.util.spec_from_file_location("missile_capture", Path(__file__).with_name("rocket_application.py"))
native = importlib.util.module_from_spec(spec)
spec.loader.exec_module(native)

FIXTURE = native.ROOT / "tests/fixtures/missile-application-v7/pyfa.json"


def cases():
    for family, hull, size in (("Light", "Caracal", "Medium"), ("Heavy", "Raven", "Large")):
        modifiers = ["Ballistic Control System II", "Missile Guidance Enhancer II",
                     "Missile Guidance Computer II, Missile Precision Script",
                     f"{size} Warhead Rigor Catalyst I", f"{size} Warhead Flare Catalyst I"]
        for name, charge, level, boosted, state in (
                ("basic", f"Scourge {family} Missile", 0, False, "active"),
                ("skills", f"Scourge {family} Missile", 5, True, "active"),
                ("faction", f"Caldari Navy Mjolnir {family} Missile", 5, True, "active"),
                ("fury", f"Inferno Fury {family} Missile", 5, True, "active"),
                ("precision", f"Nova Precision {family} Missile", 5, True, "active"),
                ("overload", f"Scourge {family} Missile", 5, True, "overload")):
            launcher = f"Rapid {family} Missile Launcher {'II' if boosted else 'I'}"
            identifier = f"rapid-{family.lower()}-{name}"
            lines = [f"{launcher}, {charge}", *(modifiers if boosted else [])]
            yield {"id": identifier, "eft": f"[{hull}, {identifier}]\n" + "\n".join(lines),
                   "skills": {"default": level, "levels": {}},
                   "states": {"high:0": state, **({"med:0": "active"} if boosted else {})}}


def support(sde):
    # Rapid source groups are NOT the normal-launcher groups declared by their compatible charges.
    return {
        "rapidLight": {"mappedLauncherGroup": 509, **native.support(
            sde, launcher=511, ordinary=384, advanced=653, counts=(12, 17, 8), mapped_launcher=509)},
        "rapidHeavy": {"mappedLauncherGroup": 510, **native.support(
            sde, launcher=1245, ordinary=385, advanced=655, counts=(20, 16, 8), mapped_launcher=510)}}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("pyfa", "db", "sde"):
        parser.add_argument("--" + name, type=Path, required=True)
    parser.add_argument("--validate", action="store_true")
    args = parser.parse_args()
    if FIXTURE.exists() and not args.validate:
        raise ValueError("Existing rapid controls are preserved; no receipt-only recapture")
    result = native.capture(args, configurations=cases(), declarations=support, collector=Path(__file__))
    if args.validate:
        retained = json.loads(FIXTURE.read_text(encoding="utf-8"))
        # Collector/parser fingerprints describe the historical capture, not the numerical reference.
        for value in (retained, result):
            for key in ("collectorSha256", "parserSha256"):
                value["generator"].pop(key)
        assert retained == result
    else:
        FIXTURE.parent.mkdir(parents=True, exist_ok=True)
        with FIXTURE.open("x", encoding="utf-8", newline="\n") as stream:
            stream.write(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + "\n")


if __name__ == "__main__":
    main()
