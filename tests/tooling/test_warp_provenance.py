"""Warp validation is read-only and rejects changed retained/native evidence."""
import copy
import gzip
import importlib.util
import json
from pathlib import Path
import shutil
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("warp_capture", ROOT / "tools/capture/combat/capture.py")
CAPTURE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(CAPTURE)
WARP, LEGACY = CAPTURE.warp_provenance, CAPTURE.legacy
CONFIGS = LEGACY.read(ROOT / "tools/capture/combat/warp_travel_scenarios.json")


class WarpProvenanceTests(unittest.TestCase):
    def test_each_existing_warp_audit_is_a_required_prerequisite(self):
        WARP.require_configs(CONFIGS)
        for config in CONFIGS:
            with self.assertRaisesRegex(ValueError, config["id"]):
                WARP.require_configs([c for c in CONFIGS if c != config])

    def test_retained_validation_never_writes_and_rejects_changed_evidence(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            shutil.copytree(ROOT / "cases/ref/legacy/warp-travel", root / "cases/ref/legacy/warp-travel")
            (root / "cases/ref/legacy/combat-raw").mkdir()
            (root / "data").mkdir()
            shutil.copy2(ROOT / "data/source-lock.json", root / "data/source-lock.json")
            for config in CONFIGS:
                source = ROOT / "cases/ref/legacy/combat-raw" / (config["id"] + ".json")
                shutil.copy2(source, root / "cases/ref/legacy/combat-raw" / source.name)
            before = {p: p.read_bytes() for p in root.rglob("*") if p.is_file()}
            for config in CONFIGS:
                WARP.validate(root, config, LEGACY.read)
            self.assertEqual(before, {p: p.read_bytes() for p in before})
            for config in CONFIGS:
                ref, evidence, raw = WARP.paths(root, config["id"])
                for path, keys in ((ref, ("generator", "sourceSha256")),
                                   (ref, ("generator", "coreDllSha256")),
                                   (ref, ("snapshots", 0, "ships", 0, "capacitor")),
                                   (evidence, ("request", "seed")), (evidence, ("setup", "observeAtUs"))):
                    value = LEGACY.read(path)
                    target = value
                    for key in keys[:-1]:
                        target = target[key]
                    target[keys[-1]] = "changed"
                    LEGACY.save(path, value)
                    with self.subTest(case=config["id"], keys=keys), self.assertRaises(ValueError):
                        WARP.validate(root, config, LEGACY.read)
                    path.write_bytes(before[path])
                changed = copy.deepcopy(config)
                changed["warpEntry"]["speedFraction"] = 0.5
                with self.assertRaises(ValueError):
                    WARP.validate(root, changed, LEGACY.read)
                raw.unlink()
                with self.assertRaises(FileNotFoundError):
                    WARP.validate(root, config, LEGACY.read)
                raw.write_bytes(gzip.compress(b"{}", mtime=0))
                with self.assertRaises(ValueError):
                    WARP.validate(root, config, LEGACY.read)
                raw.write_bytes(before[raw])

    def test_native_output_change_is_rejected_without_exporting_answers(self):
        config = CONFIGS[0]
        evidence, raw = WARP.validate(ROOT, config, LEGACY.read)
        with tempfile.TemporaryDirectory() as directory:
            work = Path(directory)
            for key in ("request", "setup"):
                LEGACY.save(work / (key + ".json"), evidence[key])
            raw["snapshots"][0]["ships"][0]["capacitor"] = -1
            LEGACY.save(work / "raw.json", raw)
            core = work / "core.dll"
            core.write_bytes(b"path-dependent rebuilt fingerprint")
            manifest = {"source": {"sha256": evidence["generator"]["sourceSha256"]}}
            with self.assertRaisesRegex(ValueError, "WARP_NATIVE_CHANGED"):
                WARP.audit(config, work, core, manifest, ROOT, LEGACY, check=True)
            self.assertFalse((work / "audit.json").exists())
            with self.assertRaises(FileExistsError):
                WARP.native(ROOT, work, CONFIGS, work, work, LEGACY)


if __name__ == "__main__":
    unittest.main()
