"""#331 genuine optional lock-time controls for the approved #122 scan-resolution verdict.

--capture generates only this batch; --validate repeats both unchanged reference APIs.
No fitting rules or reference formulas are implemented here; upstream values stay unmodified.
"""
import argparse
import json
from pathlib import Path
import shutil
import sys
import tempfile

import pyfa_source_audit
from warp_disrupt_actions import ROOT, collector


def inputs():
    for name, modules, states in (
        ("conflict", "Warp Core Stabilizer II\nImproved Cloaking Device II", {}),
        ("cloak-only", "Improved Cloaking Device II", {}),
        ("stabilizer-only", "Warp Core Stabilizer II", {}),
        ("cloak-offline", "Warp Core Stabilizer II\nImproved Cloaking Device II", {"high:0": "offline"}),
        ("stabilizer-offline", "Warp Core Stabilizer II\nImproved Cloaking Device II", {"low:0": "offline"}),
    ):
        yield {"id": f"lock-cloak-{name}", "source": "#331 paired #122 cloak penalty controls",
               "eft": f"[Impel, cloak lock-time {name}]\n{modules}", "skills": "all5", "states": states}


def retain(generated, target, capture):
    actual = json.loads(generated.read_text(encoding="utf-8-sig"))
    if capture:
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(generated, target)
    else:
        expected = json.loads(target.read_text(encoding="utf-8-sig"))
        # Frozen DLL builds embed a temporary path; every captured number must reproduce exactly.
        for value in (actual, expected):
            value.get("generator", {}).pop("coreDllSha256", None)
        assert actual == expected, target


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--capture", action="store_true")
    mode.add_argument("--validate", action="store_true")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--db", type=Path, default=ROOT / ".tools/pyfa-venv/eve.db")
    parser.add_argument("--sde", type=Path, default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    args = parser.parse_args()
    pyfa_source_audit.verify(args.pyfa)
    cases = list(inputs())
    for case in cases:
        path = ROOT / f"cases/fits/{case['id']}.json"
        if args.capture:
            path.write_text(json.dumps(case, indent=2) + "\n", encoding="utf-8")
        else:
            assert json.loads(path.read_text(encoding="utf-8")) == case
    batch = [part for case in cases for part in ("--case", case["id"])]
    flags = ["--lock-times", "--warp-speed", "--cargo-capacity"]
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    with tempfile.TemporaryDirectory(prefix="cloak-lock-pyfa-") as staging:
        pyfa.ROOT = Path(staging)
        (pyfa.ROOT / "cases/fits").mkdir(parents=True)
        for case in cases:
            shutil.copyfile(ROOT / f"cases/fits/{case['id']}.json",
                            pyfa.ROOT / f"cases/fits/{case['id']}.json")
        sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *flags, *batch]
        assert pyfa.main() == 0
        for case in cases:
            name = f"{case['id']}.json"
            retain(pyfa.ROOT / f"cases/ref/pyfa/{name}", ROOT / f"cases/ref/pyfa/{name}", args.capture)
    with tempfile.TemporaryDirectory(prefix="cloak-lock-legacy-") as output:
        legacy = collector("legacy")
        sys.argv = ["capture.py", "--output", output, "--workers", "2", *flags, *batch]
        legacy.main()
        for case in cases:
            name = f"{case['id']}.json"
            retain(Path(output) / name, ROOT / f"cases/ref/legacy/{name}", args.capture)
    print("All five genuine cloak/lock-time paired controls captured/reproduced")


if __name__ == "__main__":
    main()
