"""#328: recapture seven unchanged recorded EFTs and verify actual Pyfa cargo projections.

Run with the pinned Python 3.9 environment after pyfa/setup.ps1. --capture writes references
and projection receipts; otherwise reproduce and verify them without rewriting answers.
Optional lock times are outside this cargo batch (Impel has the known #122 cloak disagreement).
"""
import argparse
import hashlib
import importlib.util
import json
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile

from pyfa_source_audit import PYFA_SHA, verify
import komodo_fighters

ROOT = Path(__file__).resolve().parents[2]
CASES = ("kb-12753", "kb-20187", "kb-23773", "kb-34328", "kb-42126", "kb-42241", "kb-45649")
FIGHTERS = komodo_fighters.FIGHTERS


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def reference_hash(path):
    # Git normalizes line endings; fingerprint the complete generated JSON value across platforms.
    canonical = json.dumps(read(path), sort_keys=True, separators=(",", ":"), ensure_ascii=False, allow_nan=False)
    return hashlib.sha256(canonical.encode("utf-8")).hexdigest()


def collector():
    directory = ROOT / "tools/capture/pyfa"
    sys.path.insert(0, str(directory))
    spec = importlib.util.spec_from_file_location("cargo_collector", directory / "capture.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def projection(case, capture, sde):
    import eos.db

    if case["id"] == "kb-45649":
        assert case["eft"].split("\n\n")[-2].splitlines() == [f"{name} x{count}" for name, count in FIGHTERS]
    # These recorded EFTs end in one mixed cargo block, separate from Komodo's fighter bay.
    # Resolve its original names independently of the collector's cargo classifier.
    expected = []
    for line in case["eft"].split("\n\n")[-1].splitlines():
        match = re.fullmatch(r"(.+) x(\d+)", line)
        assert match is not None, (case["id"], line)
        item = eos.db.getItem(match[1], useCache=False)
        assert item is not None, match[1]
        expected.append({"typeId": item.ID, "name": item.name, "quantity": int(match[2])})
    gap = {}
    if case["id"] == komodo_fighters.CASE:
        fit, paths, input_types, requested, _ = komodo_fighters.recorded_fit(case, capture, sde)
        rejected, final = komodo_fighters.quantity_rejection(
            case, capture, sde, fit, paths, input_types, requested)
        gap = {"blocker": {"type": rejected["type"], "message": rejected["message"],
                           "stage": "parse_fit/finish_fit"},
               "ownerBoundProjection": final, "referenceCertified": False}
    else:
        fit, paths, _ = capture.parse_fit(case, sde)
    actual = [{"typeId": stack.item.ID, "name": stack.item.name, "quantity": stack.amount}
              for stack in fit.cargo]
    assert actual == expected, case["id"]
    assert not fit.drones and not fit.boosters and not fit.implants, case["id"]
    fighters = [{"typeId": f.item.ID, "name": f.item.name, "quantity": f.amount} for f in fit.fighters]
    # A capped Komodo projection is diagnostic evidence only, never a certified fitting reference.
    assert [(f["name"], f["quantity"]) for f in fighters] == (
        [(name, 6) for name, _ in FIGHTERS] if case["id"] == "kb-45649" else []), case["id"]
    result = {
        "case": case["id"],
        "eftSha256": hashlib.sha256(case["eft"].encode("utf-8")).hexdigest(),
        "cargo": actual,
        "fighters": fighters,
        "recordedFighters": [{"name": name, "quantity": count} for name, count in FIGHTERS]
        if case["id"] == "kb-45649" else [],
        "fittedPaths": sorted(paths),
        **gap,
    }
    return fit, paths, result


def reproduce_legacy(args):
    # Re-run the unchanged collector with verified cached raw answers and this batch's exact flags.
    # Its cache checks source.eft, the full evaluated request, commit, SDE and frozen Core DLL hash.
    with tempfile.TemporaryDirectory(prefix="cargo-legacy-") as directory:
        output = Path(directory) / "refs"
        command = [sys.executable, str(ROOT / "tools/capture/legacy/capture.py"),
                   "--reuse-capture", str(args.legacy_raw), "--cli", str(args.legacy_cli),
                   "--output", str(output), "--holds", "--case", "kb-23773", "--case", "kb-42126"]
        subprocess.run(command, cwd=ROOT, check=True)
        return {case: read(output / f"{case}.json") for case in ("kb-23773", "kb-42126")}


def legacy_receipt(args, case_id, projection, reproduced):
    raw = args.legacy_raw / case_id
    imported = read(raw / "sde-eft-import.json")
    generator = read(args.legacy_raw / "capture.json")["generator"]
    assert generator["version"] == "53ac75391ce1673a2fb591e676a351d10ef51c26"
    assert generator["sourceSha256"] == read(ROOT / "data/source-lock.json")["sha256"]
    assert (raw / "source.eft").read_text(encoding="utf-8-sig") == read(
        ROOT / f"cases/fits/{case_id}.json")["eft"]
    receipt = {"case": case_id, "generator": generator, "eftSha256": projection["eftSha256"],
               "import": imported}
    if case_id in ("kb-23773", "kb-42126"):
        fit = read(raw / "fit-all5.json")
        actual = fit["inventory"]["cargo"]
        assert actual == imported["fit"]["inventory"]["cargo"], case_id
        assert [(c["typeId"], c["quantity"]) for c in actual] == [
            (c["typeId"], c["quantity"]) for c in projection["cargo"]], case_id
        assert not fit["drones"] and not fit["boosters"] and not fit["implants"], case_id
        source = args.legacy_output / f"{case_id}.json"
        target = ROOT / f"cases/ref/legacy/{case_id}.json"
        assert read(source)["generator"] == generator
        assert read(source) == reproduced[case_id], "Legacy output differs from cargo-preserving raw replay"
        if args.capture:
            shutil.copyfile(source, target)
        assert read(source) == read(target), case_id
        receipt["evaluatedCargo"] = actual
        receipt["validity"] = read(raw / "sde-fit.json")["validity"]
        receipt["referenceCanonicalSha256"] = reference_hash(target)
    elif case_id in ("kb-12753", "kb-20187", "kb-34328"):
        assert len(imported["fit"]["drones"]) == {
            "kb-12753": 3, "kb-20187": 32, "kb-34328": 15}[case_id]
        receipt["blocker"] = "Frozen importer projects recorded cargo drones into the dedicated drone bay"
    else:
        assert imported["fit"] is None
        assert {issue["code"] for issue in imported["issues"]} == {
            "FIT_INVENTORY_CRYSTAL" if case_id == "kb-42241" else "EFT_QUANTITY"}
        receipt["blocker"] = imported["issues"]
    if "blocker" in receipt:
        assert not (ROOT / f"cases/ref/legacy/{case_id}.json").exists(), case_id
    return receipt


def retain(path, value, write):
    if write:
        path.parent.mkdir(parents=True, exist_ok=True)
        with path.open("w", encoding="utf-8", newline="\n") as stream:
            stream.write(json.dumps(value, ensure_ascii=False, indent=2) + "\n")
    else:
        assert read(path) == value, path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--legacy-raw", type=Path, help="Raw seven-case frozen capture, without cargo/warp flags")
    parser.add_argument("--legacy-output", type=Path, help="Output from that same frozen collector run")
    parser.add_argument("--legacy-cli", type=Path, help="Original frozen CLI build for fingerprint-checked replay")
    args = parser.parse_args()
    verify(args.pyfa)
    if args.capture:
        command = [sys.executable, str(ROOT / "tools/capture/pyfa/capture.py"),
                   "--pyfa", str(args.pyfa), "--sde", str(args.sde),
                   "--warp-speed", "--cargo-capacity", "--holds"]
        for case in CASES:
            if case == komodo_fighters.CASE:
                continue  # Reproduce its precise production-parser rejection in the diagnostic audit below.
            command.extend(("--case", case))
        subprocess.run(command, cwd=ROOT, check=True)
    capture = collector()
    version = capture.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    from eos.gamedata import AttributeInfo

    ids = {a.name: a.ID for a in eos.db.get_gamedata_session().query(AttributeInfo).all()}
    definitions = capture.holds.definitions(args.sde)
    receipts = ROOT / "cases/ref/pyfa/cargo-projection"
    if args.capture:
        receipts.mkdir(parents=True, exist_ok=True)
    reproduced = {}
    if args.legacy_raw:
        assert args.legacy_cli is not None and args.legacy_output is not None
        reproduced = reproduce_legacy(args)
    for case_id in CASES:
        case = read(ROOT / f"cases/fits/{case_id}.json")
        fit, paths, receipt = projection(case, capture, args.sde)
        receipt["generator"] = {"tool": "pyfa", "version": version, "data": "3503375"}
        receipt["pyfaArchiveSha256"] = PYFA_SHA
        receipt["sdeSha256"] = read(ROOT / "data/source-lock.json")["sha256"]
        if case_id == "kb-12753":
            receipt["knownIncorrectOptionalLockTimes"] = capture.locking.lock_times(fit)
            receipt["lockTimeLimitation"] = "#122: separate Pyfa cloak penalty group; not standard answers"
        reference_path = ROOT / f"cases/ref/pyfa/{case_id}.json"
        if case_id == "kb-45649":
            assert not reference_path.exists(), case_id
            assert receipt["referenceCertified"] is False
        else:
            reference = read(reference_path)
            assert not reference.get("dataMismatch"), case_id
            items = {p: capture.export_attrs(e.itemModifiedAttributes, ids) for p, e in paths.items()}
            items["char"] = {}
            for p, entity in paths.items():
                if getattr(entity, "charge", None) is not None and p.startswith(("low:", "med:", "high:")):
                    items[p + "/charge"] = capture.export_attrs(entity.chargeModifiedAttributes, ids)
            assert items == reference["items"], case_id
            stats = capture.stats(fit)
            stats["warp.speed_au_s"] = float(fit.warpSpeed)
            stats["cargo.capacity_m3"] = float(fit.ship.getModifiedItemAttr("capacity"))
            stats.update(capture.holds.pyfa_stats(fit, definitions))
            repair, excluded = capture.repair_stats(fit)
            stats.update(repair)
            excluded.update(capture.total_exclusions(fit, {}))
            for name in excluded:
                stats.pop(name, None)
            assert excluded == reference.get("comparisonExclusions", {}), case_id
            assert stats == reference["stats"], case_id
            receipt["referenceCanonicalSha256"] = reference_hash(reference_path)
        path = receipts / f"{case_id}.json"
        retain(path, receipt, args.capture)
        if args.legacy_raw:
            assert args.legacy_output is not None
            legacy = legacy_receipt(args, case_id, receipt, reproduced)
            retain(ROOT / f"cases/ref/legacy/cargo-projection/{case_id}.json", legacy, args.capture)
        print(f"Verified {case_id}: cargo stacks={len(receipt['cargo'])}, fighters={len(receipt['fighters'])}")
        if case_id == komodo_fighters.CASE:
            print(f"Uncertified Komodo reference gap: {receipt['blocker']['message']}")


if __name__ == "__main__":
    main()
