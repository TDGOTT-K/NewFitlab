"""#921: new conventional advanced-light controls using unchanged pinned native fitted APIs.

Reuse the deletion-free parser/scalar, read-only gamedata and in-memory saveddata.
No older recapture, hand-authored reference answers or replacement application arithmetic.
"""
import argparse
import importlib.util
import json
from pathlib import Path

spec = importlib.util.spec_from_file_location("missile_capture", Path(__file__).with_name("rocket_application.py"))
native = importlib.util.module_from_spec(spec)
spec.loader.exec_module(native)

FIXTURE = native.ROOT / "tests/fixtures/missile-application-v8/pyfa.json"


def cases():
    modifiers = ["Ballistic Control System II", "Missile Guidance Enhancer II",
                 "Missile Guidance Computer II, Missile Precision Script",
                 "Small Warhead Rigor Catalyst I", "Small Warhead Flare Catalyst I"]
    for name, charge, level, boosted, state in (
            ("basic-fury", "Scourge Fury Light Missile", 0, False, "active"),
            ("skills-fury", "Scourge Fury Light Missile", 5, True, "active"),
            ("ordinary", "Inferno Light Missile", 5, True, "active"),
            ("faction", "Caldari Navy Mjolnir Light Missile", 5, True, "active"),
            ("precision", "Nova Precision Light Missile", 5, True, "active"),
            ("overload", "Scourge Fury Light Missile", 5, True, "overload")):
        identifier = "advanced-light-" + name
        lines = [f"Light Missile Launcher II, {charge}", *(modifiers if boosted else [])]
        yield {"id": identifier, "eft": f"[Corax, {identifier}]\n" + "\n".join(lines),
               "skills": {"default": level, "levels": {}},
               "states": {"high:0": state, **({"med:0": "active"} if boosted else {})}}


def support(sde):
    return {"excludedWithoutLauncherMarker": [32461], **native.support(
        sde, launcher=509, ordinary=384, advanced=653, counts=(11, 17, 8), non_missile_launchers=(32461,))}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("pyfa", "db", "sde"):
        parser.add_argument("--" + name, type=Path, required=True)
    args = parser.parse_args()
    if FIXTURE.exists():
        raise ValueError("Existing advanced-light controls are preserved; no receipt-only recapture")
    result = native.capture(args, configurations=cases(), declarations=support, collector=Path(__file__))
    FIXTURE.parent.mkdir(parents=True, exist_ok=True)
    with FIXTURE.open("x", encoding="utf-8", newline="\n") as stream:
        stream.write(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + "\n")


if __name__ == "__main__":
    main()
