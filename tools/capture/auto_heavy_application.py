"""#927: new conventional heavy-FoF fitted controls, not acquisition/range/runtime observations.

Reuse verified native fitted APIs/scalar and the declaration audit without rerunning earlier controls.
Readonly gamedata, in-memory saveddata; no setup/build/teardown or hand-authored reference arithmetic.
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
FIXTURE = native.ROOT / "tests/fixtures/missile-application-v10/pyfa.json"


def cases():
    modifiers = ["Ballistic Control System II", "Missile Guidance Enhancer II",
                 "Missile Guidance Computer II, Missile Precision Script",
                 "Medium Warhead Rigor Catalyst I", "Medium Warhead Flare Catalyst I"]
    for name, charge, level, boosted, state in (
            ("basic", "Scourge Auto-Targeting Heavy Missile I", 0, False, "active"),
            ("skills", "Scourge Auto-Targeting Heavy Missile I", 5, True, "active"),
            ("legion", "Legion Mjolnir Auto-Targeting Heavy Missile", 5, True, "active"),
            ("thermal", "Inferno Auto-Targeting Heavy Missile I", 5, True, "active"),
            ("explosive", "Nova Auto-Targeting Heavy Missile I", 5, True, "active"),
            ("overload", "Scourge Auto-Targeting Heavy Missile I", 5, True, "overload")):
        identifier = "auto-heavy-" + name
        launcher = "Heavy Missile Launcher II" if boosted else "Heavy Missile Launcher I"
        lines = [f"{launcher}, {charge}", *(modifiers if boosted else [])]
        yield {"id": identifier, "eft": f"[Caracal, {identifier}]\n" + "\n".join(lines),
               "skills": {"default": level, "levels": {}},
               "states": {"high:0": state, **({"med:0": "active"} if boosted else {})}}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("pyfa", "db", "sde"):
        parser.add_argument("--" + name, type=Path, required=True)
    args = parser.parse_args()
    if FIXTURE.exists():
        raise ValueError("Existing heavy-FoF controls are preserved; no receipt-only recapture")
    declarations = lambda sde: audit.support(sde, launcher=510, charge=395, counts=(12, 8), excluded=())
    result = native.capture(args, configurations=cases(), declarations=declarations, collector=Path(__file__))
    result["generator"]["declarationAuditSha256"] = native.digest(Path(audit.__file__).read_bytes())
    FIXTURE.parent.mkdir(parents=True, exist_ok=True)
    with FIXTURE.open("x", encoding="utf-8", newline="\n") as stream:
        stream.write(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + "\n")


if __name__ == "__main__":
    main()
