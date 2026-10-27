"""#929: new conventional cruise-FoF successful-impact controls from unchanged pinned fitted APIs.

Read-only gamedata and in-memory saveddata; reuse the verified native parser/scalar and declaration audit.
No earlier recapture, target acquisition, flight/reload model or hand-authored reference arithmetic.
"""
import argparse
import importlib.util
import json
from pathlib import Path

spec = importlib.util.spec_from_file_location(
    "auto_light_capture", Path(__file__).with_name("auto_light_application.py"))
audit = importlib.util.module_from_spec(spec)
spec.loader.exec_module(audit)
native = audit.native
FIXTURE = native.ROOT / "tests/fixtures/missile-application-v11/pyfa.json"


def cases():
    modifiers = ["Ballistic Control System II", "Missile Guidance Enhancer II",
                 "Missile Guidance Computer II, Missile Precision Script",
                 "Large Warhead Rigor Catalyst I", "Large Warhead Flare Catalyst I"]
    for name, charge, level, boosted, state in (
            ("basic", "Scourge Auto-Targeting Cruise Missile I", 0, False, "active"),
            ("skills", "Scourge Auto-Targeting Cruise Missile I", 5, True, "active"),
            ("legion", "Legion Mjolnir Auto-Targeting Cruise Missile", 5, True, "active"),
            ("thermal", "Inferno Auto-Targeting Cruise Missile I", 5, True, "active"),
            ("explosive", "Nova Auto-Targeting Cruise Missile I", 5, True, "active"),
            ("overload", "Scourge Auto-Targeting Cruise Missile I", 5, True, "overload")):
        identifier = "auto-cruise-" + name
        launcher = "Cruise Missile Launcher II" if boosted else "Cruise Missile Launcher I"
        lines = [f"{launcher}, {charge}", *(modifiers if boosted else [])]
        yield {"id": identifier, "eft": f"[Raven, {identifier}]\n" + "\n".join(lines),
               "skills": {"default": level, "levels": {}},
               "states": {"high:0": state, **({"med:0": "active"} if boosted else {})}}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("pyfa", "db", "sde"):
        parser.add_argument("--" + name, type=Path, required=True)
    args = parser.parse_args()
    if FIXTURE.exists():
        raise ValueError("Existing cruise-FoF controls are preserved; no receipt-only recapture")
    declarations = lambda sde: audit.support(sde, launcher=506, charge=396, counts=(20, 8), excluded=())
    result = native.capture(args, configurations=cases(), declarations=declarations, collector=Path(__file__))
    result["generator"]["declarationAuditSha256"] = native.digest(Path(audit.__file__).read_bytes())
    FIXTURE.parent.mkdir(parents=True, exist_ok=True)
    with FIXTURE.open("x", encoding="utf-8", newline="\n") as stream:
        stream.write(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + "\n")


if __name__ == "__main__":
    main()
