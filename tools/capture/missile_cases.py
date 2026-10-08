"""Generate #68's six complete missile fits, then capture with the normal reference APIs."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def create(name, source, states, replacements=()):
    case = json.loads((ROOT / f"cases/fits/{source}.json").read_text(encoding="utf-8"))
    case["id"] = "missile-" + name
    case["source"] = f"#68 complete variant of {source}; " + case["source"]
    case["states"] = states
    for old, new in replacements:
        case["eft"] = case["eft"].replace(old, new)
    path = ROOT / f"cases/fits/{case['id']}.json"
    path.write_text(json.dumps(case, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    light = {f"high:{i}": "active" for i in range(4)}
    create("kestrel-active", "kb-602", light,
           (("Small Hydraulic Bay Thrusters I", "Small Warhead Calefaction Catalyst I"),))
    create("kestrel-states", "kb-602",
           {"high:0": "offline", "high:1": "online", "high:2": "active", "high:3": "overload"})
    create("kestrel-unloaded", "kb-602", light,
           ((",Caldari Navy Inferno Light Missile", ""), (",Caldari Navy Mjolnir Light Missile", "")))
    create("drake-heavy-active", "kb-24698", {f"high:{i}": "active" for i in range(1, 7)},
           (("Heavy Assault Missile Launcher II", "Heavy Missile Launcher II"),
            ("Caldari Navy Scourge Heavy Assault Missile", "Scourge Fury Heavy Missile"),
            ("Medium Explosive Shield Reinforcer I", "Medium Bay Loading Accelerator I")))
    create("raven-cruise-active", "kb-638", {f"high:{i}": "active" for i in range(1, 7)},
           (("Caldari Navy Scourge Cruise Missile", "Nova Fury Cruise Missile"),))
    create("rifter-control", "turret-rifter-active", {f"high:{i}": "active" for i in range(3)})
