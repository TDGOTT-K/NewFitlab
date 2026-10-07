"""Mechanical plan/identity generation and native SDK lock creation for T160 only."""
import argparse
import json
import subprocess
import sys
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
        identity = json.loads((ROOT / ".tools/T160/identity-round1.json").read_bytes())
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
        return subprocess.call([args.argument, "restore", "docs/requests/T160/Capture.csproj",
                                "--force-evaluate", "-p:RestoreLockedMode=false", "-m:1", "-nr:false"],
                               cwd=ROOT)
    if args.action == "identity":
        save(ROOT / args.argument, reference_bundle.identity(ROOT, "docs/requests/T160/capture-plan.json"))
        return 0
    import xml.etree.ElementTree as xml
    project = "docs/requests/T160/Capture.csproj"
    tree = xml.parse(ROOT / project)
    auxiliary = []
    for item in tree.findall(".//Compile"):
        if "Link" in item.attrib:
            auxiliary.append((ROOT / project).parent.joinpath(item.attrib["Include"])
                             .resolve().relative_to(ROOT).as_posix())
    assert len(auxiliary) == 18
    def files(names):
        return [{"path": name, "kind": "file"} for name in sorted(names)]
    capture = [project, "docs/requests/T160/Program.cs"]
    capture += [p.relative_to(ROOT).as_posix() for p in
                (ROOT / "tests/NEngine.Integration.Tests/NativeFitting/ReloadReference/Capture").glob("*.cs")]
    capture += ["docs/requests/T160/bin/Release/net10.0/" + name for name in
                ("Capture.deps.json", "Capture.runtimeconfig.json", "xunit.v3.assert.dll")]
    production = []
    for name in ("Admission", "Kernel", "Dogma", "Rules.Eve", "Analyzers"):
        directory = ROOT / "src" / ("NEngine." + name)
        production += [p.relative_to(ROOT).as_posix() for p in directory.rglob("*")
                       if p.is_file() and not {"bin", "obj"}.intersection(p.relative_to(directory).parts)
                       and p.suffix in (".cs", ".csproj")]
    lock = ["global.json", "Directory.Build.props", "Directory.Build.targets", ".editorconfig",
            "docs/requests/T160/packages.lock.json", "build/BannedSymbols.Common.txt",
            "build/BannedSymbols.HotPath.txt"]
    lock += [p.relative_to(ROOT).as_posix() for p in (ROOT / "src").glob("NEngine.*/packages.lock.json")
             if p.parent.name in ("NEngine.Admission", "NEngine.Kernel", "NEngine.Dogma",
                                  "NEngine.Rules.Eve", "NEngine.Analyzers")]
    runtime = {}
    output = "docs/requests/T160/bin/Release/net10.0/"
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
        "capture": files(capture + production), "auxiliary": files(auxiliary), "oracle": files(oracle),
        "input": [{"path": "tests/fixtures/eve-static-data", "kind": "tree"}] + files([
            "tests/NEngine.Integration.Tests/Dogma/Fixtures/native-graphs.json",
            "tests/NEngine.Integration.Tests/Dogma/Fixtures/rifter-example-skills.request.json",
            "tests/NEngine.Integration.Tests/Dogma/Fixtures/caracal-heavy-example-skills.request.json"]),
        "schema": files(["docs/requests/T160/observation-schema.json"]), "lock": files(lock)},
        "runtime": runtime}
    save(ROOT / args.argument, plan)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
