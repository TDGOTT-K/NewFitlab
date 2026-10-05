"""Read-only byte/identity checks; emits evidence without copying or recapturing frozen assets."""
import hashlib
import json
from pathlib import Path


ROOT = Path(__file__).resolve().parents[3]
ORIGINAL = Path("D:/AI/Workspaces/NewFitlab")


def digest(path):
    state = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            state.update(block)
    return state.hexdigest()


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def check_file(path, entry):
    assert path.is_file(), str(path)
    assert path.stat().st_size == entry["bytes"], str(path)
    assert digest(path) == entry["sha256"], str(path)


def main():
    index_path = ROOT / "docs/requests/T900/ordinary-empty-drone-resource-preflight/source-sha-index.json"
    index = load(index_path)
    count = 0
    for key in ("all_preflight_files", "linked_receipt_files"):
        for entry in index[key]:
            path = Path(entry["path"])
            check_file(path if path.is_absolute() else ORIGINAL / path, entry)
            count += 1
    for source in index["frozen_source_window_checks"]:
        assert digest(ROOT / source["path"]) == source["declared_full_file_sha256"]
    bundle = ROOT / "tests/NEngine.Integration.Tests/NativeFitting/MixedTailReference/Approved/.bundle"
    assert digest(bundle / "manifest.json") == (
        "f66b3e8d1ad5844e4688b5540a33fc72d93e499d7e01bce031e0f96a23a29786"
    )
    members = load(bundle / "manifest.json")["files"]
    for entry in members:
        check_file(bundle / entry["stored"], entry)
    fixture = ROOT / "tests/fixtures/eve-static-data"
    originals = load(fixture / "manifest.json")["files"]
    for entry in originals:
        check_file(fixture / "files" / entry["path"], entry)
    request = load(ORIGINAL / ".git/workboard-runs/T172-1/request.json")
    assert request["task"] == "T172"
    task = next(t for t in load(ROOT / "docs/plan/tasks.json")["tasks"] if t["id"] == "T172")
    supplemental = [
        "doc/客户沟通与需求澄清规范.md", "docs/START.md",
        "tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj",
        "tests/NEngine.Integration.Tests/NativeFitting/WeaponTailQualification/WeaponTailQualificationTests.cs",
        "tests/NEngine.Integration.Tests/NativeFitting/WeaponTailQualification/WeaponTailFixture.cs",
        "tests/NEngine.Integration.Tests/NativeFitting/WeaponTailQualification/WeaponTailSessionTests.cs",
        "tests/NEngine.Integration.Tests/NativeFitting/MixedTailReference/Capture/MixedTailObservation.cs",
        "src/NEngine.Admission/NativeFitting/Qualification/Groups/EveOrdinaryGroupQualificationPlan.cs",
        "src/NEngine.Admission/NativeFitting/Graph/Explanation/EveNativeQueryExplanation.cs",
        "tests/NEngine.Integration.Tests/NativeFitting/OrdinaryQualification/QualificationFixture.cs",
        "tests/NEngine.Integration.Tests/NativeFitting/QualificationReference/CalibrationCapture.cs",
        "tests/NEngine.Integration.Tests/NativeFitting/WeaponSourceReference/WeaponCapture.cs",
        "global.json",
    ]
    paths = sorted(set(task["read"] + [task["card"]] + supplemental))
    read_bytes = sum((ROOT / p).stat().st_size for p in paths)
    assert read_bytes <= task["read_budget_bytes"], read_bytes
    result = {
        "acceptance_evidence": False, "preflight_original_and_receipt_files": count,
        "preflight_index_sha256": digest(index_path), "approved_bundle_members": len(members),
        "approved_bundle_manifest_sha256": digest(bundle / "manifest.json"),
        "original_fixture_files": len(originals), "dependency_pin_count": len(request["dependency_pins"]),
        "source_reads_bytes_conservative_full_files": read_bytes,
        "source_read_paths": paths,
        "supplemental_reason": "Existing same-family test patterns, public frozen call signature and slot getters",
        "metadata_read_exception": (
            "First shell mistakenly printed the SHA index; output truncated. "
            "No raw admission or whole approved bundle was read into model context. "
            "Subsequent index/fixture/bundle checks are machine-only; original captures unchanged."
        ),
    }
    target = ROOT / "artifacts/T172/source-audit.json"
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({k: v for k, v in result.items() if k not in (
        "source_read_paths", "metadata_read_exception", "supplemental_reason")}, ensure_ascii=False))


if __name__ == "__main__":
    main()
