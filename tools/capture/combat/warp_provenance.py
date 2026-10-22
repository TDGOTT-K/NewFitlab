"""Retain original warp evidence and validate it without rewriting captured answers."""
import gzip
import hashlib
import json
import tarfile


ADAPTER = "tools/capture/legacy-combat/WarpTravelCapture.cs"
COMMIT = "53ac75391ce1673a2fb591e676a351d10ef51c26"
AUDITS = tuple("warp-audit-" + suffix for suffix in
               ("local-endpoint", "cancel", "low-capacitor", "admission", "disruption-entry"))


def require_configs(configs):
    # These five are prerequisites to the existing single counted warp case, not corpus-wide accounting.
    for case_id in AUDITS:
        if sum(config["id"] == case_id for config in configs) != 1:
            raise ValueError(f"WARP_CONFIG: {case_id}")


def digest(value):
    return hashlib.sha256(value).hexdigest()


def fingerprint(value):
    return digest(json.dumps(value, sort_keys=True, separators=(",", ":")).encode())


def event(value):
    result = {key: value[key] for key in ("sequence", "timeUs", "kind", "sourceId", "targetId",
                                         "entityId", "reason", "causeId")}
    if value.get("warpPayment") is not None:
        result["payment"] = {key: value["warpPayment"][key] for key in ("paid", "afterGJ", "budget")}
    if value.get("spatialTrip") is not None:
        trip = value["spatialTrip"]
        result["trip"] = {key: trip[key] for key in ("status", "departurePosition", "arrivalPosition", "arrivalUs")}
        result["trip"]["travel"] = {key: trip["travel"][key]
                                    for key in ("parameters", "timing", "arriveAtUs", "ruleVersion")}
    return result


def project(raw):
    return {
        "scope": raw["scope"], "policy": raw["policy"],
        "snapshots": [{"timeUs": frame["timeUs"], "ships": [
            {key: ship[key] for key in ("id", "position", "velocity", "capacitor", "spatialPresence")}
            for ship in frame["ships"]], "preparation": frame["preparation"]} for frame in raw["snapshots"]],
        "events": [event(value) for value in raw["events"]
                   if value["kind"].startswith(("Warp", "Spatial", "Command"))],
    }


def paths(root, case_id):
    refs = root / "cases/ref/legacy"
    return (refs / "warp-travel" / (case_id + ".json"), refs / "combat-raw" / (case_id + ".json"),
            refs / "warp-travel/raw" / (case_id + ".json.gz"))


def validate(root, config, read):
    reference_path, evidence_path, raw_path = paths(root, config["id"])
    reference, evidence = read(reference_path), read(evidence_path)
    generator = reference["generator"]
    source = read(root / "data/source-lock.json")
    raw_bytes = gzip.decompress(raw_path.read_bytes())
    if (generator["tool"] != "legacy" or generator["version"] != COMMIT or generator["data"] != "3503375"
            or generator["sourceSha256"] != source["sha256"] or generator["adapter"] != ADAPTER
            or len(generator["coreDllSha256"]) != 64
            or any(c not in "0123456789abcdef" for c in generator["coreDllSha256"])
            or generator["scenarioSha256"] != fingerprint(config)
            or generator["evidenceSha256"] != fingerprint(evidence)
            or config != evidence["config"] or config != reference["config"]
            or any(generator[key] != value for key, value in evidence["generator"].items())
            or digest(raw_bytes) != reference["rawSha256"] or digest(raw_bytes) != evidence["rawSha256"]):
        raise ValueError(f"WARP_PROVENANCE: {config['id']}")
    raw = json.loads(raw_bytes)
    if any(reference[key] != value for key, value in project(raw).items()):
        raise ValueError(f"WARP_OBSERVATION: {config['id']}")
    request, setup = evidence["request"], evidence["setup"]
    if (request["id"] != config["id"] or request["warpEntry"] != config["warpEntry"]
            or setup["commands"] != config["commands"] or setup["observeAtUs"] != config["observeAtUs"]
            or not setup["warpTravelAudit"]):
        raise ValueError(f"WARP_INPUT: {config['id']}")
    return evidence, raw


def audit(config, directory, core, manifest, root, legacy, retain=False, check=False):
    raw_bytes = (directory / "raw.json").read_bytes()
    raw = json.loads(raw_bytes)
    generator = {"tool": "legacy", "version": COMMIT, "data": "3503375",
                 "coreDllSha256": digest(core.read_bytes()), "sourceSha256": manifest["source"]["sha256"],
                 "adapter": ADAPTER}
    captured = {"generator": generator, "config": config, "request": legacy.read(directory / "request.json"),
                "setup": legacy.read(directory / "setup.json"), "capture": raw}
    if check:
        evidence, retained_raw = validate(root, config, legacy.read)
        # Path-dependent DLL bytes may differ on rebuild. Source/data and every actual output must not.
        if (any(generator[key] != evidence["generator"][key] for key in generator if key != "coreDllSha256")
                or captured["request"] != evidence["request"] or captured["setup"] != evidence["setup"]
                or raw != retained_raw):
            raise ValueError(f"WARP_NATIVE_CHANGED: {config['id']}; raw preserved at {directory}")
        print(f"{config['id']}: native DLL {generator['coreDllSha256']}; raw {digest(raw_bytes)}", flush=True)
    elif retain:
        # Recover only an intact original audit whose raw byte hash and selected observations already match.
        if legacy.read(directory / "audit.json") != captured:
            raise ValueError(f"WARP_ORIGINAL_AUDIT: {directory}")
        reference_path, evidence_path, raw_path = paths(root, config["id"])
        reference = legacy.read(reference_path)
        expected = {"generator": generator, "rawSha256": digest(raw_bytes), "config": config, **project(raw)}
        if reference != expected:
            raise ValueError(f"WARP_ORIGINAL_REFERENCE: {reference_path}")
        evidence = {key: value for key, value in captured.items() if key != "capture"}
        evidence["rawSha256"] = digest(raw_bytes)
        raw_path.parent.mkdir(parents=True, exist_ok=True)
        evidence_path.parent.mkdir(parents=True, exist_ok=True)
        with raw_path.open("xb") as stream:
            stream.write(gzip.compress(raw_bytes, mtime=0))
        with evidence_path.open("x", encoding="utf-8") as stream:
            stream.write(json.dumps(evidence, ensure_ascii=False, indent=2) + "\n")
        reference["generator"] = dict(generator, scenarioSha256=fingerprint(config),
                                      evidenceSha256=fingerprint(evidence))
        legacy.save(reference_path, reference)
        validate(root, config, legacy.read)
    else:
        with (directory / "audit.json").open("x", encoding="utf-8") as stream:
            stream.write(json.dumps(captured, ensure_ascii=False, indent=2) + "\n")
    print(f"{config['id']}: {'validated' if check else 'retained' if retain else 'raw audit'}; no pass credit",
          flush=True)


def native(root, work, configs, data, legacy_root, legacy):
    """Rebuild pinned source, then re-execute the exact retained requests/setup with the current adapter."""
    import os
    work.mkdir(parents=True)  # Must be a fresh output root; never overwrite previous captures.
    dotnet = legacy_root / ".tools/dotnet/dotnet.exe"
    env = dict(os.environ, DOTNET_ROOT=str(dotnet.parent), DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
    archive, source = work / "source.tar", work / "source"
    legacy.run(["git", "archive", "--format=tar", f"--output={archive}", COMMIT,
                "src", "Directory.Build.props", "global.json", "NuGet.Config", "tests/fixtures", "contracts"],
               legacy_root)
    source.mkdir()
    with tarfile.open(archive) as stream:
        for member in stream.getmembers():
            if not (source / member.name).resolve().is_relative_to(source) or not (member.isfile() or member.isdir()):
                raise ValueError("SOURCE_ARCHIVE: unexpected path or link")
        stream.extractall(source)
    build, adapter_out = work / "build", work / "adapter"
    common = ["-c", "Release", "-m:1", "-p:UseSharedCompilation=false", "-nr:false"]
    log = legacy.run([str(dotnet), "build", str(source / "src/NEngine.Cli/NEngine.Cli.csproj"),
                      *common, "--artifacts-path", str(build)], root, env)
    (work / "build.log").write_text(log, encoding="utf-8")
    core = build / "bin/NEngine.Cli/release/NEngine.Core.dll"
    log = legacy.run([str(dotnet), "build", str(root / "tools/capture/legacy-combat/legacy-combat.csproj"),
                      *common, f"-p:LegacyCore={core}", "--artifacts-path", str(adapter_out)], root, env)
    (work / "adapter-build.log").write_text(log, encoding="utf-8")
    manifest = legacy.read(data / "manifest.json")
    lock = legacy.read(root / "data/source-lock.json")
    if manifest["source"]["buildNumber"] != lock["buildNumber"] or manifest["source"]["sha256"] != lock["sha256"]:
        raise ValueError("WARP_SDE: pinned source differs")
    for config in configs:
        evidence, _ = validate(root, config, legacy.read)
        directory = work / config["id"]
        directory.mkdir()
        for name in ("request", "setup"):
            legacy.save(directory / (name + ".json"), evidence[name])
        output = legacy.run([str(dotnet), str(adapter_out / "bin/legacy-combat/release/legacy-combat.dll"),
                             str(data), str(directory / "request.json"), str(directory / "setup.json")], root, env)
        (directory / "raw.json").write_text(output, encoding="utf-8")
        audit(config, directory, core, manifest, root, legacy, check=True)
