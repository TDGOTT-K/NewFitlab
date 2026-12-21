"""List the effect ids Pyfa has a handler class for, so ne check can tell Pyfa gaps from engine bugs.

Writes cases/ref/pyfa/handlers.json. Effects absent from the list are not applied by Pyfa at all.
"""
import json
import re
import sys
from pathlib import Path

from pyfa_source import verify_source

PYFA = Path(__file__).resolve().parents[3] / ".tools/Pyfa-2.68.0"
OUT = Path(__file__).resolve().parents[3] / "cases" / "ref" / "pyfa" / "handlers.json"


def generate(source, version):
    verify_source(source)
    text = (source / "eos" / "effects.py").read_text(encoding="utf-8")
    ids = sorted({int(m) for m in re.findall(r"^class Effect(\d+)\(", text, re.M)})
    with OUT.open("w", encoding="utf-8", newline="\n") as f:
        json.dump({"pyfa": version, "effects": ids}, f)
        f.write("\n")
    print(f"{len(ids)} Pyfa effect handlers -> {OUT}")


def main() -> int:
    generate(PYFA, "v2.68.0")
    return 0


if __name__ == "__main__":
    sys.exit(main())
