"""Resume may extend source fingerprints, but cannot change the frozen execution contract."""
import json


SOURCE_FIELDS = {"inputs", "asset_inputs"}
CONTRACT_CHANGED = "resume task or suite contract changed; coordinator must reconcile it"


def _identity(value):
    # JSON preserves value types and list order; object key order is not part of the contract.
    return json.dumps(value, sort_keys=True, ensure_ascii=False)


def _additions(old, new, field):
    if field in old and field not in new:
        raise ValueError(CONTRACT_CHANGED)
    before, after = old.get(field, []), new.get(field, [])
    if not isinstance(before, list) or not isinstance(after, list):
        raise ValueError(CONTRACT_CHANGED)
    remaining = list(after)
    for item in before:
        key = _identity(item)
        index = next((i for i, value in enumerate(remaining) if _identity(value) == key), None)
        if index is None:
            raise ValueError(CONTRACT_CHANGED)
        remaining.pop(index)
    if field == "asset_inputs":
        prior_paths = {item["path"] for item in before}
        if any(item["path"] in prior_paths for item in remaining):
            # An existing scope cannot acquire different exclusions by appending a second selector.
            raise ValueError(CONTRACT_CHANGED)
    return remaining


def suite_source_extensions(previous, current):
    """Return this resume's added source declarations; require every old declaration unchanged."""
    if set(previous) != set(current):
        raise ValueError(CONTRACT_CHANGED)
    extensions = {}
    for name, old in previous.items():
        new = current[name]
        old_contract = {k: v for k, v in old.items() if k not in SOURCE_FIELDS}
        new_contract = {k: v for k, v in new.items() if k not in SOURCE_FIELDS}
        if _identity(old_contract) != _identity(new_contract):
            raise ValueError(CONTRACT_CHANGED)
        added = {}
        for field in sorted(SOURCE_FIELDS):
            items = _additions(old, new, field)
            if items:
                added[field] = items
        if added:
            extensions[name] = added
    return extensions
