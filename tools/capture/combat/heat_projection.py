"""Cold projection of actual unchanged-runtime heat captures; no game-rule calculations."""


def project(captured, setup):
    captured["input"]["locks"] = setup["locks"]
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
        if parts[1] == "shots":
            parts[2] = identities[parts[2]]
        stats["/".join(parts)] = value
    # Compare numerical thermal rolls too, not only eventual hitpoints or a burnout flag.
    for frame in captured["frames"]:
        time = frame["timeUs"]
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
