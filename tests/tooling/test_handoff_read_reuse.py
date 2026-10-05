import os
import subprocess
import sys
from collections import Counter
from pathlib import Path
from unittest.mock import patch

from support import BoardCase
from workboard import model
from workboard.evidence import catalog, inspect, run_suite
from workboard.model import AssetDiscovery, fingerprint, machine_files


class HandoffReadReuseTests(BoardCase):
    scope = "tests/NEngine.Tests/Fixtures/Native/"

    def receipts(self):
        other = self.root / "other.txt"
        other.write_bytes(b"another input")
        specs = {
            "one": {"inputs": ["source.txt"], "command": [sys.executable, "-c", "assert 3 == 3"],
                    "timeout_seconds": 10},
            "two": {"inputs": ["source.txt", "other.txt"],
                    "command": [sys.executable, "-c", "assert 4 == 4"], "timeout_seconds": 10},
        }
        receipts = [run_suite(self.root, name, spec) for name, spec in specs.items()]
        self.assertTrue(all(r["passed"] for r in receipts))
        return specs, receipts

    def observe_bytes(self, path, original, reads):
        reads[path] += 1
        return original(path)

    def test_overlapping_sources_share_only_one_catalog_digest_and_keep_exact_fields(self):
        specs, receipts = self.receipts()
        expected = [inspect(self.root, receipt, specs) for receipt in receipts]
        original = Path.read_bytes
        reads = Counter()
        with patch.object(Path, "read_bytes", lambda path: self.observe_bytes(path, original, reads)):
            actual = catalog(self.root, specs)
        self.assertEqual({r["id"]: r for r in expected}, {r["id"]: r for r in actual})
        self.assertEqual(1, reads[self.root / "source.txt"])
        self.assertEqual(1, reads[self.root / "other.txt"])
        for receipt in receipts:
            for name in receipt["artifacts"]:
                self.assertEqual(1, reads[self.root / name])

    def test_same_discovery_next_catalog_reloads_same_size_mtime_source_and_artifacts(self):
        specs, receipts = self.receipts()
        source = self.root / "source.txt"
        artifact_name = next(iter(receipts[0]["artifacts"]))
        artifact = self.root / artifact_name
        source_stamp = source.stat()
        artifact_stamp = artifact.stat()
        with AssetDiscovery(self.root) as discovery:
            first = catalog(self.root, specs, discovery=discovery)
            self.assertTrue(all(r["current"] for r in first))
            source.write_bytes(b"modified")
            self.assertEqual(source_stamp.st_size, source.stat().st_size)
            os.utime(source, ns=(source_stamp.st_atime_ns, source_stamp.st_mtime_ns))
            artifact.write_bytes(b"changed proof")
            os.utime(artifact, ns=(artifact_stamp.st_atime_ns, artifact_stamp.st_mtime_ns))
            second = {r["id"]: r for r in catalog(self.root, specs, discovery=discovery)}
            self.assertEqual(source_stamp.st_mtime_ns, source.stat().st_mtime_ns)
            for receipt in receipts:
                self.assertFalse(second[receipt["id"]]["current"])
                self.assertIn("source_changed", second[receipt["id"]]["reasons"])
            self.assertIn("artifact_missing_or_changed:" + artifact_name,
                          second[receipts[0]["id"]]["reasons"])
            self.assertIn("source_changed", inspect(self.root, receipts[1], specs)["reasons"])

    def test_public_fingerprint_still_reads_each_time_in_one_discovery_after_catalog(self):
        specs, _ = self.receipts()
        source = self.root / "source.txt"
        with AssetDiscovery(self.root) as discovery:
            catalog(self.root, specs, discovery=discovery)
            original = Path.read_bytes
            reads = Counter()
            with patch.object(Path, "read_bytes", lambda path: self.observe_bytes(path, original, reads)):
                first = fingerprint(self.root, ["source.txt"], discovery=discovery)
                stamp = source.stat()
                source.write_bytes(b"modified")
                os.utime(source, ns=(stamp.st_atime_ns, stamp.st_mtime_ns))
                second = fingerprint(self.root, ["source.txt"], discovery=discovery)
            self.assertNotEqual(first, second)
            self.assertEqual(2, reads[source])

    def test_same_scope_different_actual_cards_do_not_contaminate_either_call_order(self):
        folder = self.root / self.scope
        folder.mkdir(parents=True)
        fixture = folder / "graph.json"
        fixture.write_bytes(b"fixture")
        first = {**self.tasks["T1"], "machine_read": [self.scope]}
        other_card = self.root / "other-card.md"
        other_card.write_bytes(b"another human card")
        second = {**first, "card": "other-card.md"}
        invalid = {**first, "card": self.scope + "graph.json"}
        expected = machine_files(self.root, first)
        for bad_first in (False, True):
            with self.subTest(bad_first=bad_first), AssetDiscovery(self.root) as discovery:
                with patch("workboard.model._discover_machine", wraps=model._discover_machine) as calls:
                    if bad_first:
                        with self.assertRaisesRegex(ValueError, "task card cannot"):
                            machine_files(self.root, invalid, discovery=discovery)
                    self.assertEqual(expected, machine_files(self.root, first, discovery=discovery))
                    self.assertEqual(expected, machine_files(self.root, second, discovery=discovery))
                    with self.assertRaisesRegex(ValueError, "task card cannot"):
                        machine_files(self.root, invalid, discovery=discovery)
                    self.assertEqual(1, calls.call_count)

    def test_reused_scope_names_still_reject_a_new_parent_junction_for_both_cards(self):
        folder = self.root / self.scope / "bin"
        folder.mkdir(parents=True)
        fixture = folder / "seed.bin"
        fixture.write_bytes(b"fixture")
        first = {**self.tasks["T1"], "machine_read": [self.scope]}
        second = {**first, "card": "other-card.md"}
        (self.root / "other-card.md").write_bytes(b"human card")
        parked = self.root / "parked"
        with AssetDiscovery(self.root) as discovery:
            machine_files(self.root, first, discovery=discovery)
            machine_files(self.root, second, discovery=discovery)
            folder.rename(parked)
            if os.name == "nt":
                subprocess.run(["cmd", "/c", "mklink", "/J", str(folder), str(parked)],
                               capture_output=True, check=True)
            else:
                folder.symlink_to(parked, target_is_directory=True)
            try:
                for task in (first, second):
                    with self.subTest(card=task["card"]), self.assertRaisesRegex(ValueError, "linked machine"):
                        machine_files(self.root, task, discovery=discovery)
            finally:
                os.rmdir(folder) if os.name == "nt" else folder.unlink()
                parked.rename(folder)

    def test_overlapping_complete_scopes_preserve_assets_missing_names_and_declaration_order(self):
        specs, receipts = self.receipts()
        (self.root / ".gitignore").write_text("evidence/\n**/bin/\n", encoding="utf-8")
        machine = self.root / self.scope / "bin/seed.bin"
        machine.parent.mkdir(parents=True)
        machine.write_bytes(b"ignored machine input")
        self.tasks["T1"]["machine_read"] = [self.scope]
        self.save_plan()
        deleted = self.root / "deleted.txt"
        deleted.write_bytes(b"tracked input")
        self.git("add", "deleted.txt")
        self.git("commit", "-qm", "track deleted source")
        asset = self.root / "oracle/seed.bin"
        asset.parent.mkdir()
        asset.write_bytes(b"explicit asset")
        excluded = self.root / "oracle/obj/ignored.bin"
        excluded.parent.mkdir()
        excluded.write_bytes(b"excluded build output")
        policy = [{"path": "oracle/", "exclude_dirs": ["obj"]},
                  {"path": "oracle/absent/", "exclude_dirs": []}]
        for name, scopes in (("three", ["tests/", "source.txt", "deleted.txt"]),
                             ("four", ["deleted.txt", "source.txt", "tests/"])):
            spec = {**specs["one"], "inputs": scopes, "asset_inputs": policy}
            specs[name] = spec
            receipts.append(run_suite(self.root, name, spec))
        deleted.unlink()
        expected = {r["id"]: inspect(self.root, r, specs) for r in receipts}
        original = Path.read_bytes
        reads = Counter()
        with patch.object(Path, "read_bytes", lambda path: self.observe_bytes(path, original, reads)):
            actual = {r["id"]: r for r in catalog(self.root, specs)}
        self.assertEqual(expected, actual)
        for path in (self.root / "source.txt", machine, asset):
            self.assertEqual(1, reads[path])
        self.assertEqual(0, reads[excluded])
        stamp = fingerprint(self.root, specs["three"]["inputs"], policy)
        self.assertEqual("MISSING", stamp["files"]["deleted.txt"])
        self.assertEqual("MISSING", stamp["files"]["oracle/absent/"])
        self.assertEqual("DIRECTORY", stamp["files"]["oracle/"])
