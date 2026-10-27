"""#932: new-only rapid-heavy FoF initial-cycle successful-impact controls from pinned fitted APIs.

Reuse the verified parser/scalar, read-only gamedata and in-memory saveddata. Audit rapid source1245
separately from compatible HEAVY FoF charge395's normal launcherGroup137=510; no targeting/reload model.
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
FIXTURE = native.ROOT / "tests/fixtures/missile-application-v13/pyfa.json"


def cases():
    modifiers = ["Ballistic Control System II", "Missile Guidance Enhancer II",
                 "Missile Guidance Computer II, Missile Precision Script",
                 "Large Warhead Rigor Catalyst I", "Large Warhead Flare Catalyst I"]
    for name, charge, level, boosted, state in (
            ("basic", "Scourge Auto-Targeting Heavy Missile I", 0, False, "active"),
            ("skills", "Scourge Auto-Targeting Heavy Missile I", 5, True, "active"),
            ("legion", "Legion Mjolnir Auto-Targeting Heavy Missile", 5, True, "active"),
            ("thermal", "Inferno Auto-Targeting Heavy Missile I", 5, True, "active"),
            ("explosive", "Nova Auto-Targeting Heavy Missile I", 5, True, "active"),
            ("overload", "Scourge Auto-Targeting Heavy Missile I", 5, True, "overload")):
        identifier = "rapid-auto-heavy-" + name
        launcher = "Rapid Heavy Missile Launcher II" if boosted else "Rapid Heavy Missile Launcher I"
        lines = [f"{launcher}, {charge}", *(modifiers if boosted else [])]
        yield {"id": identifier, "eft": f"[Raven, {identifier}]\n" + "\n".join(lines),
               "skills": {"default": level, "levels": {}},
               "states": {"high:0": state, **({"med:0": "active"} if boosted else {})}}


def support(sde):
    return {"mappedLauncherGroup": 510, **audit.support(
        sde, launcher=1245, charge=395, counts=(20, 8), excluded=(), mapped_launcher=510)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("pyfa", "db", "sde"):
        parser.add_argument("--" + name, type=Path, required=True)
    args = parser.parse_args()
    if FIXTURE.exists():
        raise ValueError("Existing rapid-heavy FoF controls are preserved; no receipt-only recapture")
    result = native.capture(args, configurations=cases(), declarations=support, collector=Path(__file__))
    result["generator"]["declarationAuditSha256"] = native.digest(Path(audit.__file__).read_bytes())
    FIXTURE.parent.mkdir(parents=True, exist_ok=True)
    with FIXTURE.open("x", encoding="utf-8", newline="\n") as stream:
        stream.write(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + "\n")


if __name__ == "__main__":
    main()
