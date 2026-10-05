"""Declared tool/framework closure and actual native host selection; no resolution overrides."""
import hashlib
from pathlib import Path
import re
import subprocess


KINDS = ("runtime", "native", "resources", "runtimeTargets")


def declared(entry, read, *, include_entry=True):
    """Retain declared assets plus SDK's flattened deployment paths, without claiming execution."""
    entry = Path(entry).resolve()
    directory = entry.parent
    deps = entry.with_suffix(".deps.json")
    config = entry.with_suffix(".runtimeconfig.json")
    paths = {entry, deps} if include_entry else {deps}
    if config.is_file():
        paths.add(config)
    assets = []
    manifest = read(deps)
    for target, libraries in manifest["targets"].items():
        for library, data in libraries.items():
            for kind in KINDS:
                for name, metadata in data.get(kind, {}).items():
                    direct = (directory / name).resolve()
                    flattened = (directory / metadata.get("locale", "") / Path(name).name).resolve()
                    assert direct.is_relative_to(directory) and flattened.is_relative_to(directory)
                    deployed = {path for path in (direct, flattened) if path.is_file()}
                    assert deployed, "Declared tool/runtime asset missing: " + name
                    paths.update(deployed)
                    assets.append({"target": target, "library": library, "kind": kind, "asset": name,
                                   "metadata": metadata, "deployment_paths": sorted(map(str, deployed))})
    for path in list(paths):
        if path.suffix in (".dll", ".exe") and path.with_suffix(".pdb").is_file():
            paths.add(path.with_suffix(".pdb"))
    assert all(path.is_file() for path in paths), "Declared tool/runtime entry missing"
    return paths, {"entry": str(entry) if include_entry else None, "deps": str(deps),
                   "runtime_target": manifest["runtimeTarget"],
                   "assets": assets}


def trace_environment(environment, target):
    assert not target.exists(), "Native host trace must not be overwritten"
    return {**environment, "DOTNET_HOST_TRACE": "1", "DOTNET_HOST_TRACE_VERBOSITY": "4",
            "DOTNET_HOST_TRACEFILE": str(target.resolve())}


def selection(text, dotnet_root):
    """Only native host chosen-FX/fxr/CoreCLR records establish selection; configs are declarations."""
    frameworks = {str(Path(p).resolve()) for p in re.findall(r"Chose FX version \[([^\]]+)\]", text)}
    fxrs = {str(Path(p).resolve()) for p in re.findall(
        r"(?:Resolved fxr|Invoking fx resolver) \[([^\]]+)\]", text)}
    coreclrs = {str(Path(p).resolve()) for p in re.findall(r"CoreCLR path = '([^']+)'", text)}
    assert len(frameworks) == len(fxrs) == len(coreclrs) == 1, "Missing/ambiguous native host selection"
    framework = Path(next(iter(frameworks)))
    fxr = Path(next(iter(fxrs)))
    coreclr = Path(next(iter(coreclrs)))
    assert framework.parent == dotnet_root / "shared/Microsoft.NETCore.App"
    assert fxr.is_relative_to(dotnet_root / "host/fxr") and fxr.name == "hostfxr.dll"
    assert coreclr == framework / "coreclr.dll"
    assert framework.is_dir() and fxr.is_file() and coreclr.is_file()
    return {"framework": str(framework), "framework_version": framework.name,
            "hostfxr": str(fxr), "coreclr": str(coreclr), "dotnet_root": str(dotnet_root)}


def probe_output(generated, label, stdout, stderr):
    """Native help is localized; preserve exact streams without assuming an encoding."""
    streams = {}
    for name, data in (("stdout", stdout), ("stderr", stderr)):
        if data is None:
            streams[name] = {"available": False, "path": None, "bytes": None, "sha256": None}
            continue
        assert isinstance(data, bytes), "Native probe requires original binary output"
        path = generated / (label + "." + name + ".bin")
        assert not path.exists(), "Native probe output must not be overwritten"
        path.write_bytes(data)
        streams[name] = {"available": True, "path": str(path), "bytes": len(data),
                         "sha256": hashlib.sha256(data).hexdigest()}
    log = generated / (label + ".log")
    assert not log.exists(), "Native probe log must not be overwritten"
    log.write_bytes(b"".join(data for data in (stdout, stderr) if data is not None))
    return {"streams": streams, "log_encoding": None, "log_stream_order": ["stdout", "stderr"],
            "log_complete": all(stream["available"] for stream in streams.values())}


def probe(argv, generated, label, environment, dotnet_root, save):
    trace = generated / (label + "-host.log")
    try:
        result = subprocess.run(argv, cwd=generated.parents[4], env=trace_environment(environment, trace),
                                capture_output=True, timeout=30)
    except subprocess.TimeoutExpired as error:
        output = probe_output(generated, label, error.stdout, error.stderr)
        save(generated / (label + ".json"), {"argv": argv, "exit_code": None, "timed_out": True,
            **output, "acceptance_evidence": False, "compile_executed": False})
        raise
    output = probe_output(generated, label, result.stdout, result.stderr)
    save(generated / (label + ".json"), {"argv": argv, "exit_code": result.returncode,
        "timed_out": False, **output, "acceptance_evidence": False, "compile_executed": False})
    assert output["log_complete"], "Native probe completed without captured stdout/stderr"
    assert result.returncode == 0, "Native host selection probe failed: " + label
    return {"argv": argv, "trace": str(trace),
            "selection": selection(trace.read_text(encoding="utf-8-sig"), dotnet_root)}


def prepare(sdk, host, compilers, tasks, query_argv, generated, environment, read, save):
    """Run only property queries and compiler help, then retain closure before any build."""
    dotnet_root = sdk.resolve().parent
    probes = [probe(query_argv, generated, "native-cli", environment, dotnet_root, save)]
    apphost = host / "MSBuild.exe"
    probes.append(probe([str(apphost), *query_argv[2:]], generated, "native-msbuild",
                        environment, dotnet_root, save))
    for index, compiler in enumerate(sorted(compilers)):
        executable = compiler.with_suffix(".exe")
        assert executable.is_file(), "Native Windows compiler apphost missing"
        probes.append(probe([str(executable), "/help"], generated, "native-csc-" + str(index),
                            environment, dotnet_root, save))
    chosen = probes[0]["selection"]
    assert all(p["selection"] == chosen for p in probes), "Tool native host/framework selections differ"
    framework = Path(chosen["framework"])
    entries = {host / "dotnet.dll", host / "MSBuild.dll", *compilers, *tasks}
    paths = {sdk.resolve(), apphost, Path(chosen["hostfxr"])}
    closures = []
    for entry in sorted(entries):
        members, closure = declared(entry, read)
        paths.update(members)
        closures.append(closure)
    members, closure = framework_members(framework, read)
    paths.update(members)
    closures.append(closure)
    for compiler in compilers:
        paths.add(compiler.with_suffix(".exe"))
    return paths, {"native_probes": probes, "native_selection": chosen, "declared_closures": closures}


def framework_members(directory, read):
    # Framework has no entry DLL; its deps/runtimeconfig declare shipped managed/native assets.
    return declared(directory / "Microsoft.NETCore.App.dll", read, include_entry=False)


def require_retained(closures, retained):
    declared_paths = {path for closure in closures for asset in closure["assets"]
                      for path in asset["deployment_paths"]}
    assert declared_paths <= retained, "Incomplete declared tool/framework closure"


def bind(generated, evidence, calls):
    trace = generated / "native-build-host.log"
    text = trace.read_text(encoding="utf-8-sig")
    actual = selection(text, Path(evidence["native_selection"]["dotnet_root"]))
    assert actual == evidence["native_selection"], "Native build host/framework selection changed"
    starts = re.findall(r"The managed DLL bound to this executable is: '([^']+)'", text)
    assert sum(Path(name).name == "csc.dll" for name in starts) == len(calls), "Missing native Csc host starts"
    retained = {record["actual_path"] for record in evidence["files"]}
    require_retained(evidence["declared_closures"], retained)
    assert all(actual[key] in retained for key in ("hostfxr", "coreclr"))
    return {"native_build_trace": str(trace), "actual_native_selection": actual,
            "native_csc_host_starts": len(calls)}
