"""#916: new-only heavy-assault missile controls through pinned native Pyfa fitted APIs.

Reuse the verified deletion-free parser/scalar without running older controls or general capture.main.
Gamedata is read-only, saveddata in memory. No hand-authored reference output or replacement math.
"""
import argparse
import importlib.util
import json
from pathlib import Path

spec = importlib.util.spec_from_file_location("missile_capture", Path(__file__).with_name("rocket_application.py"))
native = importlib.util.module_from_spec(spec)
spec.loader.exec_module(native)

FIXTURE = native.ROOT / "tests/fixtures/missile-application-v4/pyfa.json"


def cases():
    modifiers = ["Ballistic Control System II", "Missile Guidance Enhancer II",
                 "Missile Guidance Computer II, Missile Precision Script",
                 "Medium Warhead Rigor Catalyst I", "Medium Warhead Flare Catalyst I"]
    for name, charge, level, boosted, state in (
            ("basic", "Scourge Heavy Assault Missile", 0, False, "active"),
            ("skills", "Scourge Heavy Assault Missile", 5, True, "active"),
            ("faction", "Caldari Navy Mjolnir Heavy Assault Missile", 5, True, "active"),
            ("rage", "Inferno Rage Heavy Assault Missile", 5, True, "active"),
            ("javelin", "Nova Javelin Heavy Assault Missile", 5, True, "active"),
            ("overload", "Scourge Heavy Assault Missile", 5, True, "overload")):
        launcher = "Heavy Assault Missile Launcher II" if boosted else "Heavy Assault Missile Launcher I"
        lines = [f"{launcher}, {charge}", *(modifiers if boosted else [])]
        yield {"id": "ham-" + name, "eft": f"[Caracal, ham-{name}]\n" + "\n".join(lines),
               "skills": {"default": level, "levels": {}},
               "states": {"high:0": state, **({"med:0": "active"} if boosted else {})}}


def support(sde):
    # Preserve every published type/effect/compatibility declaration; names never select supported families.
    return native.support(sde, launcher=771, ordinary=772, advanced=654, counts=(14, 16, 8))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("pyfa", "db", "sde"):
        parser.add_argument("--" + name, type=Path, required=True)
    parser.add_argument("--validate", action="store_true")
    args = parser.parse_args()
    if FIXTURE.exists() and not args.validate:
        raise ValueError("Existing HAM controls are preserved; no receipt-only recapture")
    result = native.capture(args, configurations=cases(), declarations=support, collector=Path(__file__))
    if args.validate:
        retained = json.loads(FIXTURE.read_text(encoding="utf-8"))
        # Historical collector/parser fingerprints are not new upstream identities or numerical answers.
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
