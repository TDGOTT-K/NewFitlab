"""Read retained entry samples only; never run or modify a benchmark."""
import json
import math
from pathlib import Path
import sys


def stats(values):
    ordered = sorted(values)
    return "/".join(f"{ordered[i]:.4f}" for i in
                    (len(ordered) // 2, math.ceil(len(ordered) * .95) - 1, len(ordered) - 1))


def pilot(path):
    data = json.loads(Path(path).read_text(encoding="utf-8-sig"))
    print(path, data["started"], data["ended"], "failures", data["failures"])
    frequency = data["metadata"]["frequency"]
    print("setup engine/function ms", data["engineTicks"] * 1000 / frequency,
          data["functionTicks"] * 1000 / frequency, "bytes", data["engineBytes"], data["functionBytes"])
    for prepared in (False, True):
        rows = [r for r in data["samples"] if r["prepared"] == prepared and not r["warmup"]]
        assert [r["pair"] for r in rows] == list(range(20))
        print("prepared", prepared, "n", len(rows))
        for key in ("prepareTicks", "invokeTicks", "totalTicks", "prepareBytes", "invokeBytes", "totalBytes"):
            scale = 1000 / frequency if key.endswith("Ticks") else 1
            print(key, stats([r[key] * scale for r in rows]))
    assert not data["failures"] and all(r["equal"] for r in data["samples"])
    assert len(set(r["outputSha256"] for r in data["samples"])) == 1


if __name__ == "__main__":
    pilot(sys.argv[1])
