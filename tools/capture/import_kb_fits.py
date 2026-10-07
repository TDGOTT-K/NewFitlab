"""Convert the legacy repo's 354 zKillboard representative fits into cases/fits/kb-<shipTypeId>.json."""
import json
import sys
from pathlib import Path

SOURCE = Path(r"D:/AI/GPT6/N号引擎-维护-0.201-r45/data/kb-representative-fits-v1/fits.jsonl")
OUT = Path(__file__).resolve().parents[2] / "cases" / "fits"


def main() -> int:
    OUT.mkdir(parents=True, exist_ok=True)
    count = 0
    for line in SOURCE.read_text(encoding="utf-8").splitlines():
        row = json.loads(line)
        if row["status"] != "selected":
            continue
        case = {
            "id": f"kb-{row['shipTypeId']}",
            "source": f"{row['source'].get('kind', 'zkillboard')}, kb-representative-fits-v1, "
                      f"{row['source'].get('detailUrl') or row['source'].get('pageUrl', '')}",
            "eft": row["fit"]["eft"],
            "skills": "all5",
        }
        path = OUT / f"{case['id']}.json"
        with path.open("w", encoding="utf-8", newline="\n") as f:
            f.write(json.dumps(case, ensure_ascii=False, indent=2) + "\n")
        count += 1
    print(f"wrote {count} cases to {OUT}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
