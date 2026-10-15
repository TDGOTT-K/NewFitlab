"""Check that the documented TypeScript surface matches ScenarioScript's bootstrap."""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "src/NEngine.Scripting/ScenarioScript.cs"
DECLARATIONS = ROOT / "docs/script-api/nengine.d.ts"


def bootstrap() -> str:
    source = SOURCE.read_text(encoding="utf-8")
    match = re.search(r'private const string Bootstrap = """(.*?)""";', source, re.S)
    if not match:
        raise SystemExit("ScenarioScript bootstrap string not found")
    return match.group(1)


def object_keys(text: str, marker: str) -> set[str]:
    start = text.find(marker)
    if start < 0:
        raise SystemExit(f"bootstrap marker not found: {marker}")
    depth = 0
    opening = text.find("{", start)
    for index in range(opening, len(text)):
        if text[index] == "{":
            depth += 1
        elif text[index] == "}":
            depth -= 1
            if depth == 0:
                body = text[opening + 1:index]
                parts: list[str] = []
                start = 0
                nested = 0
                for offset, character in enumerate(body):
                    if character in "{[(":
                        nested += 1
                    elif character in "}])":
                        nested -= 1
                    elif character == "," and nested == 0:
                        parts.append(body[start:offset])
                        start = offset + 1
                parts.append(body[start:])
                return {
                    match.group(1) for part in parts
                    if (match := re.match(r"\s*([A-Za-z_$][\w$]*)\s*(?=[:(=,]|$)", part))
                }
    raise SystemExit(f"unterminated object at: {marker}")


def runtime_surface() -> dict[str, set[str]]:
    text = bootstrap()
    globals_ = {"Game", "Memory", "RawMemory", "console"}
    assigned = re.search(r"Object\.assign\(globalThis,\s*\{(.*?)\}\);", text, re.S)
    if not assigned:
        raise SystemExit("global constant assignment not found")
    globals_.update(re.findall(r"\b([A-Z][A-Z0-9_]*)\s*:", assigned.group(1)))
    return {
        "globals": globals_,
        "Game": {"getObjectById"},
        "Cpu": {"getUsed"},
        "System": {"find", "overview"},
        "RoomPosition": {"getRangeTo", "findInRange"},
        "Console": object_keys(text, "globalThis.console = Object.freeze({"),
        "RawMemory": object_keys(text, "globalThis.RawMemory = Object.freeze({"),
        "Ship": set(re.findall(r"ship\.([A-Za-z_$][\w$]*)\s*=(?!=|>)", text))
        - {"pos", "modules"},
        "Module": {"setOverload", "reload", "activate", "deactivate"},
    }


def interface_body(source: str, name: str) -> str:
    match = re.search(rf"\binterface\s+{re.escape(name)}\s*\{{", source)
    if not match:
        raise SystemExit(f"interface missing from nengine.d.ts: {name}")
    opening = source.find("{", match.start())
    depth = 0
    for index in range(opening, len(source)):
        if source[index] == "{":
            depth += 1
        elif source[index] == "}":
            depth -= 1
            if depth == 0:
                return source[opening + 1:index]
    raise SystemExit(f"unterminated interface: {name}")


def declared_members(source: str, name: str) -> set[str]:
    body = interface_body(source, name)
    return set(re.findall(r"(?:^|\n)\s*(?:readonly\s+)?([A-Za-z_$][\w$]*)\??\s*(?=[:(])", body))


def declared_methods(source: str, name: str) -> set[str]:
    body = interface_body(source, name)
    return set(re.findall(r"(?:^|\n)\s*(?:readonly\s+)?([A-Za-z_$][\w$]*)\??\s*\(", body))


def declared_globals(source: str) -> set[str]:
    body = source[source.index("declare global {") :]
    return set(re.findall(r"(?:^|\n)\s*(?:const|let)\s+([A-Za-z_$][\w$]*)\s*[:=]", body))


def check() -> list[str]:
    source = DECLARATIONS.read_text(encoding="utf-8")
    actual = runtime_surface()
    expected = {name: declared_methods(source, name) for name in actual if name != "globals"}
    expected["globals"] = declared_globals(source)
    errors: list[str] = []
    for name in actual:
        missing = sorted(actual[name] - expected[name])
        extra = sorted(expected[name] - actual[name])
        if missing:
            errors.append(f"{name}: missing declarations: {', '.join(missing)}")
        if extra:
            errors.append(f"{name}: declarations not injected: {', '.join(extra)}")
    return errors


if __name__ == "__main__":
    failures = check()
    if failures:
        print("script API drift detected")
        print("\n".join(failures))
        sys.exit(1)
    print("script API declarations match ScenarioScript bootstrap")
