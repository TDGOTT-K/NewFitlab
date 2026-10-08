"""Issue #93: capture only the four diagnostic inputs with the existing paired exporters.

Run with the pinned Pyfa venv: python tools/capture/overload_stacking.py --pyfa PATH --sde ZIP --cli DLL
The CLI must be an unchanged build of legacy.FROZEN_COMMIT. Raw legacy output stays in its printed directory.
Diagnostic references and Pyfa's actual affected-by records stay outside the accepted cases/fits corpus.
"""
import argparse
from contextlib import redirect_stdout
import importlib.util
import io
import json
from pathlib import Path
import shutil
import sys
import zipfile


ROOT = Path(__file__).resolve().parents[2]
DIAGNOSTIC = ROOT / "cases/diagnostics/93"


def load(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def save(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False) + "\n", encoding="utf-8")


def trace_pyfa(pyfa, ids):
    import eos.modifiedAttributeDict as modified
    original_exp = modified.exp
    calculations = []

    def observed_exp(argument):
        local = sys._getframe(1).f_locals
        result = original_exp(argument)
        calculations.append({"attribute": local["key"], "group": local["penaltyGroup"],
                             "rank": local["i"], "factor": local["bonus"], "before": local["val"],
                             "penalty": result})
        return result

    # Observe the actual upstream call without changing source files, inputs or returned math results.
    modified.exp = observed_exp
    try:
        for case in ids:
            calculations.clear()
            document = json.loads((DIAGNOSTIC / f"cases/fits/{case}.json").read_text(encoding="utf-8"))
            fit, entities, _ = pyfa.parse_fit(document)
            traces = {}
            for path, entity in entities.items():
                attrs = entity.itemModifiedAttributes
                traces[path] = {}
                for name in attrs.iterAfflictions():
                    afflictions = []
                    for records in attrs.getAfflictions(name).values():
                        for source, operation, group, before, after, used in records:
                            item = getattr(source, "item", None)
                            afflictions.append({"sourceType": getattr(item, "ID", None),
                                                "sourceName": getattr(item, "name", str(source)),
                                                "operation": str(operation), "stackingGroup": group,
                                                "preResistanceAmount": before, "postResistanceAmount": after,
                                                "used": used})
                    traces[path][name] = {"base": attrs.getOriginal(name), "final": attrs[name],
                                          "afflictions": afflictions}
            save(DIAGNOSTIC / f"raw/pyfa/{case}.json", {"affectedBy": traces, "penaltyCalls": calculations})
    finally:
        modified.exp = original_exp


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--cli", type=Path, required=True)
    args = parser.parse_args()
    (DIAGNOSTIC / "raw").mkdir(parents=True, exist_ok=True)
    ids = [p.stem for p in sorted((DIAGNOSTIC / "cases/fits").glob("*.json"))]
    selected = [arg for case in ids for arg in ("--case", case)]
    legacy = load("legacy_capture", ROOT / "tools/capture/legacy/capture.py")
    legacy.ROOT = DIAGNOSTIC
    sys.argv = ["capture.py", "--cli", str(args.cli), "--commit", legacy.FROZEN_COMMIT,
                "--output", str(DIAGNOSTIC / "cases/ref/legacy"), *selected]
    log = io.StringIO()
    with redirect_stdout(log):
        legacy.main()
    print(log.getvalue(), end="")
    raw = Path(log.getvalue().splitlines()[0].removeprefix("Raw capture: "))
    shutil.make_archive(str(DIAGNOSTIC / "raw/legacy"), "zip", raw)
    sys.path.insert(0, str(ROOT / "tools/capture/pyfa"))
    pyfa = load("pyfa_capture", ROOT / "tools/capture/pyfa/capture.py")
    pyfa.ROOT = DIAGNOSTIC
    sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *selected]
    if pyfa.main():
        return 1
    for name in ("quirks.json", "tolerance.json"):
        shutil.copyfile(ROOT / f"cases/{name}", DIAGNOSTIC / f"cases/{name}")
    shutil.copyfile(ROOT / "cases/ref/pyfa/handlers.json", DIAGNOSTIC / "cases/ref/pyfa/handlers.json")
    trace_pyfa(pyfa, ids)
    with zipfile.ZipFile(args.sde) as archive:
        type_ids = {594, 24694, 1183, 31045, 10858, 24443, 3328, 3337, 3393, 3416}
        dogma = [r for r in map(json.loads, archive.open("typeDogma.jsonl")) if r["_key"] in type_ids]
        effect_ids = {e["effectID"] for r in dogma for e in r.get("dogmaEffects", [])}
        effects = [r for r in map(json.loads, archive.open("dogmaEffects.jsonl")) if r["_key"] in effect_ids]
        attribute_ids = {a["attributeID"] for r in dogma for a in r.get("dogmaAttributes", [])}
        attributes = [r for r in map(json.loads, archive.open("dogmaAttributes.jsonl"))
                      if r["_key"] in attribute_ids]
        save(DIAGNOSTIC / "raw/sde.json", {"source": pyfa.LOCK, "typeDogma": dogma,
                                          "dogmaEffects": effects, "dogmaAttributes": attributes})
    return 0


if __name__ == "__main__":
    sys.exit(main())
