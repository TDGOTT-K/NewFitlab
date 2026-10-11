"""Strict projection of constant-valued legacy paired gunfights; never evaluates combat formulas."""
import argparse
import hashlib
import json
from pathlib import Path


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def convert(scenario, request):
    constants = {}
    for obj in scenario["attributes"]["objects"]:
        for name, attribute in obj["attributes"].items():
            base = attribute["base"]
            if base["op"] != "constant":
                raise ValueError(f"Nonconstant attribute: {obj['id']}/{name}")
            constants[f"{obj['id']}/{name}"] = base["value"]
    used = set()

    def value(ref):
        used.add(ref)
        return constants[ref]

    ships, fits, omissions = [], [], {}
    participants = {p["id"]: p for p in request["participants"]}
    if scenario["timeLimitUs"] != 8_000_000 or scenario["seed"] != 17:
        raise ValueError("Expected the eight-second seed-17 demo")
    mapped_top = {"attributes", "ships", "seed", "timeLimitUs"}
    omissions["scenario"] = {k: "not projected" for k in scenario if k not in mapped_top}
    for ship in scenario["ships"]:
        pilot = participants[ship["id"]]
        target = f"ship{int(ship['id'][4:]) ^ 1}"
        if ship["velocity"] != {"x": 0, "y": 0, "z": 0}:
            raise ValueError("Only stationary gunfights are supported")
        layers = {layer["name"]: {k: v for k, v in layer.items() if k != "name"}
                  for layer in ship["defense"]["layers"]}
        for layer in layers.values():
            layer["resonances"].pop("total", None)
        modules = []
        for ability in ship["abilities"]:
            if ability["mechanism"] != "direct" or not ability["turret"] or ability["effects"]:
                raise ValueError("Expected uneffected conventional turrets")
            stats, turret, reload = ability["stats"], ability["turret"], ability["reload"]
            modules.append({"id": ability["id"], "kind": "turret", "active": True, "target": target,
                            "damage": value(stats["damage"]), "cycleUs": round(value(stats["cycle"]) * 1e6),
                            "range": value(stats["range"]), "capacitorCost": value(stats["capacitorCost"]),
                            "profile": ability["damageProfile"], "tracking": value(turret["trackingRef"]),
                            "signatureResolution": value(turret["signatureResolutionRef"]),
                            "falloff": value(turret["falloffRef"]), "ammo": ability["ammo"],
                            "ammoPerActivation": ability["ammoPerActivation"], "reloadCapacity": reload["capacity"],
                            "reloadDurationUs": round(value(reload["durationRef"]) * 1e6),
                            "automaticReload": reload["automatic"], "reloadReserve": reload["reserve"]})
            mapped = {"id", "mechanism", "stats", "turret", "ammo", "ammoPerActivation", "damageProfile", "reload"}
            omissions[f"ships/{ship['id']}/abilities/{ability['id']}"] = {
                k: "not projected" for k in ability if k not in mapped}
        ships.append({"id": ship["id"], "team": ship["team"], "position": ship["position"],
                      "velocity": ship["velocity"], "signatureRadius": value(ship["signatureRadiusRef"]),
                      "lockRange": value(ship["lockRangeRef"]), "damageTakenMultiplier": 1,
                      "capacitorCapacity": ship["capacitorRecharge"]["capacity"],
                      "capacitorRechargeSeconds": ship["capacitorRecharge"]["rechargeSeconds"],
                      "capacitor": value(ship["capacitorRef"]),
                      "shieldRechargeSeconds": ship["shieldRecharge"]["rechargeSeconds"],
                      **layers, "lockedTargets": [target], "modules": modules})
        if value(ship["lockDurationRef"]) != 1:
            raise ValueError("Expected explicit one-second locks")
        mapped = {"id", "team", "position", "velocity", "signatureRadiusRef", "lockRangeRef", "capacitorRef",
                  "capacitorRecharge", "shieldRecharge", "defense", "abilities", "lockDurationRef"}
        omissions[f"ships/{ship['id']}"] = {k: "not projected" for k in ship if k not in mapped}
        fit = pilot["fit"]
        if fit["shipTypeId"] != 587 or fit["omittedSkills"] != "untrained":
            raise ValueError("Expected the original Rifter fit with unlisted skills untrained")
        for item in fit["items"]:
            if item["typeId"] not in (484, 520) or (item["typeId"] == 484 and item.get("chargeTypeId") != 178):
                raise ValueError("Unsupported fit item; extend rack/state mapping explicitly")
        fits.append({"hullTypeId": fit["shipTypeId"], "skills": {"defaultLevel": 0, "levels": fit["skills"]},
                     "modules": [{"rack": "high" if item.get("chargeTypeId") else "low",
                                  "index": item["slotIndex"], "typeId": item["typeId"], "state": "online",
                                  "chargeTypeId": item.get("chargeTypeId")} for item in fit["items"]],
                     "drones": [], "implants": [], "boosters": []})
    return {"scenario": {"seed": scenario["seed"], "ships": ships}, "fits": fits,
            "firstActivationUs": 1_000_000, "simulatedSeconds": 8,
            "mapping": {"unmappedFields": omissions, "unusedConstants": sorted(constants.keys() - used),
                        "nestedOmissions": ["defense.ruleVersion/provenance/totalHitpoints/destroyed",
                                            "defense.layers[].name/resonances.total (derived metadata)",
                                            "capacitorRecharge.provenance", "shieldRecharge.capacity/provenance",
                                            "abilities[].reload.cargoKey", "attributes schema/units/verification",
                                            "attributes.objects[].kind/ownerId/tags",
                                            "attributes.objects[].attributes.*.base unit/ref/args (constant only)",
                                            "request metadata/supplies (already assembled into scenario)",
                                            "fit metadata and fitting graph (recompiled only for validation)"],
                        "lockGap": "Completed locks preset; acquisition is not implemented for this fleet family"}}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("scenario", type=Path)
    parser.add_argument("request", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--mapping-output", type=Path,
                        help="Publish the exact field/constant omission ledger separately")
    args = parser.parse_args()
    converted = convert(read(args.scenario), read(args.request))
    converted["sourceSha256"] = hashlib.sha256(args.scenario.read_bytes()).hexdigest()
    args.output.write_text(json.dumps(converted, indent=2, allow_nan=False) + "\n", encoding="utf-8")
    if args.mapping_output:
        ledger = {"sourceSha256": converted["sourceSha256"], **converted["mapping"]}
        args.mapping_output.write_text(json.dumps(ledger, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
