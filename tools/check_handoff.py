"""Validate the handoff contract without starting an execution session or trusting narrative progress."""
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "scripts"))
from workboard.model import AssetDiscovery, contains, load_plan, packet, read_json, safe_path
from workboard.report import dispatch_plan
from workboard.store import Board
from workboard.evidence import catalog
from workboard.coordinator import coordinator_packet


def main():
    with AssetDiscovery(ROOT) as discovery:
        check(discovery)


def has_request_directory(task_id, writes):
    if not safe_path(task_id) or len(Path(task_id).parts) != 1 or "/" in task_id:
        return False
    root = "docs/requests/" + task_id + "/"
    return any(scope.endswith("/") and safe_path(scope) and contains(root, scope.rstrip("/"))
               for scope in writes)


def check(discovery):
    plan, tasks = load_plan(ROOT, discovery=discovery)
    requirements = read_json(ROOT / "docs/plan/requirements.json")
    ledger = read_json(ROOT / "LEDGER.json")
    assert ledger["mode"] in ("preparation", "execution"), "unknown project stage"
    if plan["execution_enabled"]:
        assert ledger["mode"] == "execution", "execution must have an explicit stage transition"
    assert len(requirements["capabilities"]) == 27, "scope denominator changed; architecture review required"
    ids = {item["id"] for item in requirements["capabilities"]}
    assert all("R%02d" % i in ids for i in range(1, 16)), "historical requirements missing"
    evidence = catalog(ROOT, plan["suites"], discovery=discovery)
    current = {e["path"] for e in evidence if e["current"]}
    for item in requirements["capabilities"]:
        assert item["state"] in ("not_accepted", "in_progress", "accepted")
        if item["state"] == "accepted":
            assert item["product_evidence"] and all(p in current for p in item["product_evidence"])
        assert all(task in tasks for task in item["preparatory_tasks"])
    packets = {task_id: packet(ROOT, task, discovery=discovery) for task_id, task in tasks.items()}
    for task_id, task in tasks.items():
        assert task["outputs"] and task["suites"], task_id + " has no output or verification definition"
        assert (ROOT / task["card"]).stat().st_size <= 9000, task_id + " card exceeds conservative 3k token budget"
        if task["kind"] == "preparation":
            assert all((ROOT / name).is_file() for name in task["outputs"]), task_id + " preparation output missing"
        else:
            assert has_request_directory(task_id, task["write"]), task_id + " has no own request directory"
    assert {item["id"] for item in ledger["preparation"]} == {"T010", "T020", "T030", "T040"}
    board = Board(ROOT)
    try:
        if not plan["execution_enabled"]:
            assert dispatch_plan(ROOT, plan, tasks, board) == []
        coordinator = coordinator_packet(ROOT, plan, tasks, board, evidence=evidence, discovery=discovery)
        assert not coordinator["requires_original_preparer"]
        assert coordinator["reading"]["bytes"] <= 150000
    finally:
        board.close()
    print(json.dumps({"preparation_tasks": 4, "execution_cards": len(tasks) - 4,
                      "capabilities_not_accepted": sum(x["state"] != "accepted"
                                                       for x in requirements["capabilities"]),
                      "execution_enabled": plan["execution_enabled"],
                      "coordinator_packet_bytes": coordinator["reading"]["bytes"],
                      "largest_packet_bytes": max(p["bytes"] for p in packets.values())}, indent=2))


if __name__ == "__main__":
    main()
