"""Pyfa EFT mutation blocks with explicit pinned-SDE pairing and unclamped complete roll admission."""
from functools import lru_cache
import json
import math
import re
import zipfile


@lru_cache(maxsize=1)
def rules(path):
    with zipfile.ZipFile(path) as archive:
        return {r["_key"]: r for r in map(json.loads, archive.open("dynamicItemAttributes.jsonl"))}


def blocks(lines, item, sde):
    import eos.db
    result, consumed = {}, set()
    for n, line in enumerate(lines):
        header = re.fullmatch(r"\[(\d+)\]\s+(.+)", line.strip())
        if header is None:
            continue
        ref = int(header[1])
        if ref in result or n + 2 >= len(lines):
            raise ValueError("MUTATION_BLOCK: duplicate reference or incomplete block")
        basis, muta_item = item(header[2]), item(lines[n + 1])
        rule = rules(sde).get(muta_item.ID)
        mappings = [] if rule is None else [m for m in rule["inputOutputMapping"]
                                           if basis.ID in m["applicableTypes"]]
        if len(mappings) != 1:
            raise ValueError("MUTATION_PAIR: unsupported mutaplasmid/base pairing")
        rolls = {}
        for pair in lines[n + 2].split(","):
            parts = pair.split()
            attr = eos.db.getAttributeInfo(parts[0]) if len(parts) == 2 else None
            if attr is None or attr.ID in rolls:
                raise ValueError("MUTATION_ATTRIBUTE: unknown, malformed or duplicate attribute")
            value = float(parts[1])
            if not math.isfinite(value):
                raise ValueError("MUTATION_ATTRIBUTE: non-finite roll")
            rolls[attr.ID] = value
        if set(rolls) != {r["_key"] for r in rule["attributeIDs"]}:
            raise ValueError("MUTATION_ATTRIBUTE: require complete mutaplasmid attribute set")
        for row in rule["attributeIDs"]:
            attr = eos.db.getAttributeInfo(row["_key"])
            own = basis.attributes[attr.name].value
            a, b = own * row["min"], own * row["max"]
            if not min(a, b) <= rolls[attr.ID] <= max(a, b):
                raise ValueError(f"MUTATION_RANGE: attribute {attr.ID} outside [{min(a, b)}, {max(a, b)}]")
        result[ref] = (basis, eos.db.getMutaplasmid(muta_item.ID), mappings[0]["resultingType"], rolls)
        consumed.update((n, n + 1, n + 2))
    return [line for n, line in enumerate(lines) if n not in consumed], result


def bind(line, mutations, used):
    suffix = re.fullmatch(r"(.+)\s+\[(\d+)\]", line)
    if suffix is None:
        return line, None
    ref = int(suffix[2])
    if ref not in mutations:
        raise ValueError("MUTATION_REFERENCE: missing block")
    used.add(ref)
    return suffix[1].rstrip(), mutations[ref]


def apply(entity, mutation):
    if mutation is None:
        return
    rolls = mutation[3]
    if set(entity.mutators) != set(rolls):
        raise ValueError("MUTATION_ATTRIBUTE: upstream mutators differ from SDE")
    for aid, value in rolls.items():
        entity.mutators[aid].value = value
        if entity.mutators[aid].value != value:
            raise ValueError(f"MUTATION_RANGE: upstream clamped attribute {aid}")


def receipt(entity):
    return {"baseTypeId": entity.baseItem.ID, "mutaplasmidTypeId": entity.mutaplasmid.ID,
            "resultTypeId": entity.item.ID,
            "attributes": {str(a): {"value": m.value, "baseValue": m.baseValue,
                                     "minimum": min(m.minValue, m.maxValue),
                                     "maximum": max(m.minValue, m.maxValue)}
                           for a, m in sorted(entity.mutators.items())}}
