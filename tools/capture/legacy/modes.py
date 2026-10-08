"""Select actual pinned Defense Mode identities per hull; frozen legacy validates every selection."""
import json


def defense_modes(data):
    with (data / "types.jsonl").open(encoding="utf-8") as stream:
        types = {r["_key"]: r for r in map(json.loads, stream)}
    modes = {r["name"]["en"]: tid for tid, r in types.items() if r["groupID"] == 1306}
    # Mode types are legitimately unpublished; hull/name association matches current-main EFT defaults.
    return {tid: modes[r["name"]["en"] + " Defense Mode"] for tid, r in types.items()
            if r["groupID"] == 1305 and r.get("published")}
