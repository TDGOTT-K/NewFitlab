"""#925: new-only auto-targeting light impact controls using verified unchanged native fitted APIs.

Gamedata remains read-only and saveddata in memory. No targeting, range, flight or earlier recapture.
The native default104 ACTIVE charge is audited separately from ordinary default9 TARGET ammunition.
"""
import argparse
import importlib.util
import json
from pathlib import Path
import zipfile

spec = importlib.util.spec_from_file_location("missile_capture", Path(__file__).with_name("rocket_application.py"))
native = importlib.util.module_from_spec(spec)
spec.loader.exec_module(native)

FIXTURE = native.ROOT / "tests/fixtures/missile-application-v9/pyfa.json"


def cases():
    modifiers = ["Ballistic Control System II", "Missile Guidance Enhancer II",
                 "Missile Guidance Computer II, Missile Precision Script",
                 "Small Warhead Rigor Catalyst I", "Small Warhead Flare Catalyst I"]
    for name, charge, level, boosted, state in (
            ("basic", "Scourge Auto-Targeting Light Missile I", 0, False, "active"),
            ("skills", "Scourge Auto-Targeting Light Missile I", 5, True, "active"),
            ("legion", "Legion Mjolnir Auto-Targeting Light Missile", 5, True, "active"),
            ("thermal", "Inferno Auto-Targeting Light Missile I", 5, True, "active"),
            ("explosive", "Nova Auto-Targeting Light Missile I", 5, True, "active"),
            ("overload", "Scourge Auto-Targeting Light Missile I", 5, True, "overload")):
        identifier = "auto-light-" + name
        launcher = "Light Missile Launcher II" if boosted else "Light Missile Launcher I"
        lines = [f"{launcher}, {charge}", *(modifiers if boosted else [])]
        yield {"id": identifier, "eft": f"[Corax, {identifier}]\n" + "\n".join(lines),
               "skills": {"default": level, "levels": {}},
               "states": {"high:0": state, **({"med:0": "active"} if boosted else {})}}


def support(sde, launcher=509, charge=394, counts=(11, 8), excluded=(32461,), mapped_launcher=None):
    with zipfile.ZipFile(sde) as archive:
        tables = {name: {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
                  for name in ("types", "groups", "typeDogma", "dogmaEffects")}
    effects = tables["dogmaEffects"]
    metadata = lambda e: {k: v for k, v in e.items() if k.endswith("AttributeID")}
    assert effects[101]["effectCategoryID"] == effects[104]["effectCategoryID"] == 1
    assert metadata(effects[101]) == {"dischargeAttributeID": 6, "durationAttributeID": 51}
    assert metadata(effects[104]) == {}
    declared = {}
    for group, category, effect, count in ((launcher, 7, 101, counts[0]), (charge, 8, 104, counts[1])):
        assert tables["groups"][group]["categoryID"] == category
        rows = []
        for tid, item in tables["types"].items():
            if not item.get("published") or item["groupID"] != group:
                continue
            row = tables["typeDogma"][tid]
            assert [e["effectID"] for e in row["dogmaEffects"] if e["isDefault"]] == [effect]
            attrs = {a["attributeID"]: a["value"] for a in row["dogmaAttributes"]}
            if group == launcher:
                assert any(e["effectID"] == 40 for e in row["dogmaEffects"]) == (tid not in excluded)
                assert any(attrs.get(a) == charge for a in (604, 605, 606, 609, 610))
            else:
                normal = launcher if mapped_launcher is None else mapped_launcher
                assert attrs[137] == normal and all(attrs[a] > 0 for a in (653, 654, 1353))
            rows.append({"typeId": tid, "name": item["name"]["en"], "defaultEffect": effect,
                         "compatibility": {str(a): attrs[a] for a in (128, 137, 604, 605, 606, 609, 610)
                                           if a in attrs}})
        assert len(rows) == count
        declared[str(group)] = rows
    return {"families": declared, "launcherEffect": effects[101], "chargeEffect": effects[104],
            "excludedWithoutLauncherMarker": list(excluded)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("pyfa", "db", "sde"):
        parser.add_argument("--" + name, type=Path, required=True)
    args = parser.parse_args()
    if FIXTURE.exists():
        raise ValueError("Existing auto-light controls are preserved; no receipt-only recapture")
    result = native.capture(args, configurations=cases(), declarations=support, collector=Path(__file__))
    FIXTURE.parent.mkdir(parents=True, exist_ok=True)
    with FIXTURE.open("x", encoding="utf-8", newline="\n") as stream:
        stream.write(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + "\n")


if __name__ == "__main__":
    main()
