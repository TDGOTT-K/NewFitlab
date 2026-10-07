"""Convert the pinned official SDE to the JSON tables consumed by Pyfa's unchanged db_update."""
from datetime import datetime
import hashlib
import json
from pathlib import Path
import re
import zipfile

ROOT = Path(__file__).resolve().parents[3]
LOCK = json.loads((ROOT / "data/source-lock.json").read_text(encoding="utf-8"))
DEFAULT_SDE = ROOT / ".cache/sde" / LOCK["sourceUrl"].rsplit("/", 1)[1]


def verify_sde(path):
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    if digest.hexdigest() != LOCK["sha256"]:
        raise ValueError("SDE sha256 does not match data/source-lock.json")
    with zipfile.ZipFile(path) as archive:
        metadata = json.loads(archive.open("_sde.jsonl").readline())
    if metadata["buildNumber"] != LOCK["buildNumber"]:
        raise ValueError("SDE build does not match data/source-lock.json")
    return metadata


def localized(row, names):
    """SDE localized dictionaries -> client dump's suffixed columns."""
    result = {}
    for key, value in row.items():
        if key == "_key":
            continue
        if key in names and isinstance(value, dict):
            for language, text in value.items():
                suffix = "en-us" if language == "en" else language
                result[f"{names[key]}_{suffix}"] = text
        else:
            result[names.get(key, key)] = value
    return result


def convert(path, output):
    metadata = verify_sde(path)
    output.mkdir(parents=True, exist_ok=True)

    def write(directory, table, rows):
        dest = output / directory / f"{table}.0.json"
        dest.parent.mkdir(parents=True, exist_ok=True)
        dest.write_text(json.dumps(rows, ensure_ascii=False, allow_nan=False), encoding="utf-8")

    with zipfile.ZipFile(path) as archive:
        def read(table):
            return (json.loads(raw) for raw in archive.open(table + ".jsonl"))

        tables = (
            ("types", "types", {"name": "typeName"}),
            ("groups", "groups", {"name": "groupName"}),
            ("categories", "categories", {"name": "categoryName"}),
            ("dogmaAttributes", "dogmaattributes", {"attributeCategoryID": "categoryID"}),
            ("dogmaEffects", "dogmaeffects", {"name": "effectName", "effectCategoryID": "effectCategory"}),
            ("dogmaUnits", "dogmaunits", {}),
            ("marketGroups", "marketgroups", {"name": "name"}),
            ("metaGroups", "metagroups", {"name": "name"}),
        )
        for source, table, renamed in tables:
            # The updater stores English UI text plus these localized fields; no client data is reused.
            fields = {"displayName": "displayName", "description": "description", **renamed}
            write("fsd_built", table, {str(r["_key"]): localized(r, fields) for r in read(source)})

        dogma = {str(r["_key"]): localized(r, {}) for r in read("typeDogma")}
        write("fsd_built", "typedogma", dogma)
        skill_attrs = {}
        for row in read("dogmaAttributes"):
            match = re.fullmatch(r"requiredSkill(\d+)(Level)?", row["name"])
            if match:
                skill_attrs.setdefault(match[1], {})[bool(match[2])] = row["_key"]
        required = {}
        for tid, row in dogma.items():
            attrs = {a["attributeID"]: a["value"] for a in row.get("dogmaAttributes", [])}
            skills = {str(int(attrs[pair[False]])): int(attrs[pair[True]])
                      for pair in skill_attrs.values() if pair[False] in attrs and pair[True] in attrs}
            if skills:
                required[tid] = skills
        write("fsd_built", "requiredskillsfortypes", required)

        dynamic = {}
        for row in read("dynamicItemAttributes"):
            value = localized(row, {})
            value["attributeIDs"] = {str(a["_key"]): localized(a, {}) for a in row["attributeIDs"]}
            dynamic[str(row["_key"])] = value
        write("fsd_built", "dynamicitemattributes", dynamic)
        write("fsd_lite", "clonegrades", {str(r["_key"]): localized(r, {}) for r in read("cloneGrades")})

    # Traits are display-only and are not needed by the headless fit calculator.
    write("phobos", "traits", [])
    timestamp = int(datetime.fromisoformat(metadata["releaseDate"].replace("Z", "+00:00")).timestamp())
    write("phobos", "metadata", [
        {"field_name": "client_build", "field_value": metadata["buildNumber"]},
        {"field_name": "dump_time", "field_value": timestamp},
        {"field_name": "sde_sha256", "field_value": LOCK["sha256"]},
    ])
    return output
