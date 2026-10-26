"""#914: new-only fitted heavy-missile controls through verified pinned native Pyfa APIs.

Reuse the rocket collector's deletion-free bootstrap/parser/scalar; do not run old cases, setup,
general capture.main or teardown. Gamedata is read-only and saveddata is in memory. No reference
answers, alternate formula, flight, reload or sustainability assumptions are manually supplied.
"""
import argparse
import importlib.util
import json
from pathlib import Path

spec = importlib.util.spec_from_file_location("missile_capture", Path(__file__).with_name("rocket_application.py"))
native = importlib.util.module_from_spec(spec)
spec.loader.exec_module(native)

FIXTURE = native.ROOT / "tests/fixtures/missile-application-v3/pyfa.json"


def cases():
    modifiers = ["Ballistic Control System II", "Missile Guidance Enhancer II",
                 "Missile Guidance Computer II, Missile Precision Script",
                 "Medium Warhead Rigor Catalyst I", "Medium Warhead Flare Catalyst I"]
    for name, charge, level, boosted, state in (
            ("basic", "Scourge Heavy Missile", 0, False, "active"),
            ("skills", "Scourge Heavy Missile", 5, True, "active"),
            ("faction", "Caldari Navy Mjolnir Heavy Missile", 5, True, "active"),
            ("fury", "Inferno Fury Heavy Missile", 5, True, "active"),
            ("precision", "Nova Precision Heavy Missile", 5, True, "active"),
            ("overload", "Scourge Heavy Missile", 5, True, "overload")):
        launcher = "Heavy Missile Launcher II" if boosted else "Heavy Missile Launcher I"
        lines = [f"{launcher}, {charge}", *(modifiers if boosted else [])]
        yield {"id": "heavy-" + name, "eft": f"[Caracal, heavy-{name}]\n" + "\n".join(lines),
               "skills": {"default": level, "levels": {}},
               "states": {"high:0": state, **({"med:0": "active"} if boosted else {})}}


def support(sde):
    # Pinned published family counts are independent of names; all type/effect/compatibility rows are retained.
    return native.support(sde, launcher=510, ordinary=385, advanced=655, counts=(12, 16, 8))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("pyfa", "db", "sde"):
        parser.add_argument("--" + name, type=Path, required=True)
    parser.add_argument("--validate", action="store_true")
    args = parser.parse_args()
    if FIXTURE.exists() and not args.validate:
        raise ValueError("Existing heavy controls are preserved; no receipt-only recapture")
    result = native.capture(args, configurations=cases(), declarations=support, collector=Path(__file__))
    if args.validate:
        retained = json.loads(FIXTURE.read_text(encoding="utf-8"))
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
