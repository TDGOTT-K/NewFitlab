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


def compare(path):
    data = json.loads(Path(path).read_text(encoding="utf-8-sig"))
    frequency = data["metadata"]["frequency"]
    print(path, data["metadata"]["revision"], data["started"], data["ended"])
    print("outcomes", data["outcomes"], "failures", data["failures"], "pass", data["pass"])
    for stage in data["setup"]:
        if stage["stage"] != "observer":
            print("setup", stage)
    observers = [r for r in data["setup"] if r["stage"] == "observer"]
    print("timestamp-only floor ticks", stats([r["elapsedTicks"] for r in observers]),
          "bytes", stats([r["allocatedBytes"] for r in observers]))
    local = [r for r in data["local"] if not r["warmup"]]
    assert [r["i"] for r in local] == list(range(30))
    metrics = {"totalMs": [], "allocatedBytes": [], "prepareMs": [], "prepareBytes": [],
               "runtimeMs": [], "runtimeBytes": [], "sourceChars": [], "quotedChars": [],
               "prepareCpuMs": [], "runtimeCpuMs": [], "observationChars": []}
    for row in local:
        metrics["totalMs"].append(row["elapsedTicks"] * 1000 / frequency)
        metrics["allocatedBytes"].append(row["allocatedBytes"])
        metrics["runtimeMs"].append(row["result"]["WallMs"])
        metrics["observationChars"].append(row["snapshotChars"])
        call = row["result"].get("RuntimeCall")
        if call is None:
            continue
        prepare = call["Prepare"]
        metrics["prepareMs"].append((prepare["FormatReturnedAt"] - prepare["QuoteEnteredAt"]) * 1000 / frequency)
        metrics["prepareBytes"].append(prepare["Counters"]["AllocatedBytes"])
        metrics["runtimeBytes"].append(call["Counters"]["AllocatedBytes"])
        metrics["sourceChars"].append(prepare["PrepareLengthChars"])
        metrics["quotedChars"].append(prepare["QuotedLengthChars"])
        for key, counters in (("prepareCpuMs", prepare["Counters"]), ("runtimeCpuMs", call["Counters"])):
            before, after = counters["CpuBefore"], counters["CpuAfter"]
            if before is not None and after is not None:
                assert before["OsThreadId"] == after["OsThreadId"]
                metrics[key].append((after["KernelTicks"] + after["UserTicks"]
                                     - before["KernelTicks"] - before["UserTicks"]) / 10000)
    for key, values in metrics.items():
        print("local", key, stats(values) if values else "NOT_CAPTURED")
    print("Original harness omitted internal diagnostic properties during JSON serialization;")
    print("prep/runtime counters/CPU and explicit calibration factors are NOT captured, not zero.")
    print("first local tick ms", data["local"][0]["elapsedTicks"] * 1000 / frequency)
    for burst in (False, True):
        rows = [r for r in data["ticks"] if r["burst"] == burst]
        assert [r["tick"] for r in rows] == list(range(1, 611 if burst else 41))
        for label, selected in (("full", rows), ("postwarmup", [r for r in rows if r["tick"] > 10]),
                                ("focus", [r for r in rows if r["focus"]])):
            print("burst", burst, label, "n", len(selected))
            for key in ("wallMs", "scriptMs", "RunMs", "PublishMs", "kernelMs", "processAllocatedBytes",
                        "snapshotAllocatedBytes", "snapshotMs"):
                print(key, stats([r[key] for r in selected]))
            print("violations", [(r["tick"], r["wallMs"], r["scriptMs"]) for r in selected
                                 if r["wallMs"] > 1000 or r["scriptMs"] > 800])
        ratios = [o["UsedMs"] / o["WallMs"] for r in rows for o in r["owners"]
                  if not o["Limited"] and o["WallMs"] > 0]
        print("nonlimited UsedMs/WallMs ratios", stats(ratios) if ratios else "NOT_INFERABLE")
    assert not data["failures"] and len(data["local"]) == 40 and len(data["ticks"]) == 650
    return data


if __name__ == "__main__":
    if len(sys.argv) == 2:
        pilot(sys.argv[1])
    else:
        a, b = (compare(p) for p in sys.argv[1:])
        assert [i["hash"] for i in a["inputs"]] == [i["hash"] for i in b["inputs"]]
        assert a["snapshots"] == b["snapshots"], "complete canonical strings differ"
        assert [r["Hash"] for r in a["ticks"]] == [r["Hash"] for r in b["ticks"]], "world hashes differ"
        assert [r["result"]["Serialized"] for r in a["local"]] == [r["result"]["Serialized"] for r in b["local"]]
        ad = {d["file"]: d["sha256"] for d in a["metadata"]["dependencies"]}
        bd = {d["file"]: d["sha256"] for d in b["metadata"]["dependencies"]}
        assert [name for name in ad if ad[name] != bd[name]] == ["NEngine.Scripting.dll"]
        print("Exact inputs, ten full canonical strings,650world hashes and40local serialized results MATCH.")
        print("Identical harness/all dependency DLL hashes EXCEPT Scripting confirmed; full manifest also retained.")
        print("Timestamp floor excludes counters/hooks; diagnostics/native/JIT/host costs unknown, not subtracted.")
