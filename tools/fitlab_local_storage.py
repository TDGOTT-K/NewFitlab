"""Run a local heavy check under the same storage slot as CI. Usage: run COMMAND [ARGS]."""
import json
import os
from pathlib import Path
import subprocess
import sys
import uuid
import fitlab_job_storage as storage

def main(argv):
    if argv == ["check"]:
        storage.admit(None)
        return 0
    if len(argv)<2 or argv[0]!="run":
        raise SystemExit("Use check or run COMMAND [ARGS]")
    key="worker-"+uuid.uuid4().hex
    pid=os.getpid()
    owner={"key":key,"pid":pid,"created":storage.stamp(pid)}
    with storage.locked():
        if storage.LEASE.exists():
            old=json.loads(storage.LEASE.read_text())
            if storage.stamp(old["pid"])==old["created"]:
                raise SystemExit("Storage slot busy; continue source work and retry after completion.")
            storage.relocate(old["key"],"held")
            storage.LEASE.unlink()
        storage.admit(None)
        temp=storage.ROOT/"local-active"/key
        storage.ordinary(temp);temp.mkdir(parents=True)
        pending=storage.LEASE.with_suffix(".new")
        pending.write_text(json.dumps(owner));os.replace(pending,storage.LEASE)
    env=dict(os.environ,TEMP=str(temp),TMP=str(temp),TMPDIR=str(temp),FITLAB_LOCAL_TEMP=str(temp))
    result=1
    try:
        result=subprocess.run(argv[1:],env=env).returncode
        storage.admit(None)
    finally:
        with storage.locked():
            if json.loads(storage.LEASE.read_text())!=owner:raise RuntimeError("Storage lease changed")
            storage.relocate(key,"cold" if result==0 else "held")
            storage.LEASE.unlink()
    return result
if __name__=="__main__":sys.exit(main(sys.argv[1:]))
