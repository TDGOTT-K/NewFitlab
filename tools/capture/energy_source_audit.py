"""#153 complete pinned NOS/neutralizer bearer, modifier and unchanged reference-source audit."""
import ast
import hashlib
import json
from pathlib import Path
import subprocess
import zipfile

from warp_disrupt_actions import COMMIT, PYFA_SHA, ROOT, read, save

PUBLISHED = {
    6197: (530, 5137, 5141, 12257, 12259, 12261, 12263, 13001, 14148, 14150, 14152, 14154,
           14156, 14158, 14816, 14818, 14820, 14822, 14824, 14826, 14828, 14830, 15875, 15877,
           15879, 15881, 15883, 15885, 16497, 16499, 16505, 16507, 19101, 19103, 19105, 19107,
           19109, 19111, 19113, 19115, 19117, 19119, 23821, 23824, 23829, 40665, 40666, 40667,
           40668, 40669, 40670, 48419, 48423, 48427, 56311, 84741, 84989, 84993),
    6187: (533, 4471, 4477, 12265, 12267, 12269, 12271, 13003, 14160, 14162, 14164, 14166,
           14168, 14170, 14832, 14834, 14836, 14838, 14840, 14842, 14844, 14846, 15794, 15796,
           15798, 15800, 15802, 15804, 16467, 16469, 16475, 16477, 23815, 23817, 23819, 37622,
           37623, 37624, 37625, 37626, 37627, 37628, 37629, 37630, 37631, 40659, 40660, 40661,
           40662, 40663, 40664, 47824, 47828, 47832, 56312, 84991, 84992),
}
UNPUBLISHED = {6197: (5135, 5139, 15451, 16501, 16503, 16509, 16511),
               6187: (4473, 4475, 16465, 16471, 16473, 16479, 47721, 48956)}
BOUND = ((48419, 13001, 48416, "Rifter"), (48423, 12259, 48420, "Arbitrator"),
         (48427, 12263, 48424, "Raven"), (56311, 40668, 56289, "Revelation"),
         (47824, 13003, 47821, "Rifter"), (47828, 12267, 47825, "Arbitrator"),
         (47832, 12271, 47829, "Raven"), (56312, 40662, 56292, "Revelation"))
PARAMS = (6, 73, 54, 2044, 90, 97, 2138, 1945)


def require(condition, message):
    if not condition:
        raise ValueError(message)


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    require(hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"], "SDE archive identity")
    with zipfile.ZipFile(args.sde) as archive:
        def table(n):
            return {r["_key"]: r for r in map(json.loads, archive.open(n + ".jsonl"))}
        types, groups, dogma, effects, dynamic, attributes = (table(n) for n in
            ("types", "groups", "typeDogma", "dogmaEffects", "dynamicItemAttributes", "dogmaAttributes"))
    bearers = {}
    for effect, published in PUBLISHED.items():
        used = sorted(t for t, d in dogma.items()
                      if any(e["effectID"] == effect for e in d.get("dogmaEffects", [])))
        require(used == sorted((*published, *UNPUBLISHED[effect])), f"{effect}: whole bearer set")
        require([t for t in used if types[t].get("published")] == list(published), "Published bearer set")
        row = effects[effect]
        require(not row.get("modifierInfo") and not any("expression" in k.lower() for k in row),
                "Unexpected effect writes/expressions")
        require({k: v for k, v in row.items() if k.endswith("AttributeID")} == {
            "dischargeAttributeID": 6, "durationAttributeID": 73, "rangeAttributeID": 54,
            "falloffAttributeID": 2044, "resistanceAttributeID": 2045}, "Effect parameter bindings")
        require(row["effectCategoryID"] == 2 and row["isOffensive"] and not row["isAssistance"],
                "Energy effect signature")
        for tid in published:
            t, d = types[tid], dogma[tid]
            vals = {a["attributeID"]: a["value"] for a in d["dogmaAttributes"]}
            require(t["groupID"] == (68 if effect == 6197 else 71)
                    and groups[t["groupID"]]["categoryID"] == 7, "Published module family")
            require(d["dogmaEffects"] == [{"effectID": e, "isDefault": e == effect}
                                          for e in (12, 16, 3002, effect)], f"{tid}: effect signature")
            require(vals[182] == 3423, "Required Capacitor Emission Systems")
            if not t.get("isDynamicType"):
                require(all(a in vals for a in (6, 73, 54, 2044, 90 if effect == 6197 else 97)),
                        f"{tid}: explicit source parameters")
                if effect == 6197:
                    require(vals[6] == 0 and vals[2138] == 2045, "NOS activation/resistance binding")
            bearers[str(tid)] = {"type": t, "dogma": d}
        # Unpublished modules/NPCs are inventoried, not admitted controls or proof of published support.
        for tid in UNPUBLISHED[effect]:
            bearers[str(tid)] = {"type": types[tid], "dogma": dogma[tid]}
        print(effect, "complete bearers", len(used), "published", len(published), row)
    results = {r for r, *_ in BOUND}
    require({t for p in PUBLISHED.values() for t in p if types[t].get("isDynamicType")} == results,
            "Eight complete dynamic output families")
    rules = {k: r for k, r in dynamic.items()
             if any(m["resultingType"] in results for m in r["inputOutputMapping"])}
    require(len(rules) == 48, "Complete mutaplasmid family count")
    modifiers = {k: r for k, r in effects.items() if k == 3002 or any(
        m.get("modifiedAttributeID") in PARAMS and
        (m.get("groupID") in (68, 71) or m.get("skillTypeID") == 3423)
        for m in r.get("modifierInfo", []))}
    for k, r in modifiers.items():
        print("Independent source effect", k, r["name"], r.get("modifierInfo"))
    archive_path = args.pyfa.parent / "pyfa-v2.68.0.zip"
    require(hashlib.sha256(archive_path.read_bytes()).hexdigest() == PYFA_SHA, "Pinned Pyfa archive")
    with zipfile.ZipFile(archive_path) as archive:
        for e in archive.infolist():
            if not e.is_dir():
                require((args.pyfa / e.filename.removeprefix("Pyfa-2.68.0/")).read_bytes() == archive.read(e),
                        f"Modified upstream Pyfa file: {e.filename}")
    identities = {}
    for file in ("Dogma/EveEnergy.cs", "Dogma/EveFitting.cs", "Dogma/EveMutations.cs"):
        source = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                          f"{COMMIT}:src/NEngine.Core/{file}"])
        identities[file] = hashlib.sha256(source).hexdigest()
        if file.endswith("EveEnergy.cs"):
            print(source.decode("utf-8"))
    source = (args.pyfa / "eos/effects.py").read_text(encoding="utf-8")
    for node in ast.parse(source).body:
        if isinstance(node, ast.ClassDef) and node.name in ("Effect6197", "Effect6187", "Effect3002", "Effect5607"):
            print(ast.get_source_segment(source, node))
    receipt = {"sdeSha256": lock["sha256"], "pyfaArchiveSha256": PYFA_SHA,
               "legacyCommit": COMMIT, "legacySources": identities,
               "effects": {str(e): effects[e] for e in PUBLISHED}, "bearers": bearers,
               "sourceModifiers": {str(k): r for k, r in modifiers.items()},
               "mutationRules": {str(k): r for k, r in rules.items()},
               "parameters": {str(k): attributes[k] for k in PARAMS if k in attributes}}
    path = ROOT / "cases/ref/legacy/energy-source/audit.json"
    if args.capture:
        save(path, receipt)
    else:
        require(read(path) == receipt, "Retained complete audit differs from current pinned sources")
    return types, dogma, rules


def controls(types, dogma):
    rows = []
    for effect, published in PUBLISHED.items():
        for tid in published:
            if types[tid].get("isDynamicType"):
                continue
            vals = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
            duration = vals[73]
            hull = ("Revelation" if tid in range(40659, 40671) else
                    "Raven" if duration >= (10000 if effect == 6197 else 24000) else
                    "Arbitrator" if duration >= (5000 if effect == 6197 else 12000) else "Rifter")
            rows.append((str(tid), hull, tid, ""))
    for hull in ("Curse", "Cruor", "Vedmak"):
        for tid in (13001, 13003):
            rows.append((f"{hull.lower()}-{tid}", hull, tid, ""))
    rows.extend((("neut-cost", "Rifter", 13003,
                  "\nSmall Egress Port Maximizer I\nInherent Implants 'Squire' Capacitor Emission Systems ES-703"),
                 ("nos-cycle", "Rifter", 13001, "\nHigh-grade Talisman Alpha")))
    return rows


def proof(original):
    selected = {k for k in original["attributes"] if k.startswith("module.eft-2/")}
    pending = list(selected)
    while pending:
        for key in original["attributes"][pending.pop()]["dependencies"]:
            if key not in selected:
                selected.add(key)
                pending.append(key)
    return {"staticCoverageComplete": original["staticCoverageComplete"],
            "coverage": [e for e in original["coverage"] if e["effectId"] in PUBLISHED],
            "errors": original["errors"], "warnings": original["warnings"],
            "mutations": original["mutations"], "energy": original["energy"],
            "attributes": {k: original["attributes"][k] for k in sorted(selected)}}
