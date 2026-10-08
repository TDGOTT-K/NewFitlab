"""Generate #58's six complete turret fits from unchanged representative inputs, then capture normally."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def create(name, source, states=None, replace=None):
    case = json.loads((ROOT / f"cases/fits/{source}.json").read_text(encoding="utf-8"))
    case["id"] = "turret-" + name
    case["source"] = f"#58 complete variant of {source}; " + case["source"]
    if states:
        case["states"] = states
    if replace:
        case["eft"] = case["eft"].replace(*replace)
    path = ROOT / f"cases/fits/{case['id']}.json"
    path.write_text(json.dumps(case, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    active = {f"high:{i}": "active" for i in range(3)}
    create("rifter-active", "kb-587", active)
    create("rifter-states", "kb-587", {"high:0": "offline", "high:1": "online", "high:2": "overload"},
           ("Barrage S", "Republic Fleet EMP S"))
    create("rifter-unloaded", "kb-587", active, (",Barrage S", ""))
    create("merlin-active", "kb-603", active)
    create("omen-active", "kb-2006", {f"high:{i}": "active" for i in range(5)})
    create("bantam-control", "kb-582")
