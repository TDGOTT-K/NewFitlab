"""Generate/verify fit-eval-v1 catalog goldens directly from the pinned official SDE, not Host output."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import zipfile

ROOT = Path(__file__).resolve().parents[1]
LANGUAGES = ("en", "zh", "ja", "de", "ru", "fr")


def rows(archive, table):
    entry = next(name for name in archive.namelist() if Path(name).name == table + ".jsonl")
    with archive.open(entry) as stream:
        return {row["_key"]: row for line in stream if (row := json.loads(line))}


def names(row, field="name"):
    text = row.get(field, {})
    return {language: text[language] for language in LANGUAGES if language in text}


def fixtures(archive):
    types, groups, categories, attributes, units, dogma, effect_defs = (
        rows(archive, table) for table in
        ("types", "groups", "categories", "dogmaAttributes", "dogmaUnits", "typeDogma", "dogmaEffects"))

    def summary(type_id):
        item = types[type_id]
        group = groups[item["groupID"]]
        category_id = group["categoryID"]
        return {"typeId": type_id, "name": item["name"]["en"], "groupId": item["groupID"],
                "categoryId": category_id, "published": item.get("published", False), "names": names(item),
                "groupNames": names(group), "categoryNames": names(categories[category_id])}

    def type_info(type_id):
        item = types[type_id]
        values = {a["attributeID"]: a["value"] for a in dogma.get(type_id, {}).get("dogmaAttributes", [])}
        for field, attribute in (("mass", 4), ("capacity", 38), ("volume", 161), ("radius", 162)):
            if field in item:
                values.setdefault(attribute, item[field])
        info = {}
        for attribute_id in sorted(values):
            definition = attributes[attribute_id]
            unit_id = definition.get("unitID")
            info[str(attribute_id)] = {"name": definition["name"], "displayName": names(definition, "displayName"),
                                       "unitId": unit_id,
                                       "unit": {"displayName": names(units[unit_id], "displayName")}
                                       if unit_id is not None else None}
        slots = {}
        for attribute_id, definition in attributes.items():
            if match := re.fullmatch(r"requiredSkill([0-9]+)(Level)?", definition["name"]):
                slots.setdefault(int(match[1]), {})["level" if match[2] else "skill"] = attribute_id
        skills = [{"skillTypeId": int(values[pair["skill"]]), "level": int(values.get(pair["level"], 0))}
                  for _, pair in sorted(slots.items()) if values.get(pair["skill"], 0) > 0]
        rack_markers = {11: "low", 13: "med", 12: "high", 2663: "rig", 3772: "sub"}
        effects = sorted(e["effectID"] for e in dogma.get(type_id, {}).get("dogmaEffects", []))
        rack = next((rack_markers[e] for e in effects if e in rack_markers), None)
        category = groups[item["groupID"]]["categoryID"]
        hull, module = category in (6, 65), category in (7, 32, 66)
        metadata = ["offline", "online"] if module else None
        categories_used = {effect_defs[e]["effectCategoryID"] for e in effects if e != 16}
        if module and categories_used.intersection((1, 2, 3)):
            metadata.append("active")
        if module and 5 in categories_used:
            metadata.append("overload")
        return {"type": summary(type_id), "groupName": groups[item["groupID"]]["name"]["en"], "rack": rack,
                "attributes": {str(key): values[key] for key in sorted(values)}, "requiredSkills": skills,
                "attributeInfo": info,
                "slots": {name: values.get(attribute) for name, attribute in
                          (("high", 14), ("med", 13), ("low", 12), ("rig", 1137), ("sub", 1367))} if hull else None,
                "hardpoints": {"turret": values.get(102), "launcher": values.get(101)} if hull else None,
                "metadataStates": metadata,
                "acceptedStates": ["offline", "online", "active", "overload"] if module else None,
                "unsupported": ["subsystem.contributions"] if hull or category == 32 else []}

    ids = {row["name"]["en"]: key for key, row in types.items() if row.get("published")}
    samples = [("hull", ids["Rifter"]), ("module", ids["200mm AutoCannon II"]),
               ("charge", ids["Hail S"]), ("drone", ids["Hobgoblin II"])]
    missing = next(key for key in sorted(types) if 0 < len(names(types[key])) < len(LANGUAGES))
    samples.append(("missing-language", missing))
    goldens = [{"kind": kind, "request": {"typeId": key}, "response": type_info(key)} for kind, key in samples]
    capability_names = ("Rifter", "Tengu", "Astrahus", "Damage Control II", "1MN Afterburner II",
                        "Stasis Webifier II", "Miner II", "Small Trimark Armor Pump I",
                        "Tengu Offensive - Accelerated Ejection Bay", "Standup Multirole Missile Launcher I", "Hail S")
    capability_fields = ("slots", "hardpoints", "metadataStates", "acceptedStates", "unsupported")
    capabilities = [{"name": name, "request": {"typeId": ids[name]},
                     "response": {field: value for field, value in type_info(ids[name]).items()
                                  if field in capability_fields}} for name in capability_names]
    rifter = summary(ids["Rifter"])
    search = {"jsonrpc": "2.0", "id": "search", "result": {"total": 1, "offset": 0, "types": [rifter]}}
    chinese = [summary(key) for key, row in types.items() if row.get("published")
               and groups[row["groupID"]]["categoryID"] == 6
               and any(text.startswith("裂谷") for text in names(row).values())]
    chinese.sort(key=lambda item: (item["name"].lower(), item["typeId"]))
    localized_search = {"request": {"query": "裂谷", "categoryId": 6},
                        "response": {"total": len(chinese), "offset": 0, "types": chinese[:50]}}
    return {"catalog.response.json": goldens, "capabilities.response.json": capabilities,
            "search.response.json": search,
            "localized-search.json": localized_search}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sde", type=Path)
    parser.add_argument("--write", action="store_true", help="Regenerate fixtures; default verifies without writing.")
    args = parser.parse_args()
    lock = json.loads((ROOT / "data/source-lock.json").read_text(encoding="utf-8"))
    sde = args.sde or Path(os.environ.get("NENGINE_SDE_ZIP", ROOT / ".cache/sde" / lock["sourceUrl"].split("/")[-1]))
    if hashlib.sha256(sde.read_bytes()).hexdigest() != lock["sha256"]:
        raise ValueError("SDE zip does not match source-lock.json")
    with zipfile.ZipFile(sde) as archive:
        goldens = fixtures(archive)
    for name, value in goldens.items():
        path = ROOT / "tests/fixtures/fit-eval-v1" / name
        if args.write:
            path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        elif json.loads(path.read_text(encoding="utf-8")) != value:
            raise ValueError(f"Stale golden: {path}")
    print("Catalog goldens match pinned SDE in all six official languages; missing entries remain absent.")


if __name__ == "__main__":
    main()
