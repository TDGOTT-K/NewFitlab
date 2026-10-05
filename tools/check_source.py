"""Small repository gates. Generated assets and frozen oracle source are outside editable-source policy."""
import re
import subprocess
from pathlib import Path

from reference_source_policy import RELOAD_BUNDLE, immutable_sources

ROOT = Path(__file__).resolve().parents[1]


def check(root):
    names = subprocess.check_output(["git", "-C", str(root), "ls-files", "-co", "--exclude-standard", "-z"])
    names = sorted(set(names.decode("utf-8").split("\0")))
    errors = []
    try:
        immutable = immutable_sources(root, names)
    except (OSError, ValueError, KeyError, TypeError, StopIteration, AttributeError, IndexError) as error:
        errors.append(f"{RELOAD_BUNDLE}: invalid approved reference bundle: {error}")
        immutable = frozenset()
    for name in names:
        path = root / name
        if name in immutable:
            continue
        if path.suffix not in (".cs", ".py", ".ps1") or not path.is_file():
            continue
        text = path.read_text(encoding="utf-8-sig")
        lines = text.splitlines()
        if len(lines) > 400:
            errors.append(name + ": exceeds 400 lines")
        for number, line in enumerate(lines, 1):
            if len(line) > 120:
                errors.append(f"{name}:{number}: exceeds 120 characters")
            if path.suffix == ".cs" and re.search(r"^\s*#pragma\s+warning\s+disable", line):
                errors.append(f"{name}:{number}: warning suppression")
        if path.suffix == ".cs" and name.startswith("tests/"):
            if re.search(r"\bSkip\s*=", text):
                errors.append(name + ": skipped test")
    return errors


if __name__ == "__main__":
    violations = check(ROOT)
    print("\n".join(violations) if violations else "Editable source gates passed.")
    raise SystemExit(1 if violations else 0)
