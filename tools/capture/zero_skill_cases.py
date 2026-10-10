"""#310 genuine zero-level hull controls. Generate with --capture; reproduce with --validate.

Uses pinned, unchanged Pyfa and legacy collectors; never computes reference attribute values.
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
    for hull, skill, eft, states in (
        ("ishkur", 3328, "[Ishkur, zero skill control]\n\nHobgoblin II x1", {}),
        ("rifter", 3329, "[Rifter, zero skill control]\n200mm AutoCannon II,Hail S", {"high:0": "active"}),
    ):
        for level in (0, 1, 2, 5):
            name = f"skill-level-{hull}-{level}"
            yield {"id": name, "source": "#310 captured per-level hull controls", "eft": eft,
                   "skills": {"default": 5, "levels": {str(skill): level}}, "states": states}
    for level in (0, 5):
        name = f"skill-default-zero-rifter-{level}"
        yield {"id": name, "source": "#310 default-zero and explicit trained override controls",
               "eft": "[Rifter, default zero control]\n200mm AutoCannon II,Hail S",
               "skills": {"default": 0, "levels": {"3329": level}}, "states": {"high:0": "active"}}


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
    batch = [part for c in cases for part in ("--case", c["id"])]
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    with tempfile.TemporaryDirectory(prefix="zero-skill-pyfa-") as staging:
        pyfa.ROOT = Path(staging)
        (pyfa.ROOT / "cases/fits").mkdir(parents=True)
        for case in cases:
            shutil.copyfile(ROOT / f"cases/fits/{case['id']}.json",
                            pyfa.ROOT / f"cases/fits/{case['id']}.json")
        sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *batch]
        assert pyfa.main() == 0
        for case in cases:
            generated = pyfa.ROOT / f"cases/ref/pyfa/{case['id']}.json"
            target = ROOT / f"cases/ref/pyfa/{case['id']}.json"
            if args.capture:
                shutil.copyfile(generated, target)
            else:
                assert generated.read_bytes() == target.read_bytes(), target
    with tempfile.TemporaryDirectory(prefix="zero-skill-legacy-") as output:
        legacy = collector("legacy")
        sys.argv = ["capture.py", "--output", output, "--workers", "2", *batch]
        legacy.main()
        for case in cases:
            generated = Path(output) / f"{case['id']}.json"
            target = ROOT / f"cases/ref/legacy/{case['id']}.json"
            if args.capture:
                shutil.copyfile(generated, target)
            else:
                actual = json.loads(generated.read_text(encoding="utf-8"))
                expected = json.loads(target.read_text(encoding="utf-8"))
                # A rebuilt frozen DLL embeds its temporary build path; all numbers must stay identical.
                actual["generator"].pop("coreDllSha256")
                expected["generator"].pop("coreDllSha256")
                assert actual == expected, target
    print("All 10 genuine skill-profile controls captured/reproduced")


if __name__ == "__main__":
    main()
