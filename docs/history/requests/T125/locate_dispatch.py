"""Coordinator decision 449: metadata only, never emit unapproved helper bodies."""
import hashlib
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
SOURCE = ROOT / "oracle/raw/src/src/NEngine.Core"
TARGETS = {
    "EveFitting": ["Slots"],
    "EveLocalSensorBoost": ["Recognized"], "EveEnergy": ["Recognized"],
    "EveEwar": ["Recognized"], "EveWarpDisruption": ["Recognized"],
    "EveDisruption": ["Recognized"], "EveSensorBoost": ["Recognized"],
    "EveEcm": ["Recognized"], "EveRepairs": ["Recognized"],
    "EveBombInputs": ["ChargeGroup"], "EveStaticJumpPortal": ["Recognized", "ReviewedEffect"],
    "EveStaticMicroJump": ["Recognized"], "EveStaticUtilityActivation": ["Recognized"],
    "EveReactiveArmor": ["EffectId"], "EveEmergencyHullEnergizer": ["EffectId"],
    "EveBreachControl": ["EffectId"],
}
SUPPLEMENT = {
    "EveAncillaryRepairs": ["Recognized"], "EveCompressor": ["EffectId"],
    "EveTargetingUtility": ["Recognized"], "EveBurstProjector": ["Recognized"],
    "EveRemoteTracking": ["EffectId"], "EveBurstJammer": ["EffectId"],
    "EveStaticJumpPortal": ["Modifier"],
}
ORDINARY = {"EveDefenderStock": ["ChargeTypeId", "Pair"], "EveDeployedProbeLoading": ["ChargeGroup"]}
LAUNCHER = {"EveDefenderStock": ["LauncherTypeId"]}


def sha(data):
    return hashlib.sha256(data).hexdigest()


def masked(text):
    # Preserve character/line positions while ignoring comments and strings during delimiter matching.
    pattern = r'//[^\n]*|/\*[\s\S]*?\*/|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\''
    return re.sub(pattern, lambda m: "".join("\n" if c == "\n" else " " for c in m[0]), text)


def locate(data, symbol):
    text = data.decode("utf-8")
    code = masked(text)
    fields = {"Slots", "EffectId", "ChargeTypeId", "LauncherTypeId"}
    prefix = r"[^\n=]*" if symbol in fields else r"[^\n(=]*"
    matches = list(re.finditer(r"(?m)^\s*(?:public|private|internal)\s+" + prefix + r"\b" + symbol
                              + r"\s*(?:\(|=)", code))
    if not matches and symbol == "Modifier":
        matches = list(re.finditer(r"(?m)^\s*(?:static\s+)?bool\s+Modifier\s*\(", code))
    assert len(matches) == 1, (symbol, len(matches))
    start = code.rfind("\n", 0, matches[0].start()) + 1
    # Whitespace prefix can contain newlines; use the first non-whitespace declaration line.
    first_token = re.search(r"\S", code[matches[0].start():]).start() + matches[0].start()
    start = code.rfind("\n", 0, first_token) + 1
    declaration = code[start:matches[0].end()]
    is_method = declaration.rstrip().endswith("(")
    first_brace = code.find("{", matches[0].end())
    first_arrow = code.find("=>", matches[0].end())
    block_method = is_method and (first_arrow == -1 or first_brace < first_arrow)
    depth = 0
    block = False
    end = None
    for pos in range(matches[0].end(), len(code)):
        char = code[pos]
        if char == "{":
            depth += 1
            block = True
        elif char == "}":
            depth -= 1
            if depth == 0 and block and block_method:
                end = pos + 1
                break
        elif char == ";" and depth == 0:
            end = pos + 1
            break
    assert end is not None, symbol
    line_end = text.find("\n", end)
    end = len(text) if line_end == -1 else line_end + 1
    window = text[start:end].encode("utf-8")
    return {"symbol": symbol, "first": text.count("\n", 0, start) + 1,
            "last": text.count("\n", 0, end), "bytes": len(window), "sha256": sha(window)}


def main():
    seal_modes = ["--seal-approved", "--seal-supplement", "--seal-ordinary", "--seal-launcher"]
    if any(a in sys.argv for a in seal_modes):
        names = ["dispatch-windows.json"]
        if any(a in sys.argv for a in seal_modes[1:]):
            names.append("supplemental-windows.json")
        if any(a in sys.argv for a in seal_modes[2:]):
            names.append("ordinary-windows.json")
        if "--seal-launcher" in sys.argv:
            names.append("launcher-window.json")
        text = "# Frozen dispatch windows; decisions 454/457/459/460; identities in adjacent manifests\n"
        for name in names:
            manifest = json.loads((ROOT / "docs/requests/T125" / name).read_bytes())
            for entry in manifest["files"]:
                data = (ROOT / "oracle/raw/src" / entry["source"]).read_bytes()
                assert sha(data) == entry["sourceSha256"]
                for window in entry["windows"]:
                    raw = b"".join(data.splitlines(keepends=True)[window["first"] - 1:window["last"]])
                    assert sha(raw) == window["sha256"] and len(raw) == window["bytes"]
                    title = f'# {Path(entry["source"]).name}:{window["first"]}-{window["last"]}\n'
                    text += title + raw.decode("utf-8")
        (ROOT / "docs/requests/T125/dispatch-sources.txt").write_bytes(text.encode("utf-8"))
        print("Sealed approved windows; original manifest hashes unchanged")
        return
    supplement = "--supplement" in sys.argv
    ordinary = "--ordinary" in sys.argv
    launcher = "--launcher" in sys.argv
    results = []
    targets = LAUNCHER if launcher else ORDINARY if ordinary else SUPPLEMENT if supplement else TARGETS
    for name, symbols in targets.items():
        files = list(SOURCE.rglob(name + ".cs"))
        assert len(files) == 1, name
        file = files[0]
        data = file.read_bytes()
        blob = hashlib.sha1(b"blob " + str(len(data)).encode() + b"\0" + data).hexdigest()
        results.append({"source": "src/NEngine.Core/" + file.relative_to(SOURCE).as_posix(),
                        "sourceBytes": len(data), "sourceSha256": sha(data), "gitBlob": blob,
                        "windows": [locate(data, symbol) for symbol in symbols]})
    output = {"sourceCommit": "d45e7547f6daba2a9d94707ac30d85b2e60b59c8",
              "authorization": "board decision "
              + ("459" if launcher else "457" if ordinary else "454" if supplement else "449")
              + ": metadata only",
              "files": results}
    name = "launcher-window.json" if launcher else "ordinary-windows.json" if ordinary \
        else "supplemental-windows.json" if supplement else "dispatch-windows.json"
    path = ROOT / "docs/requests/T125" / name
    path.write_text(json.dumps(output, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(output, indent=2))


if __name__ == "__main__":
    main()
