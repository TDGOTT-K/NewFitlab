"""#919: new-only conventional torpedo controls through pinned native Pyfa fitted APIs.

Reuse the verified deletion-free parser/scalar without running earlier controls or capture.main.
Gamedata is read-only and saveddata in memory. No hand-authored answers or replacement math.
"""
import argparse
import importlib.util
import json
from pathlib import Path

spec = importlib.util.spec_from_file_location("missile_capture", Path(__file__).with_name("rocket_application.py"))
native = importlib.util.module_from_spec(spec)
spec.loader.exec_module(native)

FIXTURE = native.ROOT / "tests/fixtures/missile-application-v6/pyfa.json"


def cases():
    modifiers = ["Ballistic Control System II", "Missile Guidance Enhancer II",
                 "Missile Guidance Computer II, Missile Precision Script",
                 "Large Warhead Rigor Catalyst I", "Large Warhead Flare Catalyst I"]
    for name, charge, level, boosted, state in (
            ("basic", "Scourge Torpedo", 0, False, "active"),
            ("skills", "Scourge Torpedo", 5, True, "active"),
            ("faction", "Caldari Navy Mjolnir Torpedo", 5, True, "active"),
            ("rage", "Inferno Rage Torpedo", 5, True, "active"),
            ("javelin", "Nova Javelin Torpedo", 5, True, "active"),
            ("overload", "Scourge Torpedo", 5, True, "overload")):
        launcher = "Torpedo Launcher II" if boosted else "Torpedo Launcher I"
        lines = [f"{launcher}, {charge}", *(modifiers if boosted else [])]
        yield {"id": "torpedo-" + name, "eft": f"[Raven, torpedo-{name}]\n" + "\n".join(lines),
               "skills": {"default": level, "levels": {}},
               "states": {"high:0": state, **({"med:0": "active"} if boosted else {})}}


def support(sde):
    # Declarations, not names: ordinary torpedoes use chargeGroup3, advanced use chargeGroup1.
    return native.support(sde, launcher=508, ordinary=89, advanced=657, counts=(22, 16, 8))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("pyfa", "db", "sde"):
        parser.add_argument("--" + name, type=Path, required=True)
    parser.add_argument("--validate", action="store_true")
    args = parser.parse_args()
    if FIXTURE.exists() and not args.validate:
        raise ValueError("Existing torpedo controls are preserved; no receipt-only recapture")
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
