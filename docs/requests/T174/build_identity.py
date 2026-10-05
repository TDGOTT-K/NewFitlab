"""Evaluate the real two-Link build; retain literal compile/import/package bytes before capture."""
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
PROJECTS = ["docs/requests/T174/Capture.csproj"] + [
    f"src/NEngine.{name}/NEngine.{name}.csproj"
    for name in ("Admission", "Kernel", "Dogma", "Rules.Eve", "Analyzers")]
ROUND = sys.argv[1] if len(sys.argv) == 2 else "round2"
assert re.fullmatch(r"round[1-9][0-9]*", ROUND)
GENERATED = HERE / "generated" / ROUND
HELPERS = ["tests/NEngine.Integration.Tests/EveStaticData/StaticDataFixture.cs",
           "tests/NEngine.Integration.Tests/NativeFitting/Input/InstanceFixture.cs"]


def read(path):
    return json.loads(Path(path).read_bytes())


def save(path, value):
    Path(path).write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def digest(path):
    data = Path(path).read_bytes()
    return {"bytes": len(data), "sha256": hashlib.sha256(data).hexdigest()}


def relative(path):
    return Path(path).resolve().relative_to(ROOT).as_posix()


def command(sdk, *args):
    argv = [str(sdk), "msbuild", *args, "-nologo", "-nr:false", "-p:Configuration=Release"]
    result = subprocess.run(argv, cwd=ROOT, capture_output=True, text=True, encoding="utf-8", check=True)
    return argv, result.stdout


def retain_external(path, inventory):
    path = Path(path).resolve()
    key = str(path)
    if key in inventory:
        return inventory[key]
    info = digest(path)
    target = GENERATED / "external" / info["sha256"] / path.name
    target.parent.mkdir(parents=True, exist_ok=True)
    if target.exists():
        assert target.read_bytes() == path.read_bytes()
    else:
        shutil.copyfile(path, target)
    record = {"actual_path": key, "saved_path": relative(target), **info}
    inventory[key] = record
    return record


def retain_build_asset(path, inventory, role_paths):
    path = Path(path).resolve()
    if str(path) in inventory:
        record = inventory[str(path)]
        assert digest(path) == {k: record[k] for k in ("bytes", "sha256")}
        return record
    if not path.is_relative_to(ROOT):
        return retain_external(path, inventory)
    name = relative(path)
    role_paths["capture"].add(name)
    record = {"actual_path": str(path), "saved_path": name, **digest(path)}
    # Bind actual source/bin references to the already declared runtime copies by original bytes.
    runtime_copy = HERE / "bin/Release/net10.0" / path.name
    if path.suffix == ".dll" and runtime_copy.is_file():
        assert path.read_bytes() == runtime_copy.read_bytes()
        record["same_original_runtime_path"] = relative(runtime_copy)
        record["same_original_runtime_sha256"] = digest(runtime_copy)["sha256"]
    return record


def main():
    assert not GENERATED.exists(), "Existing identity directory must not be overwritten"
    assert read(ROOT / "global.json")["sdk"]["version"] == "10.0.401"
    assert read(HERE / "packages.lock.json") == read(ROOT / "docs/requests/T168/packages.lock.json")
    GENERATED.mkdir()
    receipt = read(ROOT / ".tools/environment/current.json")
    assert receipt["passed"] and receipt["sdk_version"] == "10.0.401"
    sdk = Path(receipt["sdk"])
    assert os.environ["NUGET_PACKAGES"] == str(ROOT / ".tools/nuget-packages")
    assert os.environ["NUGET_HTTP_CACHE_PATH"] == str(ROOT / ".tools/nuget-http")
    shutil.copyfile(ROOT / ".tools/environment/current.json", GENERATED / "prepare.json")
    common = subprocess.check_output(["git", "rev-parse", "--path-format=absolute", "--git-common-dir"],
                                     cwd=ROOT, text=True).strip()
    request = read(Path(common) / "workboard-runs/T174-1/request.json")
    save(GENERATED / "dependency-pins.json", request["dependency_pins"])
    role_paths = {role: set() for role in ("capture", "auxiliary", "oracle", "input", "schema", "lock")}
    external = {}
    evaluations = []
    for index, project in enumerate(PROJECTS):
        argv, output = command(sdk, project, "-target:Compile", "-p:BuildProjectReferences=false",
                               "-getItem:Compile,ProjectReference,PackageReference,ReferencePath,Analyzer",
                               "-getProperty:MSBuildAllProjects,ProjectAssetsFile,TargetFramework,NETCoreSdkVersion")
        evaluation = json.loads(output[output.index("{"):])
        assert evaluation["Properties"]["NETCoreSdkVersion"] == "10.0.401"
        preprocessing = GENERATED / f"preprocess-{index}.xml"
        pp_argv, _ = command(sdk, project, "-preprocess:" + str(preprocessing))
        imports = re.findall(r"^\s*([A-Za-z]:[^\r\n<>]*\.(?:props|targets|csproj))\s*$",
                             preprocessing.read_text(encoding="utf-8-sig"), re.MULTILINE)
        assert len(set(imports)) > 20, "Full actual import list is required"
        imported = []
        for path in sorted(set(imports)):
            source = Path(path)
            if source.is_relative_to(ROOT):
                name = relative(source)
                role_paths["lock" if source.suffix == ".csproj" else "capture"].add(name)
                imported.append({"actual_path": str(source), "path": name, **digest(source)})
            else:
                imported.append(retain_external(source, external))
        role_paths["lock"].add(project)
        role_paths["lock"].add(relative((ROOT / project).parent / "packages.lock.json"))
        for item in evaluation["Items"]["Compile"]:
            source = Path(item["FullPath"])
            assert source.is_file()
            role_paths["auxiliary" if relative(source) in HELPERS else "capture"].add(relative(source))
        assets_path = Path(evaluation["Properties"]["ProjectAssetsFile"])
        role_paths["capture"].add(relative(assets_path))
        for path in assets_path.parent.glob("*.nuget.g.*"):
            role_paths["capture"].add(relative(path))
        assets = read(assets_path)
        # VS declares a fallback folder even though every package below comes from this tree's primary cache.
        assert Path(assets["project"]["restore"]["packagesPath"]).resolve() == ROOT / ".tools/nuget-packages"
        assert Path(next(iter(assets["packageFolders"]))).resolve() == ROOT / ".tools/nuget-packages"
        lock = read((ROOT / project).parent / "packages.lock.json")
        locked_packages = {}
        for framework in lock["dependencies"].values():
            for name, package in framework.items():
                if package["type"] != "Project":
                    locked_packages[name.lower() + "/" + package["resolved"]] = package["contentHash"]
        packages = []
        for key, library in assets["libraries"].items():
            if library["type"] != "package":
                continue
            package_dir = ROOT / ".tools/nuget-packages" / library["path"]
            assert locked_packages[key.lower()] == library["sha512"]
            metadata = read(package_dir / ".nupkg.metadata")
            assert metadata["contentHash"] == library["sha512"]
            for path in [package_dir / ".nupkg.metadata", *package_dir.glob("*.nupkg.sha512")]:
                retain_external(path, external)
            assets_records = []
            # Retain every package member listed by the actual assets, including build/analyzer/runtime/native.
            for name in library["files"]:
                source = package_dir / name
                assets_records.append(retain_external(source, external))
            packages.append({"id_version": key, "contentHash": library["sha512"],
                             "actual_directory": str(package_dir), "members": assets_records})
        references = [retain_build_asset(item["FullPath"], external, role_paths)
                      for item in evaluation["Items"]["ReferencePath"]]
        analyzers = []
        for item in evaluation["Items"]["Analyzer"]:
            source = Path(item["FullPath"])
            record = retain_build_asset(source, external, role_paths)
            if source.with_suffix(".pdb").is_file():
                record["pdb"] = retain_build_asset(source.with_suffix(".pdb"), external, role_paths)
            else:
                record["pdb"] = None
            analyzers.append(record)
        evaluations.append({"project": project, "argv": argv, "evaluation": evaluation,
                            "preprocess_argv": pp_argv, "imports": imported, "packages": packages,
                            "references": references, "analyzers": analyzers})
    assert role_paths["auxiliary"] == set(HELPERS)
    role_paths["auxiliary"].add("tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj")
    role_paths["lock"].add("tests/NEngine.Integration.Tests/packages.lock.json")
    for path in ("global.json", "Directory.Build.props", "Directory.Build.targets", "NuGet.Config",
                 ".editorconfig", "build/BannedSymbols.Common.txt", "build/BannedSymbols.HotPath.txt"):
        for paths in role_paths.values():
            paths.discard(path)
        role_paths["lock"].add(path)
    oracle = read(ROOT / "oracle/raw/ORACLE.json")
    role_paths["oracle"].add("oracle/raw/ORACLE.json")
    for name, expected in {**oracle["source_files"], **oracle["outputs"]}.items():
        path = "oracle/raw/" + name
        assert digest(ROOT / path)["sha256"] == expected
        role_paths["oracle"].add(path)
        role_paths["capture"].discard(path)
    role_paths["capture"].update(["docs/requests/T174/build_identity.py", "tools/reference_bundle.py",
                                  "scripts/workboard/reference_bundle.py",
                                  "docs/requests/T900/reference-bundle-contract.md",
                                  "docs/requests/T900/ordinary-empty-drone-bay-reference.md"])
    role_paths["schema"].add("docs/requests/T174/observation-schema.json")
    role_paths["input"].add("docs/requests/T168/inputs/gun-missile.json")
    prior = "tests/NEngine.Integration.Tests/NativeFitting/MixedTailReference/Approved/.bundle"
    sys.path.insert(0, str(ROOT / "scripts"))
    from workboard.reference_bundle import inspect
    prior_result = inspect(ROOT / prior)
    assert prior_result["manifest_sha256"] == "f66b3e8d1ad5844e4688b5540a33fc72d93e499d7e01bce031e0f96a23a29786"
    save(GENERATED / "prior-inspection.json", prior_result)
    for name in ("manifest.json", "approval.json", "publication.json"):
        role_paths["input"].add(prior + "/" + name)
    original_input = prior + "/inputs/docs/requests/T168/inputs/gun-missile.json"
    assert (ROOT / original_input).read_bytes() == (ROOT / "docs/requests/T168/inputs/gun-missile.json").read_bytes()
    role_paths["input"].add(original_input)
    bin_path = HERE / "bin/Release/net10.0"
    for path in (bin_path / "Capture.deps.json", bin_path / "Capture.runtimeconfig.json"):
        role_paths["capture"].add(relative(path))
    deps = read(bin_path / "Capture.deps.json")
    runtime_assets = []
    native_assets = []
    for target in deps["targets"].values():
        for key, library in target.items():
            if deps["libraries"][key]["type"] != "package":
                continue
            for kind in ("runtime", "native", "runtimeTargets"):
                for name, info in library.get(kind, {}).items():
                    actual = bin_path / Path(name).name
                    assert actual.is_file(), f"Runtime asset not found: {name}"
                    package_source = ROOT / ".tools/nuget-packages" / deps["libraries"][key]["path"] / name
                    assert actual.read_bytes() == package_source.read_bytes()
                    role_paths["capture"].add(relative(actual))
                    runtime_assets.append({"package": key, "kind": kind, "asset": name,
                                           "location": relative(actual), **digest(actual)})
                    if kind == "native" or info.get("assetType") == "native":
                        native_assets.append(name)
    assert not native_assets, "New native asset changes must be reviewed before capture"
    assert [p["package"] for p in runtime_assets] == ["xunit.v3.assert/3.2.2"]
    runtime = {}
    for slot, name in (("capture", "Capture"), ("loaded-oracle", "NEngine.Core"),
                       ("admission", "NEngine.Admission"), ("kernel", "NEngine.Kernel"),
                       ("dogma", "NEngine.Dogma"), ("rules-eve", "NEngine.Rules.Eve")):
        for suffix in (".dll", ".pdb"):
            runtime[slot + suffix] = relative(bin_path / (name + suffix))
            assert (ROOT / runtime[slot + suffix]).is_file()
    for suffix in (".dll", ".pdb"):
        runtime["raw-oracle" + suffix] = "oracle/raw/bin/NEngine.Core" + suffix
    save(HERE / "compile-closure.json", {"format": 1, "sdk": str(sdk), "sdk_identity": digest(sdk),
                                        "projects": evaluations,
                                        "external": list(external.values()), "runtime_assets": runtime_assets,
                                        "native_assets": native_assets})
    role_paths["capture"].add("docs/requests/T174/compile-closure.json")
    role_paths["lock"].discard("docs/requests/T174/Capture.csproj")
    role_paths["capture"].add("docs/requests/T174/Capture.csproj")
    all_paths = [path for paths in role_paths.values() for path in paths]
    assert len(all_paths) == len(set(all_paths)), "One literal path must have exactly one role"
    dependencies = {role: [{"path": path, "kind": "file"} for path in sorted(paths)]
                    for role, paths in role_paths.items()}
    dependencies["capture"].append({"path": relative(GENERATED), "kind": "tree"})
    dependencies["input"].append({"path": "tests/fixtures/eve-static-data", "kind": "tree"})
    dependencies["input"].append({"path": "docs/requests/T174/controls", "kind": "tree"})
    save(HERE / "capture-plan.json", {"format": 1, "dependencies": dependencies, "runtime": runtime})
    print(json.dumps({"projects": len(evaluations), "external_originals": len(external),
                      "literal_inputs": len(all_paths), "runtime_pairs": len(runtime) // 2,
                      "runtime_assets": runtime_assets, "closure": digest(HERE / "compile-closure.json")}, indent=2))


if __name__ == "__main__":
    main()
