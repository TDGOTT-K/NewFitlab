"""Durable subprocess receipt for the opt-in dispatcher. This is not run during preparation."""
import json
import os
import subprocess
import sys
import time
from pathlib import Path


def main(directory):
    root = Path(directory)
    request = json.loads((root / "request.json").read_text(encoding="utf-8"))
    started = time.time()
    timed_out = False
    error = None
    with (root / "events.jsonl").open("wb") as log, Path(request["prompt"]).open("rb") as prompt:
        try:
            environment = {**os.environ, **request.get("environment", {})}
            process = subprocess.Popen(request["command"], stdin=prompt, stdout=log, stderr=subprocess.STDOUT,
                                       env=environment)
            try:
                code = process.wait(timeout=request["timeout_seconds"])
            except subprocess.TimeoutExpired:
                timed_out = True
                if os.name == "nt":
                    subprocess.run(["taskkill", "/PID", str(process.pid), "/T", "/F"], capture_output=True)
                else:
                    process.kill()
                code = process.wait()
        except OSError as failure:
            code = 127
            error = str(failure)
    result = {"exit_code": code, "timed_out": timed_out, "seconds": time.time() - started,
              "worktree": request["worktree"], "base": request["base"], "error": error}
    temp = root / "exit.tmp"
    temp.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    temp.replace(root / "exit.json")


if __name__ == "__main__":
    main(sys.argv[1])
