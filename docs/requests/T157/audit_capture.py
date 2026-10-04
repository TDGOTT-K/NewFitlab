"""Machine audit of complete formal material. Prints facts; never creates expectations."""
import hashlib
import json
import sys
from pathlib import Path


def sha(data):
    return hashlib.sha256(data).hexdigest()


def load(path):
    return json.loads(path.read_bytes())


def main():
    root = Path(__file__).resolve().parents[3]
    capture = (root / sys.argv[1]).resolve()
    capture.relative_to(root / ".tools/T157-capture")
    ids = ["rifter-original", "caracal-original", "caracal-skill-damage-negative",
           "rifter-tracking-zero", "caracal-explosion-radius-zero"]
    receipt = load(capture / "receipt.json")
    identity = load(capture / "identity.json")
    assert receipt["Cases"] == ids and receipt["OriginalsUnchanged"]
    assert receipt["Identity"] == identity
    assert sha((capture / "source-manifest.json").read_bytes()) == identity["SourceManifestSha256"]
    for category in ("Locks", "CaptureSources", "ProbeSources", "AuxiliarySources"):
        for entry in identity[category]:
            assert sha((root / entry["Path"]).read_bytes()) == entry["Sha256"]
    for entry in identity["OriginalFiles"]:
        data = (capture / "original-files" / entry["path"]).read_bytes()
        assert len(data) == entry["bytes"] and sha(data) == entry["sha256"]
        assert hashlib.sha1(b"blob " + str(len(data)).encode() + b"\0" + data).hexdigest() == entry["gitBlob"]
    assert len(identity["OriginalFiles"]) == 31
    runtime = load(capture / "runtime-identity.json")
    assert runtime["SdkVersion"] == "10.0.401" and len(runtime["Files"]) == 8
    for index, entry in enumerate(runtime["Files"]):
        copy = capture / "runtime" / (str(index) + "-" + Path(entry["Path"]).name)
        assert copy.stat().st_size == entry["Bytes"] and sha(copy.read_bytes()) == entry["Sha256"]
    rows = []
    failures = [None, None, ("EVE_WEAPON_VALUE", "launcher1"),
                ("TURRET_PARAMETERS", "Positive tracking/resolution and nonnegative falloff required."),
                ("MISSILE_APPLICATION_PARAMETERS",
                 "Positive finite explosion radius, velocity and reduction exponent required.")]
    for case, failure in zip(ids, failures):
        directory = capture / case
        observed = load(directory / "observed.json")
        assert observed["PublicAnalyzeExecuted"] and observed["PublicCompileExecuted"]
        assert observed["T113Failure"] is None and observed["T114Failure"] is None and not observed["NoPlan"]
        assert observed["ProjectionFailure"] is None
        assert sha((directory / "input.json").read_bytes()) == observed["InputSha256"]
        admission = load(directory / "admission.json")
        assert admission["T113Admitted"] and admission["T114Admitted"] and not admission["NoPlan"]
        assert len(admission["Data"]["Records"]) == 4656
        assert len(admission["Plan"]["Definitions"]) == 1126
        row = {"case": case, "observed_bytes": (directory / "observed.json").stat().st_size,
               "sha256": sha((directory / "observed.json").read_bytes()),
               "admission_bytes": (directory / "admission.json").stat().st_size,
               "plan_instances": len(admission["Plan"]["Instances"]), "data_records": 4656,
               "definitions": 1126, "observed_fields": list(observed)}
        del admission
        if failure:
            assert observed["Analysis"] is None and observed["Compile"] is None
            assert not observed["CompileSucceeded"]
            expected = dict(zip(("Code", "Message", "Details", "Issues"), (*failure, None, None)))
            assert observed["AnalyzeFailure"] == expected and observed["CompileFailure"] == expected
            row["failure"] = expected
        else:
            assert observed["AnalyzeFailure"] is None and observed["CompileFailure"] is None
            assert observed["CompileSucceeded"]
            compiled = observed["Compile"]
            assert list(compiled) == ["Analysis", "Source", "FitHash", "GraphHash", "ExportGraph", "EvaluateBase"]
            assert len(observed["Analysis"]) == 80 and len(compiled["Analysis"]) == 80
            assert compiled["ExportGraph"]["Graph"] and compiled["EvaluateBase"]
            row.update(analysis_fields=80, compile_fields=list(compiled),
                       graph_items=len(compiled["ExportGraph"]["Graph"]["Items"]),
                       evaluation_roots=len(compiled["EvaluateBase"]))
        assert len(observed["Changes"]) == (0 if failure is None else 1)
        rows.append(row)
    print(json.dumps({"capture": str(capture), "identity_sha256": sha((capture / "identity.json").read_bytes()),
                      "cases": rows}, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
