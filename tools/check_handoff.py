"""Validate the handoff contract without starting an execution session or trusting narrative progress."""
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "scripts"))
from workboard.model import load_plan, packet, read_json
from workboard.report import dispatch_plan
from workboard.store import Board


def main():
    plan, tasks = load_plan(ROOT)
    requirements = read_json(ROOT / "docs/plan/requirements.json")
    ledger = read_json(ROOT / "LEDGER.json")
    assert plan["execution_enabled"] is False, "preparation handoff must not activate execution"
    assert len(requirements["capabilities"]) == 27, "scope denominator changed; architecture review required"
    ids = {item["id"] for item in requirements["capabilities"]}
    assert all("R%02d" % i in ids for i in range(1, 16)), "historical requirements missing"
    for item in requirements["capabilities"]:
        assert item["state"] == "not_accepted" and not item["product_evidence"], "unproved product acceptance"
        assert all(task in tasks for task in item["preparatory_tasks"])
    packets = {task_id: packet(ROOT, task) for task_id, task in tasks.items()}
    for task_id, task in tasks.items():
        assert task["outputs"] and task["suites"], task_id + " has no output or verification definition"
        assert (ROOT / task["card"]).stat().st_size <= 9000, task_id + " card exceeds conservative 3k token budget"
        if task["kind"] == "preparation":
            assert all((ROOT / name).is_file() for name in task["outputs"]), task_id + " preparation output missing"
        else:
            assert "docs/requests/" + task_id + "/" in task["write"]
    assert {item["id"] for item in ledger["preparation"]} == {"T010", "T020", "T030", "T040"}
    board = Board(ROOT)
    try:
        assert dispatch_plan(ROOT, plan, tasks, board) == []
        assert not any(c["state"] == "running" for c in board.claims().values()), "unexpected active worker"
    finally:
        board.close()
    print(json.dumps({"preparation_tasks": 4, "execution_cards": len(tasks) - 4,
                      "capabilities_not_accepted": 27, "execution_enabled": False,
                      "largest_packet_bytes": max(p["bytes"] for p in packets.values())}, indent=2))


if __name__ == "__main__":
    main()
