"""#930: new-only rapid-light FoF initial-cycle successful-impact controls from pinned fitted APIs.

Reuse the verified parser/scalar, read-only gamedata and in-memory saveddata. Audit rapid source511
separately from compatible LIGHT FoF charge394's normal launcherGroup137=509; no targeting/reload model.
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
FIXTURE = native.ROOT / "tests/fixtures/missile-application-v12/pyfa.json"


def cases():
    modifiers = ["Ballistic Control System II", "Missile Guidance Enhancer II",
                 "Missile Guidance Computer II, Missile Precision Script",
                 "Medium Warhead Rigor Catalyst I", "Medium Warhead Flare Catalyst I"]
    for name, charge, level, boosted, state in (
            ("basic", "Scourge Auto-Targeting Light Missile I", 0, False, "active"),
            ("skills", "Scourge Auto-Targeting Light Missile I", 5, True, "active"),
            ("legion", "Legion Mjolnir Auto-Targeting Light Missile", 5, True, "active"),
            ("thermal", "Inferno Auto-Targeting Light Missile I", 5, True, "active"),
            ("explosive", "Nova Auto-Targeting Light Missile I", 5, True, "active"),
            ("overload", "Scourge Auto-Targeting Light Missile I", 5, True, "overload")):
        identifier = "rapid-auto-light-" + name
        launcher = "Rapid Light Missile Launcher II" if boosted else "Rapid Light Missile Launcher I"
        lines = [f"{launcher}, {charge}", *(modifiers if boosted else [])]
        yield {"id": identifier, "eft": f"[Caracal, {identifier}]\n" + "\n".join(lines),
               "skills": {"default": level, "levels": {}},
               "states": {"high:0": state, **({"med:0": "active"} if boosted else {})}}


def support(sde):
    return {"mappedLauncherGroup": 509, **audit.support(
        sde, launcher=511, charge=394, counts=(12, 8), excluded=(), mapped_launcher=509)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("pyfa", "db", "sde"):
        parser.add_argument("--" + name, type=Path, required=True)
    args = parser.parse_args()
    if FIXTURE.exists():
        raise ValueError("Existing rapid-light FoF controls are preserved; no receipt-only recapture")
    result = native.capture(args, configurations=cases(), declarations=support, collector=Path(__file__))
    result["generator"]["declarationAuditSha256"] = native.digest(Path(audit.__file__).read_bytes())
    FIXTURE.parent.mkdir(parents=True, exist_ok=True)
    with FIXTURE.open("x", encoding="utf-8", newline="\n") as stream:
        stream.write(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + "\n")


if __name__ == "__main__":
    main()
