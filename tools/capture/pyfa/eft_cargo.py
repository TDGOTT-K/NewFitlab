"""Blank-delimited EFT cargo classification; mirrors Dogma input without fitting carried stacks."""
import re


def item_line(line):
    line = re.sub(r"\s+\[\d+\]$", "", line.strip())
    return line[:-8].rstrip() if line.lower().endswith("/offline") else line


def cargo_lines(lines, category):
    result = set()
    drone_bay = fighter_bay = cargo_hold = explicit_cargo = False
    after_character = False
    start = 1
    while start < len(lines):
        if not lines[start].strip():
            start += 1
            continue
        end = start
        while end < len(lines) and lines[end].strip():
            end += 1
        drones = fighters = other_quantity = False
        character = False
        for n in range(start, end):
            if lines[n].strip().lower() == "[cargo]":
                explicit_cargo = True
                continue
            quantity = re.fullmatch(r"(.+) x(\d+)", item_line(lines[n]))
            if quantity is None:
                name = item_line(lines[n])
                if not name.startswith("["):
                    character |= category(name.split(",", 1)[0]) == "Implant"
                continue
            kind = category(quantity[1])
            if kind == "Drone":
                drones = True
            elif kind == "Fighter":
                fighters = True
            else:
                other_quantity = True
        cargo = (explicit_cargo or cargo_hold or after_character or other_quantity
                 or (drones and drone_bay) or (fighters and fighter_bay))
        for n in range(start, end):
            if explicit_cargo or (cargo and re.fullmatch(r"(.+) x(\d+)", item_line(lines[n]))):
                result.add(n)
        if cargo:
            cargo_hold = True
        else:
            drone_bay |= drones
            fighter_bay |= fighters
        after_character |= character
        start = end
    return result
