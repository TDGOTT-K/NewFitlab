"""Mechanical plan/identity generation and native SDK lock creation for T168 only."""
import argparse
import json
import subprocess
import sys
import os
from pathlib import Path


ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "scripts"))
from workboard import reference_bundle


def save(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(value, stream, ensure_ascii=False, indent=2)
        stream.write("\n")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("action", choices=("lock", "plan", "identity", "preserve"))
    parser.add_argument("argument")
    args = parser.parse_args()
    if args.action == "preserve":
        import hashlib
        identity = json.loads((ROOT / ".tools/T168/identity-round1.json").read_bytes())
        destination = ROOT / args.argument
        assert not destination.exists()
        destination.mkdir(parents=True)
        for group in ("inputs", "runtime"):
            for entry in identity[group]:
                data = (ROOT / entry["path"]).read_bytes()
                assert hashlib.sha256(data).hexdigest() == entry["sha256"]
                reference_bundle._write(destination, group + "/" + entry["path"], data)
        save(destination / "failed-identity.json", identity)
        return 0
    if args.action == "lock":
        return subprocess.call([args.argument, "restore", "docs/requests/T168/Capture.csproj",
                                "--force-evaluate", "--no-dependencies", "-p:RestoreLockedMode=false",
                                "-m:1", "-nr:false"],
                               cwd=ROOT)
    if args.action == "identity":
        save(ROOT / args.argument, reference_bundle.identity(ROOT, "docs/requests/T168/capture-plan.json"))
        return 0
    import xml.etree.ElementTree as xml
    project = "docs/requests/T168/Capture.csproj"
    tree = xml.parse(ROOT / project)
    auxiliary = []
    for item in tree.findall(".//Compile"):
        if "Link" in item.attrib:
            auxiliary.append((ROOT / project).parent.joinpath(item.attrib["Include"])
                             .resolve().relative_to(ROOT).as_posix())
    assert len(auxiliary) == 18
    def files(names):
        return [{"path": name, "kind": "file"} for name in sorted(names)]
    capture = [project, "docs/requests/T168/Program.cs", "docs/requests/T168/capture_tools.py",
               "docs/requests/T168/compile-closure.json", "docs/requests/T168/dependency-pins.json",
               "docs/requests/T168/review_inputs.py", "tools/reference_bundle.py",
               "scripts/workboard/reference_bundle.py", "docs/requests/T900/reference-bundle-contract.md",
               "docs/requests/T900/mixed-weapon-tail-reference.md"]
    capture += [p.relative_to(ROOT).as_posix() for p in
                (ROOT / "tests/NEngine.Integration.Tests/NativeFitting/MixedTailReference/Capture").glob("*.cs")]
    capture += ["docs/requests/T168/bin/Release/net10.0/" + name for name in
                ("Capture.deps.json", "Capture.runtimeconfig.json", "xunit.v3.assert.dll")]
    production = []
    closures = []
    sdk = Path(os.environ["NENGINE_DOTNET_ROOT"]) / "dotnet.exe"
    projects = [project] + ["src/NEngine." + name + "/NEngine." + name + ".csproj"
                            for name in ("Admission", "Kernel", "Dogma", "Rules.Eve", "Analyzers")]
    for member in projects:
        command = [str(sdk), "msbuild", member, "-p:Configuration=Release", "-nologo", "-nr:false",
                   "-getItem:Compile,ProjectReference,PackageReference",
                   "-getProperty:MSBuildAllProjects,ProjectAssetsFile,TargetFramework,NETCoreSdkVersion"]
        result = json.loads(subprocess.check_output(command, cwd=ROOT))
        closures.append({"project": member, "command": command, "evaluation": result})
        for item in result["Items"]["Compile"]:
            path = Path(item["FullPath"]).resolve().relative_to(ROOT).as_posix()
            if path not in auxiliary:
                production.append(path)
        directory = (ROOT / member).parent
        framework = result["Properties"]["TargetFramework"]
        production += [p.relative_to(ROOT).as_posix() for p in
                       (directory / "obj" / "Release" / framework).glob("*.cs")]
        production += [p.relative_to(ROOT).as_posix() for p in (directory / "obj").glob("*.nuget.g.*")]
        production += [p.relative_to(ROOT).as_posix() for p in (directory / "obj").glob("project.assets.json")]
        imports = result["Properties"]["MSBuildAllProjects"].split(";")
        for item in imports:
            path = Path(item)
            if path.is_file() and ROOT in path.resolve().parents:
                production.append(path.resolve().relative_to(ROOT).as_posix())
    save(ROOT / "docs/requests/T168/compile-closure.json", closures)
    for name in ("Admission", "Kernel", "Dogma", "Rules.Eve", "Analyzers"):
        directory = ROOT / "src" / ("NEngine." + name)
        production += [p.relative_to(ROOT).as_posix() for p in directory.rglob("*")
                       if p.is_file() and not {"bin", "obj"}.intersection(p.relative_to(directory).parts)
                       and p.suffix in (".cs", ".csproj")]
        production += [p.relative_to(ROOT).as_posix() for p in (directory / "obj/Release/net10.0").glob("*.cs")]
    capture += [p.relative_to(ROOT).as_posix() for p in
                (ROOT / "docs/requests/T168/obj/Release/net10.0").glob("*.cs")]
    lock = ["global.json", "Directory.Build.props", "Directory.Build.targets", ".editorconfig",
            "docs/requests/T168/packages.lock.json", "build/BannedSymbols.Common.txt",
            "build/BannedSymbols.HotPath.txt", "NuGet.Config"]
    lock += [p.relative_to(ROOT).as_posix() for p in (ROOT / "src").glob("NEngine.*/packages.lock.json")
             if p.parent.name in ("NEngine.Admission", "NEngine.Kernel", "NEngine.Dogma",
                                  "NEngine.Rules.Eve", "NEngine.Analyzers")]
    runtime = {}
    output = "docs/requests/T168/bin/Release/net10.0/"
    for slot, name in (("capture", "Capture"), ("loaded-oracle", "NEngine.Core"),
                       ("admission", "NEngine.Admission"), ("kernel", "NEngine.Kernel"),
                       ("dogma", "NEngine.Dogma"), ("rules-eve", "NEngine.Rules.Eve")):
        for extension in ("dll", "pdb"):
            runtime[slot + "." + extension] = output + name + "." + extension
    for extension in ("dll", "pdb"):
        runtime["raw-oracle." + extension] = "oracle/raw/bin/NEngine.Core." + extension
    # Full raw source/output seal, excluding its transient build obj/bin directories.
    oracle = [p.relative_to(ROOT).as_posix() for p in (ROOT / "oracle/raw").rglob("*")
              if p.is_file() and "obj" not in p.relative_to(ROOT / "oracle/raw").parts
              and not ("src" in p.relative_to(ROOT / "oracle/raw").parts
                       and "bin" in p.relative_to(ROOT / "oracle/raw").parts)]
    plan = {"format": 1, "dependencies": {
        "capture": files(set(capture + production) - set(auxiliary) - set(lock)),
        "auxiliary": files(auxiliary), "oracle": files(oracle),
        "input": [{"path": "tests/fixtures/eve-static-data", "kind": "tree"},
                  {"path": "docs/requests/T168/inputs", "kind": "tree"}] + files([
            "tests/NEngine.Integration.Tests/Dogma/Fixtures/native-graphs.json",
            "tests/NEngine.Integration.Tests/Dogma/Fixtures/rifter-example-skills.request.json",
            "tests/NEngine.Integration.Tests/Dogma/Fixtures/caracal-heavy-example-skills.request.json"]),
        "schema": files(["docs/requests/T168/observation-schema.json"]), "lock": files(lock)},
        "runtime": runtime}
    save(ROOT / args.argument, plan)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
