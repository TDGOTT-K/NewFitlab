"""Dependency-free legacy capture import regression: python -I tools/capture/check_imports.py."""
import importlib.util
from pathlib import Path
import subprocess
import sys


ROOT = Path(__file__).resolve().parents[2]
CAPTURE = ROOT / "tools/capture"


def load(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


if __name__ == "__main__":
    legacy = load("legacy_import_probe", CAPTURE / "legacy/capture.py")
    overload = load("overload_import_probe", CAPTURE / "overload_stacking.py")
    imported = overload.load("overload_legacy_probe", CAPTURE / "legacy/capture.py")
    for exporter in (legacy, imported):
        assert Path(exporter.defense_modes.__code__.co_filename).resolve() == CAPTURE / "legacy/modes.py"
    for entry in ("legacy/capture.py", "combat/capture.py", "overload_stacking.py"):
        subprocess.run([sys.executable, "-I", str(CAPTURE / entry), "--help"],
                       cwd=ROOT, check=True, stdout=subprocess.DEVNULL)
    print("Legacy file-path/overload imports and direct/combat/overload help passed (isolated Python).")
