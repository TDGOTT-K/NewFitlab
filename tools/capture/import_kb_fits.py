"""Convert the legacy repo's 354 zKillboard representative fits into cases/fits/kb-<shipTypeId>.json."""
import argparse
from collections import Counter
import hashlib
import json
import sys
from pathlib import Path
import zipfile

SOURCE = Path(r"D:/AI/GPT6/N号引擎-维护-0.201-r45/data/kb-representative-fits-v1/fits.jsonl")
OUT = Path(__file__).resolve().parents[2] / "cases" / "fits"
ROOT = OUT.parents[1]
RACKS = ((11, 18, "Low"), (19, 26, "Med"), (27, 34, "High"),
         (92, 99, "Rig"), (125, 132, "Subsystem"))


def load_types(sde):
    lock = json.loads((ROOT / "data/source-lock.json").read_text(encoding="utf-8"))
    digest = hashlib.sha256()
    with sde.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    if digest.hexdigest() != lock["sha256"]:
        raise ValueError("SDE sha256 does not match data/source-lock.json")
    with zipfile.ZipFile(sde) as archive:
        groups = {r["_key"]: r["categoryID"] for r in map(json.loads, archive.open("groups.jsonl"))}
        return {r["_key"]: (r["name"]["en"], groups[r["groupID"]])
                for r in map(json.loads, archive.open("types.jsonl"))}


def recorded_items(items, cargo=False):
    """Nested items belong to a carried container/ship, never to the lost hull's slots."""
    for item in items:
        quantity = item.get("quantity_destroyed", 0) + item.get("quantity_dropped", 0)
        yield (5 if cargo else item["flag"], item["item_type_id"], quantity)
        yield from recorded_items(item.get("items", []), cargo=True)


def killmail_eft(row, types):
    items = Counter()
    for flag, tid, quantity in recorded_items(row["fit"]["items"]):
        items[flag, tid] += quantity
    header = f"[{types[row['shipTypeId']][0]}, Recorded loss {row['source']['killmailId']}]"
    sections = [header]
    used = set()
    for first, last, rack in RACKS:
        flags = sorted({flag for flag, _ in items if first <= flag <= last})
        lines = []
        for flag in range(first, max(flags, default=first - 1) + 1):
            slot = [(tid, count) for (f, tid), count in sorted(items.items()) if f == flag]
            modules = [(tid, count) for tid, count in slot if types[tid][1] in (7, 32)]
            charges = [(tid, count) for tid, count in slot if types[tid][1] == 8]
            if len(modules) > 1 or any(count != 1 for _, count in modules) or len(charges) > 1:
                raise ValueError(f"Unrepresentable recorded slot {flag} on {row['shipTypeId']}")
            if not modules:
                lines.append(f"[Empty {rack} slot]")
                continue
            tid, _ = modules[0]
            line = types[tid][0]
            used.add((flag, tid))
            if charges:
                charge, _ = charges[0]
                line += ", " + types[charge][0]
                used.add((flag, charge))
            lines.append(line)
        if lines:
            sections.append("\n".join(lines))
    for bay in (87, 158):
        lines = []
        for (flag, tid), count in sorted(items.items()):
            if flag == bay:
                lines.append(f"{types[tid][0]} x{count}")
                used.add((flag, tid))
        if lines:
            sections.append("\n".join(lines))
    cargo = Counter()
    for key, count in items.items():
        if key not in used:
            cargo[key[1]] += count
    if cargo:
        sections.append("\n".join(f"{types[tid][0]} x{count}" for tid, count in sorted(cargo.items())))
    return "\n\n".join(sections)


def make_case(row, types):
    source = row["source"]
    eft = row["fit"]["eft"]
    if eft is None:
        eft = killmail_eft(row, types)
        url = source["killmailUrl"]
        provenance = f", killmail {source['killmailId']}, hash {source['killmailHash']}"
    else:
        url = source.get("detailUrl") or source.get("pageUrl", "")
        provenance = ""
    return {
        "id": f"kb-{row['shipTypeId']}",
        "source": f"{source.get('kind', 'zkillboard')}, kb-representative-fits-v1, {url}{provenance}",
        "eft": eft,
        "skills": "all5",
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, default=SOURCE)
    parser.add_argument("--output", type=Path, default=OUT)
    parser.add_argument("--sde", type=Path)
    parser.add_argument("--missing-eft-only", action="store_true", help="Rebuild only recorded null-EFT losses")
    args = parser.parse_args()
    lock = json.loads((ROOT / "data/source-lock.json").read_text(encoding="utf-8"))
    sde = args.sde or ROOT / ".cache/sde" / lock["sourceUrl"].rsplit("/", 1)[1]
    types = load_types(sde)
    args.output.mkdir(parents=True, exist_ok=True)
    count = 0
    for line in args.source.read_text(encoding="utf-8").splitlines():
        row = json.loads(line)
        if row["status"] != "selected" or (args.missing_eft_only and row["fit"]["eft"] is not None):
            continue
        case = make_case(row, types)
        path = args.output / f"{case['id']}.json"
        with path.open("w", encoding="utf-8", newline="\n") as f:
            f.write(json.dumps(case, ensure_ascii=False, indent=2) + "\n")
        count += 1
    print(f"wrote {count} cases to {args.output}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
