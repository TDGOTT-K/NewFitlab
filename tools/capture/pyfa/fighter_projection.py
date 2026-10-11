"""Admit only exact fighter quantities through the unchanged fitted eos amount setter."""


def quantities(fit, paths, requested):
    return [{"path": path, "typeId": paths[path].item.ID, "name": paths[path].item.name,
             "recordedQuantity": count, "quantity": paths[path].amount,
             "maxQuantity": paths[path].fighterSquadronMaxSize, "ownerBound": paths[path].owner is fit}
            for path, count in requested.items()]


def finish_fit(fit, paths, input_types, requested):
    fit.calculateModifiedAttributes()
    # A pre-calculation full squadron becomes eos's -1 sentinel and follows later hull size changes.
    # Assign recorded quantities only after the fitted maximum is known, using the public setter.
    for path, count in requested.items():
        paths[path].amount = count
    changed = [row for row in quantities(fit, paths, requested) if row["quantity"] != row["recordedQuantity"]]
    if changed:
        details = "; ".join(f"{r['path']} {r['name']}: requested {r['recordedQuantity']}, "
                            f"observed {r['quantity']}, fitted maximum {r['maxQuantity']}" for r in changed)
        raise ValueError("FIGHTER_QUANTITY: pinned Pyfa cannot preserve recorded quantity: " + details)
    active = sum(d.amountActive for d in fit.drones)
    bandwidth = sum(d.amountActive * d.getModifiedItemAttr("droneBandwidthUsed") for d in fit.drones)
    if active > fit.extraAttributes["maxActiveDrones"] or bandwidth > fit.ship.getModifiedItemAttr("droneBandwidth", 0):
        raise ValueError("Drone request exceeds final active count or bandwidth; cannot capture a legal total")
    return fit, paths, input_types
