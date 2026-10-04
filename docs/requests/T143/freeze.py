"""Mechanically freeze a completed public probe, never calculate expected values."""
import json
import pathlib
import sys

source = pathlib.Path(sys.argv[1])
target = pathlib.Path(sys.argv[2])
if target.exists():
    raise SystemExit("Refusing to overwrite expectations")
receipt = json.loads((source / "receipt.json").read_bytes())
result = {}
for name in receipt["Cases"]:
    directory = source / name
    control = json.loads((directory / "control.json").read_bytes())
    del control["Files"]  # Full 31-file manifests remain in the probe artifacts.
    result[name] = {"Control": control, "Actual": json.loads((directory / "actual.json").read_bytes())}
target.write_bytes((json.dumps(result, ensure_ascii=False, indent=2) + "\n").encode("utf-8"))
