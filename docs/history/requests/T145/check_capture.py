"""Independently verify captured bytes/records and optional mechanically frozen JSON."""
import hashlib
import json
import pathlib
import sys


ROOT = pathlib.Path(__file__).resolve().parents[3]
FIXTURE = ROOT / "tests/fixtures/eve-static-data"
REFERENCE = ROOT / "tests/NEngine.Integration.Tests/NativeFitting/ChargeHostReference"


def read(path):
    return json.loads(path.read_bytes())


def sha(data):
    return hashlib.sha256(data).hexdigest()


def verify_file(entry, data):
    assert len(data) == entry["bytes"], entry["path"]
    assert sha(data) == entry["sha256"], entry["path"]
    blob = b"blob " + str(len(data)).encode() + b"\0" + data
    assert hashlib.sha1(blob).hexdigest() == entry["gitBlob"], entry["path"]


def check(output, frozen=False):
    receipt = read(output / "receipt.json")
    identity = receipt["Identity"]
    original_bytes = (FIXTURE / "manifest.json").read_bytes()
    original = json.loads(original_bytes)
    assert len(original["files"]) == 31
    assert identity["OriginalFiles"] == original["files"]
    assert identity["OriginalManifestSha256"] == sha(original_bytes)
    assert identity["RawCoreSha256"] == identity["LoadedCoreSha256"]
    for name in ("RawCore", "LoadedCore"):
        assert sha(pathlib.Path(receipt[name]).read_bytes()) == identity[name + "Sha256"]
    for source in identity["Sources"]:
        path = ROOT / "oracle/raw/src/src/NEngine.Core" / source["Path"]
        assert sha(path.read_bytes()) == source["Sha256"]
    originals = {}
    for entry in original["files"]:
        data = (FIXTURE / "files" / entry["path"]).read_bytes()
        verify_file(entry, data)
        originals[entry["path"]] = data
    request = ROOT / "tests/NEngine.Integration.Tests/Dogma/Fixtures/rifter-example-skills.request.json"
    expected = read(REFERENCE / "expected.json") if frozen else None
    controls = read(REFERENCE / "controls.json") if frozen else None
    assert len(receipt["Cases"]) == len(set(receipt["Cases"])) == 12
    if frozen:
        assert set(expected) == set(controls) == set(receipt["Cases"])
        assert read(REFERENCE / "identity.json") == identity
    for name in receipt["Cases"]:
        folder = output / name
        control = read(folder / "control.json")
        manifest_bytes = (folder / "manifest.json").read_bytes()
        manifest = json.loads(manifest_bytes)
        assert len(manifest["files"]) == 31
        assert control["Files"] == manifest["files"]
        assert control["OriginalManifestSha256"] == sha(original_bytes)
        assert control["DerivedManifestSha256"] == sha(manifest_bytes)
        assert control["OriginalInputSha256"] == sha(request.read_bytes())
        assert control["OriginalInput"] == read(request)
        assert control["InputSha256"] == sha((folder / "input.json").read_bytes())
        assert control["AlteredInput"] == read(folder / "input.json")
        material = "".join(f'{e["path"]}\0{e["bytes"]}\0{e["sha256"]}\n'
                           for e in sorted(manifest["files"], key=lambda e: e["path"]))
        assert control["SubsetSha256"] == manifest["subsetSha256"] == sha(material.encode())
        changed_lines = {(e["File"], e["Line"]): e for e in control["Changes"]}
        assert len(changed_lines) == len(control["Changes"])
        found_changes = set()
        for entry in manifest["files"]:
            path = entry["path"]
            data = (folder / "files" / path).read_bytes()
            verify_file(entry, data)
            if path.endswith(".jsonl"):
                before, after = originals[path].splitlines(), data.splitlines()
                assert len(before) == len(after)
                for line, (old, new) in enumerate(zip(before, after), 1):
                    change = changed_lines.get((path, line))
                    if change is None:
                        assert old == new, (name, path, line)
                    else:
                        found_changes.add((path, line))
                        assert json.loads(old) == change["OriginalRecord"]
                        assert json.loads(new) == change["AlteredRecord"]
            if name.startswith("structure-"):
                assert data == originals[path], path
        assert found_changes == set(changed_lines)
        if name.startswith("structure-"):
            assert manifest_bytes == original_bytes
            assert control["SourceManifestSha256"] is None
        if frozen:
            assert expected[name] == read(folder / "actual.json"), name
            assert controls[name] == control, name
    print("12 controls: original/derived 31 files, records, hashes, raw/loaded/source identity verified"
          + ("; frozen JSON exact" if frozen else ""))


if __name__ == "__main__":
    check(pathlib.Path(sys.argv[1]).resolve(), "--frozen" in sys.argv[2:])
