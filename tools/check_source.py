"""Small repository gates. Generated assets and frozen oracle source are outside editable-source policy."""
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def check(root):
    names = subprocess.check_output(["git", "-C", str(root), "ls-files", "-co", "--exclude-standard", "-z"])
    names = sorted(set(names.decode("utf-8").split("\0")))
    errors = []
    for name in names:
        path = root / name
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
    if not violations:
        subprocess.run([sys.executable, "-B", "-m", "unittest", "discover", "-s", str(ROOT / "tests/tooling"),
                        "-p", "test_artifact*.py"], check=True)
        subprocess.run([sys.executable, "-I", str(ROOT / "tools/capture/check_imports.py")], check=True)
        subprocess.run([sys.executable, "-I", str(ROOT / "tests/tooling/test_budget.py")], check=True)
        subprocess.run([sys.executable, "-I", str(ROOT / "tests/tooling/test_cleanup.py")], check=True)
        subprocess.run([sys.executable, "-I", str(ROOT / "tests/tooling/test_storage.py")], check=True)
    raise SystemExit(1 if violations else 0)
