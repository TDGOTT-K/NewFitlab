"""Specialized total hull capacities from actual fitted upstream attributes, never inventory usage."""
import json
import zipfile

KINDS = {
    "shipMaintenanceBayCapacity": "ship_maintenance_bay", "fleetHangarCapacity": "fleet_hangar",
    "specialFuelBayCapacity": "fuel_bay", "generalMiningHoldCapacity": "general_mining",
    "specialGasHoldCapacity": "gas", "specialMineralHoldCapacity": "mineral",
    "specialSalvageHoldCapacity": "salvage", "specialShipHoldCapacity": "ship",
    "specialSmallShipHoldCapacity": "small_ship", "specialMediumShipHoldCapacity": "medium_ship",
    "specialLargeShipHoldCapacity": "large_ship", "specialIndustrialShipHoldCapacity": "industrial_ship",
    "specialAmmoHoldCapacity": "ammo", "specialCommandCenterHoldCapacity": "command_center",
    "specialPlanetaryCommoditiesHoldCapacity": "planetary_commodities", "specialMaterialBayCapacity": "material_bay",
    "specialQuafeHoldCapacity": "quafe", "specialCorpseHoldCapacity": "corpse",
    "specialBoosterHoldCapacity": "booster", "specialSubsystemHoldCapacity": "subsystem",
    "specialIceHoldCapacity": "ice", "specialAsteroidHoldCapacity": "asteroid",
    "specialMobileDepotHoldCapacity": "mobile_depot", "specialColonyResourcesHoldCapacity": "colony_resources",
    "specialExpeditionHoldCapacity": "expedition",
}


def definitions(source):
    if source.is_dir():
        rows = map(json.loads, (source / "dogmaAttributes.jsonl").read_text(encoding="utf-8").splitlines())
    else:
        with zipfile.ZipFile(source) as archive:
            rows = list(map(json.loads, archive.open("dogmaAttributes.jsonl")))
    holds = {r["name"]: r for r in rows if r["name"] in KINDS
             or r["name"].startswith("special") and r["name"].endswith("Capacity")}
    if set(holds) != set(KINDS) or any(r.get("unitID") != 9 for r in holds.values()):
        raise ValueError("HOLD_DEFINITIONS: pinned names/volume units differ")
    return holds


def pyfa_stats(fit, definitions):
    if fit.ship.item.category.ID != 6:
        return {}
    return {f"hold.{KINDS[name]}_m3": float(fit.ship.getModifiedItemAttr(name))
            for name in definitions if name in fit.ship.item.attributes and fit.ship.item.attributes[name].value > 0}


def legacy_stats(analysis, ship_type, data, definitions):
    # sde-fit EvaluateAll emits DogmaEvaluator.Evaluate("ship", id) traces for declared hull attributes.
    # These are genuine final total capacities; no occupancy, remaining-space or copied bonus formula.
    with (data / "typeDogma.jsonl").open(encoding="utf-8") as stream:
        hull = next(r for r in map(json.loads, stream) if r["_key"] == ship_type)
    base = {a["attributeID"]: a["value"] for a in hull.get("dogmaAttributes", [])}
    result = {}
    for name, definition in definitions.items():
        aid = definition["_key"]
        if base.get(aid, 0) <= 0:
            continue
        trace = analysis["attributes"][f"ship/{aid}"]
        if trace["unitId"] != 9:
            raise ValueError(f"HOLD_UNIT: {trace}")
        result[f"hold.{KINDS[name]}_m3"] = float(trace["value"])
    return result
