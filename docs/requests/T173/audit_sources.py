"""Machine-only checks of the complete fixed bundle, T113 files, and actual launch pins."""
import hashlib
import json
from pathlib import Path


ROOT = Path(__file__).resolve().parents[3]


def digest(path):
    state = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            state.update(block)
    return state.hexdigest()


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def verify(path, entry):
    assert path.stat().st_size == entry["bytes"], str(path)
    assert digest(path) == entry["sha256"], str(path)


def main():
    bundle = ROOT / "tests/NEngine.Integration.Tests/NativeFitting/MixedTailReference/Approved/.bundle"
    manifest = bundle / "manifest.json"
    assert digest(manifest) == "f66b3e8d1ad5844e4688b5540a33fc72d93e499d7e01bce031e0f96a23a29786"
    members = load(manifest)["files"]
    for entry in members:
        verify(bundle / entry["stored"], entry)
    publication = load(bundle / "publication.json")
    approval = load(bundle / "approval.json")
    assert approval == publication["approval"]
    assert approval["author"] == "coordinator" and approval["manifest_sha256"] == digest(manifest)
    verify(bundle / "approval.json", publication["approval_file"])
    expected = {entry["stored"] for entry in members} | {"manifest.json", "publication.json", "approval.json"}
    assert expected == {p.relative_to(bundle).as_posix() for p in bundle.rglob("*") if p.is_file()}
    fixture = ROOT / "tests/fixtures/eve-static-data"
    original = load(fixture / "manifest.json")["files"]
    for entry in original:
        verify(fixture / "files" / entry["path"], entry)
    task = next(t for t in load(ROOT / "docs/plan/tasks.json")["tasks"] if t["id"] == "T173")
    request = load(ROOT.parents[1] / ".git/workboard-runs/T173-1/request.json")
    assert request["task"] == "T173" and request["claim"]["owner"] == "worker-T173"
    supplemental = [
        "doc/客户沟通与需求澄清规范.md", "docs/START.md", "global.json",
        "tests/NEngine.Integration.Tests/NativeFitting/EmptyDroneResourceQualification/EmptyDroneSessionTests.cs",
        "tests/NEngine.Integration.Tests/NativeFitting/EmptyDroneResourceQualification/EmptyDroneObservation.cs",
        "tests/NEngine.Integration.Tests/NativeFitting/OrdinaryQualification/QualificationFixture.cs",
        "tests/NEngine.Integration.Tests/NativeFitting/WeaponTailQualification/WeaponTailFixture.cs",
        "tests/NEngine.Integration.Tests/NativeFitting/MissileFlightQualification/MissileFlightFixture.cs",
        "tests/NEngine.Integration.Tests/NativeFitting/FinalWeaponQualification/FinalWeaponFixture.cs",
        "tests/NEngine.Integration.Tests/Host/Static/Ordinary/Groups/GroupHostAssertions.cs",
        "tests/NEngine.Integration.Tests/Host/Static/Ordinary/Output/OutputModelAssertions.cs",
        "tests/NEngine.Integration.Tests/Host/Static/Ordinary/Output/OutputSchema.cs",
        "tests/NEngine.Integration.Tests/Host/Static/Ordinary/Output/OutputPipeline.cs",
        "tests/NEngine.Integration.Tests/Host/Static/Ordinary/Output/OutputReferenceTests.cs",
        "tests/NEngine.Integration.Tests/Host/Static/Files/Ordinary/OrdinaryFileChecks.cs",
        "tests/NEngine.Integration.Tests/Host/Static/Files/Ordinary/OrdinaryFilesTests.cs",
        "tests/NEngine.Integration.Tests/Cli/Ordinary/EveOrdinaryStaticCliTests.cs",
        "docs/requests/T172/audit_sources.py",
        "tests/NEngine.Integration.Tests/Host/Static/Ordinary/Output/OutputNumericTests.cs",
        "tests/NEngine.Integration.Tests/Host/Static/Ordinary/Output/OutputOwnershipTests.cs",
        "src/NEngine.Admission/NativeFitting/Graph/EveNativeQuery.cs",
        "src/NEngine.Admission/NativeFitting/Qualification/EmptyDroneResources/"
        "EveOrdinaryEmptyDroneResourceConsumption.cs",
    ]
    paths = sorted(set(task["read"] + [task["card"]]))
    result = {
        "acceptance_evidence": False,
        "approved_bundle_manifest_sha256": digest(manifest), "approved_members_verified": len(expected),
        "original_fixture_files_verified": len(original), "dependency_pins": request["dependency_pins"],
        "card_read_paths": paths, "card_read_bytes": sum((ROOT / p).stat().st_size for p in paths),
        "bounded_supplement_paths": supplemental,
        "supplement_reason": "Same-family original test assertions, cold-source and output/CLI helper contracts",
        "supplement_bytes": sum((ROOT / p).stat().st_size for p in supplemental),
    }
    target = ROOT / "artifacts/T173/source-audit.json"
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({k: v for k, v in result.items() if k not in (
        "dependency_pins", "card_read_paths", "bounded_supplement_paths", "supplement_reason")}))


if __name__ == "__main__":
    main()
