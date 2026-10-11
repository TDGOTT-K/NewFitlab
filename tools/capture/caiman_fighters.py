"""#335: reproduce the pinned Caiman fighter projection without certifying it.

Run with the pinned Python environment after pyfa/setup.ps1. The public Pyfa
APIs and historical reference boundary are checked without writing any files.
--json prints diagnostic evidence to stdout; it never certifies fighter values.
"""
import argparse
import ast
import hashlib
import importlib.util
import json
from pathlib import Path
import re
import sys
import traceback

from pyfa_source_audit import PYFA_SHA, verify

ROOT = Path(__file__).resolve().parents[2]
CASE = "kb-45647"
REFERENCE = ROOT / "cases/ref/pyfa/kb-45647.json"
REFERENCE_SHA = "c625123195d3857b16973e6f3504f19315f281f494b5b6355ca6d3a7c71337f0"
EFT_SHA = "b2faef4ecbb393c2e30f35a01bc3d8c9e247479c54012363956d5e03278dffe5"


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def load(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def canonical_hash(path):
    value = json.dumps(read(path), sort_keys=True, separators=(",", ":"),
                       ensure_ascii=False, allow_nan=False)
    return hashlib.sha256(value.encode("utf-8")).hexdigest()


def failure(error):
    return {"type": type(error).__name__, "message": str(error),
            "frames": [{"file": Path(f.filename).name, "function": f.name}
                       for f in traceback.extract_tb(error.__traceback__)]}


def recorded_cargo(case, eos):
    expected = []
    for line in case["eft"].split("\n\n")[-1].splitlines():
        match = re.fullmatch(r"(.+) x(\d+)", line)
        assert match is not None, line
        item = eos.db.getItem(match[1], useCache=False)
        assert item is not None, match[1]
        expected.append({"typeId": item.ID, "name": item.name,
                         "quantity": int(match[2])})
    return expected


def api_evidence(source):
    members = {
        "eos/saveddata/fighter.py": ("Fighter", ("amount",)),
        "eos/saveddata/fit.py": ("Fit", ("fighters", "cargo", "fighterBayUsed", "fighterTubesUsed")),
        "service/port/eft.py": ("AbstractFit", ("addFighter",)),
    }
    evidence = []
    for path, (owner, names) in members.items():
        raw = (source / path).read_bytes()
        text = raw.decode("utf-8")
        cls = next(node for node in ast.parse(text).body if isinstance(node, ast.ClassDef) and node.name == owner)
        evidence.append({
            "path": path, "sha256": hashlib.sha256(raw).hexdigest(),
            "members": [{"name": node.name, "line": node.lineno,
                         "source": ast.get_source_segment(text, node)}
                        for node in cls.body if isinstance(node, ast.FunctionDef) and node.name in names],
        })
    return evidence


def pyfa_projection(args, case):
    verify(args.pyfa)
    assert hashlib.sha256(case["eft"].encode("utf-8")).hexdigest() == EFT_SHA
    assert canonical_hash(REFERENCE) == REFERENCE_SHA
    sys.path.insert(0, str(ROOT / "tools/capture/pyfa"))
    capture = load("caiman_pyfa", ROOT / "tools/capture/pyfa/capture.py")
    from fighter_projection import quantities

    version = capture.bootstrap(args.pyfa, False, args.sde)
    import eos.db

    expected = recorded_cargo(case, eos)
    fit, paths, input_types, requested = capture._parse_fit(case, args.sde)
    actual = [{"typeId": stack.item.ID, "name": stack.item.name,
               "quantity": stack.amount} for stack in fit.cargo]
    assert actual == expected
    assert not fit.drones and not fit.boosters and not fit.implants
    assert [(paths[path].item.name, count) for path, count in requested.items()] == [
        ("Einherji II", 25)]

    # Assign through the public API after fitting, which exposes the six-member cap.
    fit.calculateModifiedAttributes()
    for path, count in requested.items():
        paths[path].amount = count
    projection = quantities(fit, paths, requested)
    assert projection == [{"path": "drone:0", "typeId": 40559, "name": "Einherji II",
                           "recordedQuantity": 25, "quantity": 6,
                           "maxQuantity": 6, "ownerBound": True}]
    fighter = paths["drone:0"]
    assert fit.fighterBayUsed == fighter.item.attributes["volume"].value * 6
    assert fit.fighterTubesUsed == 1
    fighter.active = False
    fighter.amount = 25
    inactive = {"fighters": quantities(fit, paths, requested),
                "fighterBayUsed": fit.fighterBayUsed, "fighterTubesUsed": fit.fighterTubesUsed}
    assert inactive["fighters"] == projection and inactive["fighterTubesUsed"] == 0
    fighter.active = True

    try:
        capture.parse_fit(case, args.sde)
    except ValueError as error:
        assert str(error) == (
            "FIGHTER_QUANTITY: pinned Pyfa cannot preserve recorded quantity: "
            "drone:0 Einherji II: requested 25, observed 6, fitted maximum 6")
        rejection = failure(error)
    else:
        raise AssertionError("Caiman quantity is now capturable; collect a genuine reference")

    diagnostic = capture.stats(fit)
    exclusions = capture.total_exclusions(fit, {})
    assert exclusions == {
        key: "unsupported damage component: Raysere's Modified Large EMP Smartbomb "
        "(group 72); fighters are out of scope: Einherji II"
        for key in ("dps.total", "volley.total")}
    reference = read(REFERENCE)
    assert "drone:0" not in reference["items"]
    assert reference["comparisonExclusions"] == exclusions
    assert reference["stats"]["dps.drone"] == 0.0
    assert reference["stats"]["volley.drone"] == 0.0
    return {
        "case": CASE,
        "generator": {"tool": "pyfa", "version": version, "data": "3503375"},
        "pyfaArchiveSha256": PYFA_SHA,
        "sdeSha256": capture.LOCK["sha256"],
        "eftSha256": hashlib.sha256(case["eft"].encode("utf-8")).hexdigest(),
        "cargo": actual,
        "recordedFighters": [{"name": "Einherji II", "quantity": 25}],
        "ownerBoundProjection": projection,
        "inactiveFighterProbe": inactive,
        "pinnedApiEvidence": api_evidence(args.pyfa),
        "rejection": rejection,
        "diagnosticOnlyStatsForRejectedProjection": diagnostic,
        "comparisonExclusions": exclusions,
        "existingStaticReference": {
            "path": "cases/ref/pyfa/kb-45647.json",
            "referenceCanonicalSha256": canonical_hash(REFERENCE),
            "fighterItemPaths": [],
            "excludedStats": sorted(reference["comparisonExclusions"]),
        },
        "referenceCertified": False,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--json", action="store_true")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--sde", type=Path, required=True)
    args = parser.parse_args()
    case = read(ROOT / f"cases/fits/{CASE}.json")
    diagnostic = pyfa_projection(args, case)
    if args.json:
        print(json.dumps(diagnostic, ensure_ascii=False, allow_nan=False, indent=2))
    else:
        print("Caiman: Einherji II x25 projects to six and remains rejected by the public setter.")
        print("Cargo: all seven recorded stacks retain their exact type, name, quantity and order.")


if __name__ == "__main__":
    main()
