"""#544: pinned effect6693 audit and all-six-bearer bay/deployed static source controls.

Run with the Pyfa venv Python and --sde/--pyfa/--db; --capture generates only this batch.
No projected recipient values or experimental legacy combat rules become fitting references.
"""
import argparse
import contextlib
import hashlib
import io
import json
from pathlib import Path
import sys
import tempfile
import zipfile

from pyfa_source_audit import verify
from warp_disrupt_actions import COMMIT, LEGACY, ROOT, collector, read, save

BEARERS = (23506, 23713, 23715, 92464, 92465, 92466)
STATES = ("bay", "deployed")


def name(tid, state):
    return f"inventory-sensor-damp-entity-{tid}-{state}"


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(n):
            return {r["_key"]: r for r in map(json.loads, archive.open(n + ".jsonl"))}
        effects, types, groups, dogma = (table(n) for n in ("dogmaEffects", "types", "groups", "typeDogma"))
    assert effects[6693] == {"_key": 6693, "disallowAutoRepeat": False, "dischargeAttributeID": 6,
        "distribution": 1, "durationAttributeID": 73, "effectCategoryID": 2, "electronicChance": False,
        "guid": "effects.ElectronicAttributeModifyTarget", "isAssistance": False, "isOffensive": True,
        "isWarpSafe": False, "name": "remoteSensorDampEntity", "propulsionChance": False,
        "published": False, "rangeAttributeID": 54, "rangeChance": False}
    # No publication/category filter: guard against silently dropping any bearer family.
    assert sorted(t for t, d in dogma.items()
                  if any(e["effectID"] == 6693 for e in d.get("dogmaEffects", []))) == list(BEARERS)
    for tid in BEARERS:
        group = types[tid]["groupID"]
        assert types[tid]["published"] and groups[group]["categoryID"] == 18
        assert group == (639 if tid < 92464 else 100)
        assert [e for e in dogma[tid]["dogmaEffects"] if e["effectID"] == 6693] == [
            {"effectID": 6693, "isDefault": group == 639}]
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert attrs[309] == attrs[566] < 0 and attrs[2138] == 2112 and 6 not in attrs
    verify(args.pyfa)
    print("Pinned effect6693: all six published bearers retained; no modifierInfo or expression")
    return types


def pyfa_dispatch(pyfa, args):
    pyfa.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    from eos.effects import Effect6693
    for tid in BEARERS:
        assert eos.db.getItem(tid).effects["remoteSensorDampEntity"].handler is Effect6693.handler
    # Execute the unchanged handler's owned-context early return; neither source nor recipient is read.
    Effect6693.handler(None, None, ("drone",), None)
    print("All six actual Pyfa dispatches select Effect6693; owned context returns without writes")


def capture(args, types, pyfa):
    for tid in BEARERS:
        for state in STATES:
            case = {"id": name(tid, state), "source": "issue #544 owned dampener drone; no recipient",
                    "eft": f"[Dominix, Sensor dampener drone source]\n\n{types[tid]['name']['en']} x1",
                    "skills": "all5", "droneActive": {"drone:0": int(state == "deployed")}}
            save(ROOT / f"cases/fits/{case['id']}.json", case)
    cases = [a for t in BEARERS for s in STATES for a in ("--case", name(t, s))]
    sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *cases]
    assert pyfa.main() == 0
    legacy = collector("legacy")
    with tempfile.TemporaryDirectory(prefix="sensor-damp-entity-") as tmp:
        sys.argv = ["capture.py", "--legacy-root", str(args.legacy_root), "--output", tmp,
                    "--workers", "2", *cases]
        log = io.StringIO()
        with contextlib.redirect_stdout(log):
            legacy.main()
        print(log.getvalue())
        raw = Path(next(line.removeprefix("Raw capture: ") for line in log.getvalue().splitlines()
                        if line.startswith("Raw capture: ")))
        assert not read(raw / "failures.json")
        for tid in BEARERS:
            for state in STATES:
                case_id = name(tid, state)
                ref = read(Path(tmp) / f"{case_id}.json")
                save(ROOT / f"cases/ref/legacy/{case_id}.json", ref)
                result = read(raw / case_id / "sde-fit.json")
                save(ROOT / f"cases/ref/legacy/sensor-damp-entity/{case_id}.json",
                     {"generator": ref["generator"], "input": read(raw / case_id / "fit-all5.json"),
                      "coverage": [c for c in result["coverage"] if c["effectId"] == 6693],
                      "staticCoverageComplete": result["staticCoverageComplete"],
                      "errors": result["errors"], "warnings": result["warnings"]})


def validate():
    for tid in BEARERS:
        for source in ("pyfa", "legacy"):
            refs = [read(ROOT / f"cases/ref/{source}/{name(tid, state)}.json") for state in STATES]
            for ref in refs:
                assert ref["generator"]["version"] == (COMMIT if source == "legacy" else "v2.68.0")
                assert ref["generator"]["data"] == "3503375"
                assert not ref.get("dataMismatch")
            # Combat drones acquire extra damage readouts when deployed; common source values stay fixed.
            for item, attrs in refs[0]["items"].items():
                assert all(refs[1]["items"][item][a] == v for a, v in attrs.items())
            for stat in ("lock.range", "lock.scanres"):
                assert refs[0]["stats"][stat] == refs[1]["stats"][stat]
        for state in STATES:
            case_id = name(tid, state)
            receipt = read(ROOT / f"cases/ref/legacy/sensor-damp-entity/{case_id}.json")
            assert receipt["staticCoverageComplete"] and not receipt["errors"] and not receipt["warnings"]
            assert len(receipt["coverage"]) == 1
            assert receipt["coverage"][0]["status"] == (
                "outside_static_projection" if tid < 92464 else "inactive_state")
            drone, = receipt["input"]["drones"]
            assert drone["typeId"] == tid and drone["deployed"] == (state == "deployed")
        print(tid, "bay/deployed fitted attributes unchanged; recipient behavior not certified")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    types = audit(args)
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    if args.capture:
        capture(args, types, pyfa)
    pyfa_dispatch(pyfa, args)
    validate()


if __name__ == "__main__":
    main()
