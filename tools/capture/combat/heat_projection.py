"""Cold projection of actual unchanged-runtime heat captures; no game-rule calculations."""


def project(captured, setup):
    captured["input"]["locks"] = setup["locks"]
    # #147 explicitly supersedes frozen missile flight/contact. Retain the native raw consumers,
    # but certify only paid source/thermal observations, not those incompatible target HP timings.
    missile_targets = set()
    if "sourceHeat" in captured["input"]:
        missile_sources = {s["id"] for s in captured["input"]["ships"]
                           if any(a.get("missileApplication") is not None
                                  for a in s["capabilities"]["abilities"].values())}
        missile_targets = {c["target"] for c in setup["heatCommands"]
                           if c["ship"] in missile_sources and c.get("kind") == "activate"}
        captured["input"]["nativeMissileFlightExcluded"] = sorted(missile_targets)
    identities, counts = {}, {}
    for event in captured["events"]:
        if event.get("turret") is None:
            continue
        module = f"{event['sourceId']}/{event['entityId']}"
        counts[module] = counts.get(module, 0) + 1
        identities[str(event["sequence"])] = f"{module}/{counts[module]}"
    stats = {}
    for key, value in captured["stats"].items():
        parts = key.split("/")
        if len(parts) == 4 and parts[1] == "ships" and parts[2] in missile_targets \
                and parts[3] in ("shield", "armor", "hull"):
            continue
        if parts[1] == "shots":
            parts[2] = identities[parts[2]]
        stats["/".join(parts)] = value
    # Compare numerical thermal rolls too, not only eventual hitpoints or a burnout flag.
    for frame in captured["frames"]:
        time = frame["timeUs"]
        if "sourceHeat" in captured["input"]:
            for ship in frame["ships"]:
                capabilities = ship["hull"]["capabilities"]
                for key in ("maxSpeed", "lockRange", "scanResolutionMm", "signatureRadiusMeters", "warpStatus"):
                    if capabilities[key] is not None:
                        stats[f"{time}/ships/{ship['id']}/consumers/{key}"] = capabilities[key]
                for ability, live in capabilities["abilities"].items():
                    if live.get("turret") is not None:
                        prefix = f"{time}/modules/{ship['id']}/{ability}/recipient/"
                        stats[prefix + "turretTracking"] = live["turret"]["tracking"]
                        stats[prefix + "range"] = live["range"]
                        stats[prefix + "turretFalloff"] = live["turret"]["falloffMeters"]
        ordinals = {}
        for roll in captured["thermalRolls"]:
            if roll["timeUs"] > time:
                continue
            module = f"{roll['shipId']}/{roll['sourceModuleId']}/{roll['recipientModuleId']}"
            ordinals[module] = ordinals.get(module, 0) + 1
            prefix = f"{time}/thermal/{module}/{ordinals[module]}/"
            stats[prefix + "sample"] = roll["sample"]
            stats[prefix + "probability"] = roll["probability"]
        for event in captured["events"]:
            if event["timeUs"] > time or event["kind"] not in ("CommandAccepted", "CommandRejected"):
                continue
            prefix = f"{time}/commands/{event['causeId']}/"
            if event["kind"] == "CommandAccepted":
                stats[prefix + "code"] = 0
            elif event["reason"] == "MODULE_BURNED_OUT":
                stats[prefix + "code"] = -104
            else:
                raise ValueError(f"Unclassified heat command rejection: {event['reason']}")
    captured["stats"] = stats
