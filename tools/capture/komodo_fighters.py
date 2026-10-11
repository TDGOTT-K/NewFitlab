"""#333: reproduce pinned Komodo fighter/cargo API limits without certifying altered quantities.

Use the pinned Pyfa Python environment after setup.ps1. --capture retains diagnostic receipts;
otherwise repeat the actual APIs and compare the receipts without writing reference answers.
--legacy-raw is the raw directory printed by legacy/capture.py --case kb-45649.
"""
import argparse
import hashlib
import importlib.util
import json
from pathlib import Path
import re
import subprocess
import sys
import tempfile
import traceback

from pyfa_source_audit import PYFA_SHA, verify

ROOT = Path(__file__).resolve().parents[2]
CASE = "kb-45649"
RECEIPTS = ROOT / "cases/ref/pyfa/fighter-projection"
FIGHTERS = (("Dragonfly II", 9), ("Ametat II", 6), ("Malleus II", 6))
QUANTITY_REJECTION = ("FIGHTER_QUANTITY: pinned Pyfa cannot preserve recorded quantity: "
                      "drone:0 Dragonfly II: requested 9, observed 6, fitted maximum 6")


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def load(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def failure(error):
    return {"type": type(error).__name__, "message": str(error),
            "frames": [{"file": Path(f.filename).name, "function": f.name}
                       for f in traceback.extract_tb(error.__traceback__)]}


def recorded_fit(case, capture, sde):
    """Inspect the exact recorded input before fitted quantity admission can reject it."""
    import eos.db

    assert case["id"] == CASE
    assert case["eft"].split("\n\n")[-2].splitlines() == [f"{name} x{count}" for name, count in FIGHTERS]
    expected = []
    for line in case["eft"].split("\n\n")[-1].splitlines():
        match = re.fullmatch(r"(.+) x(\d+)", line)
        assert match is not None, line
        item = eos.db.getItem(match[1], useCache=False)
        expected.append({"typeId": item.ID, "name": item.name, "quantity": int(match[2])})
    fit, paths, input_types, requested = capture._parse_fit(case, sde)
    cargo = [{"typeId": c.item.ID, "name": c.item.name, "quantity": c.amount} for c in fit.cargo]
    assert cargo == expected and len(cargo) == 12
    assert not fit.boosters and not fit.implants and not fit.drones
    assert [(paths[p].item.name, n) for p, n in requested.items()] == list(FIGHTERS)
    return fit, paths, input_types, requested, cargo


def quantity_rejection(case, capture, sde, fit, paths, input_types, requested):
    """Accept only the known gap, never an unrelated parser/calculation failure."""
    from fighter_projection import finish_fit, quantities

    try:
        finish_fit(fit, paths, input_types, requested)
    except ValueError as error:
        assert str(error) == QUANTITY_REJECTION, str(error)
        rejected = failure(error)
    else:
        raise AssertionError("Komodo quantities are now capturable; collect a genuine reference")
    final = quantities(fit, paths, requested)
    assert [(r["path"], r["typeId"], r["name"], r["recordedQuantity"], r["quantity"],
             r["maxQuantity"], r["ownerBound"]) for r in final] == [
        (f"drone:{n}", tid, name, count, 6, 6, True)
        for n, (tid, (name, count)) in enumerate(zip((40557, 40560, 40561), FIGHTERS))]
    try:
        capture.parse_fit(case, sde)
    except ValueError as error:
        assert str(error) == QUANTITY_REJECTION, str(error)
    else:
        raise AssertionError("Production collector must reject the changed fighter quantity")
    return rejected, final


def pyfa_projection(args, case):
    verify(args.pyfa)  # Verify the entire unchanged pinned tree before importing eos.
    sys.path.insert(0, str(ROOT / "tools/capture/pyfa"))
    capture = load("komodo_pyfa", ROOT / "tools/capture/pyfa/capture.py")
    from fighter_projection import quantities
    version = capture.bootstrap(args.pyfa, False, args.sde)
    fit, paths, input_types, requested, cargo = recorded_fit(case, capture, args.sde)

    # Explicitly reproduce the old collector's construction sequence, through unchanged eos APIs.
    for path, count in requested.items():
        fighter = paths[path]
        fighter.owner = None
        fighter.amount = count
    fit.calculateModifiedAttributes()
    baseline = {"fighters": quantities(fit, paths, requested)}
    try:
        capture.stats(fit)
    except AttributeError as error:
        assert str(error) == "'NoneType' object has no attribute 'factorReload'"
        baseline["failure"] = failure(error)
    else:
        raise AssertionError("Missing-owner failure no longer reproduces; investigate upstream change")

    for fighter in fit.fighters:
        fighter.owner = fit  # Public mapped relationship; no private amount override or fake reload owner.
    rejected, final = quantity_rejection(case, capture, args.sde, fit, paths, input_types, requested)
    # These are actual upstream outputs for the rejected 6/6/6 projection, NOT a reference for 9/6/6.
    diagnostic = capture.stats(fit)
    assert capture.total_exclusions(fit, {}) == {
        key: "fighters are out of scope: Dragonfly II; fighters are out of scope: Ametat II; "
             "fighters are out of scope: Malleus II" for key in ("dps.total", "volley.total")}
    return {"case": CASE, "generator": {"tool": "pyfa", "version": version, "data": "3503375"},
            "pyfaArchiveSha256": PYFA_SHA, "sdeSha256": capture.LOCK["sha256"],
            "eftSha256": hashlib.sha256(case["eft"].encode("utf-8")).hexdigest(),
            "cargo": cargo, "previousCollectorExperiment": baseline, "ownerBoundProjection": final,
            "rejection": rejected, "diagnosticOnlyStatsForRejectedProjection": diagnostic,
            "comparisonExclusions": capture.total_exclusions(fit, {}), "referenceCertified": False}


def legacy_projection(args, case, cargo):
    legacy = load("komodo_legacy", ROOT / "tools/capture/legacy/capture.py")
    generator = read(args.legacy_raw / "capture.json")["generator"]
    assert generator["version"] == legacy.FROZEN_COMMIT
    assert generator["sourceSha256"] == read(ROOT / "data/source-lock.json")["sha256"]
    cli = args.legacy_raw / "build/bin/NEngine.Cli/release/NEngine.Cli.dll"
    assert hashlib.sha256((cli.parent / "NEngine.Core.dll").read_bytes()).hexdigest() == generator["coreDllSha256"]
    assert (args.legacy_raw / CASE / "source.eft").read_text(encoding="utf-8-sig") == case["eft"]
    imported = read(args.legacy_raw / CASE / "sde-eft-import.json")
    dotnet = args.legacy_root / ".tools/dotnet/dotnet.exe"
    with tempfile.TemporaryDirectory(prefix="komodo-import-") as directory:
        text, output = Path(directory) / "source.eft", Path(directory) / "import.json"
        text.write_text(case["eft"], encoding="utf-8")
        legacy.run([str(dotnet), str(cli), "sde-eft-import", "--data", str(args.legacy_data),
                    "--id", CASE, "--text", str(text), "--out", str(output)], args.legacy_root)
        assert read(output) == imported, "Frozen import changed on actual replay"
        # Also test the native inventory API, independently of the EFT parser, on the exact cargo list.
        # This deliberately bare hull is only an admission probe, never a replacement fitting reference.
        probe = {"id": "komodo-cargo-admission", "buildNumber": 3503375, "shipTypeId": 45649,
                 "omittedSkills": "untrained", "inventory": {"cargo": [
                     {"id": f"cargo-{n}", "typeId": c["typeId"], "quantity": c["quantity"]}
                     for n, c in enumerate(cargo)]}}
        request = Path(directory) / "cargo-probe.json"
        request.write_text(json.dumps(probe), encoding="utf-8")
        result = subprocess.run([str(dotnet), str(cli), "sde-fit", "--data", str(args.legacy_data),
                                 "--fit", str(request)], cwd=args.legacy_root, capture_output=True, timeout=300)
        native = {"request": probe, "exitCode": result.returncode,
                  "stdout": result.stdout.decode("utf-8-sig"), "stderr": result.stderr.decode("utf-8-sig")}
        assert result.returncode == 2 and json.loads(native["stderr"])["error"]["code"] == "FIT_INVENTORY_QUANTITY"
    assert imported["fit"] is None and imported["issues"] == [{
        "code": "EFT_QUANTITY", "message": "Quantity must be 1..1000000.", "line": 37, "fieldPath": None}]
    assert case["eft"].splitlines()[36] == "Oxygen Isotopes x1686718"
    return {"case": CASE, "generator": generator, "import": imported, "nativeCargoAdmissionProbe": native,
            "eftSha256": hashlib.sha256(case["eft"].encode("utf-8")).hexdigest(), "referenceCertified": False}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--legacy-raw", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=Path("D:/AI/GPT6/N号引擎-维护-0.201-r45"))
    parser.add_argument("--legacy-data", type=Path)
    args = parser.parse_args()
    args.legacy_root = args.legacy_root.resolve()
    args.legacy_data = args.legacy_data or args.legacy_root / "artifacts/sde-mutation-index-002"
    case = read(ROOT / f"cases/fits/{CASE}.json")
    for source in ("pyfa", "legacy"):
        assert not (ROOT / f"cases/ref/{source}/{CASE}.json").exists(), "Do not certify an altered projection"
    pyfa = pyfa_projection(args, case)
    receipts = {"pyfa": pyfa, "legacy": legacy_projection(args, case, pyfa["cargo"])}
    for source, receipt in receipts.items():
        path = RECEIPTS / f"{CASE}-{source}.json"
        if args.capture:
            path.parent.mkdir(parents=True, exist_ok=True)
            with path.open("w", encoding="utf-8", newline="\n") as stream:
                stream.write(json.dumps(receipt, ensure_ascii=False, allow_nan=False, indent=2) + "\n")
        else:
            assert read(path) == receipt, path
    print("Komodo: owner binding works; Dragonfly 9->6 remains rejected; all twelve cargo stacks are exact.")
    print("Frozen legacy: unchanged Oxygen Isotopes x1686718 exceeds EFT_QUANTITY maximum 1000000.")


if __name__ == "__main__":
    main()
