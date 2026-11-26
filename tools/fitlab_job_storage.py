"""Single-host CI admission for the two FitLab repositories (Windows)."""
import argparse
import contextlib
import ctypes as ct
from ctypes import wintypes as wt
import json
import msvcrt
import os
from pathlib import Path
import re
import shutil
import subprocess
import time

ROOT = Path("D:/FitLabData")
ACTIVE = ROOT / "active"
LEASE = ROOT / "ci-lease.json"
CHECKOUT = {"NewFitlab": Path("D:/AI/ar/_work/NewFitlab/NewFitlab"),
            "NewFitLabGui": Path("D:/AI/ar-gui/_work/NewFitLabGui/NewFitLabGui")}
LIMIT = 10_000_000_000
RESERVE = 1_000_000_000

def ordinary(path):
    for part in (*reversed(path.parents), path):
        if os.path.lexists(part) and part.lstat().st_file_attributes & 1024:
            raise ValueError(f"Linked storage path: {part}")

def size(path):
    if not path.exists():
        return 0
    ordinary(path)
    total = 0
    todo = [path]
    while todo:
        with os.scandir(todo.pop()) as entries:
            for entry in entries:
                try:
                    s = entry.stat(follow_symlinks=False)
                    if s.st_file_attributes & 1024:
                        continue  # Linked inputs are not owned by this run.
                    if entry.is_dir(follow_symlinks=False):
                        todo.append(entry.path)
                    else:
                        total += s.st_size
                except FileNotFoundError:
                    continue
    return total

@contextlib.contextmanager
def locked():
    ordinary(ROOT)
    ROOT.mkdir(exist_ok=True)
    with (ROOT / "ci-lock").open("a+b") as f:
        f.seek(0)
        msvcrt.locking(f.fileno(), msvcrt.LK_LOCK, 1)
        try:
            yield
        finally:
            f.seek(0)
            msvcrt.locking(f.fileno(), msvcrt.LK_UNLCK, 1)

def worker():
    cmd = """$i=$PID; while ($i) {
      $p=Get-CimInstance Win32_Process -Filter "ProcessId=$i" -ErrorAction Stop
      if (!$p) {break}
      if ($p.Name -eq 'Runner.Worker.exe') {$p.ProcessId; break}
      $i=$p.ParentProcessId
    }"""
    return int(subprocess.check_output(["powershell","-NoProfile","-Command",cmd],text=True,timeout=20).strip())

def stamp(pid):
    kernel=ct.WinDLL("kernel32",use_last_error=True)
    kernel.OpenProcess.restype=wt.HANDLE
    h=kernel.OpenProcess(0x1000,False,pid)
    if not h:
        if ct.get_last_error()==87:
            return None
        raise ct.WinError(ct.get_last_error())
    h=wt.HANDLE(h)
    try:
        fields=[wt.FILETIME() for _ in range(4)]
        if not kernel.GetProcessTimes(h,*(ct.byref(f) for f in fields)):
            raise ct.WinError(ct.get_last_error())
        return (fields[0].dwHighDateTime<<32)+fields[0].dwLowDateTime
    finally:
        kernel.CloseHandle(h)

def relocate(key, category):
    if re.fullmatch(r"worker-[0-9a-f]{32}",key):
        src,dest=ROOT/"local-active"/key,ROOT/category/key
        ordinary(src);ordinary(dest)
        if src.exists():
            dest.parent.mkdir(exist_ok=True)
            src.rename(dest)
        return
    if not re.fullmatch(r'(NewFitlab|NewFitLabGui)-[1-9]\d*-[1-9]\d*',key):
        raise ValueError("Invalid local lease")
    src=ACTIVE/key
    dest=ROOT/category/key
    ordinary(src)
    ordinary(dest)
    if key.startswith("NewFitLabGui-") and src.is_dir():
        # Checkout clean would otherwise erase the only copy after an interrupted capture.
        work = CHECKOUT["NewFitLabGui"]
        verified=(src/"review-complete").is_file()
        archive=ROOT/"cold"/key if verified and category=="held" else src
        for rel in ("test-results","output/review-evidence"):
            source, target = work/rel, archive/"checkout"/rel
            ordinary(source)
            ordinary(target)
            if source.is_dir():
                target.parent.mkdir(parents=True,exist_ok=True)
                source.rename(target)
    if src.exists():
        dest.parent.mkdir(exist_ok=True)
        src.rename(dest)

def cleaning():
    path=ROOT/"manual-clean.json"
    if not path.exists():return False
    marker=json.loads(path.read_text())
    return stamp(marker["pid"])==marker["created"]

def admit(repo):
    if cleaning():raise RuntimeError("Manual disk reclamation is still running.")
    if shutil.disk_usage("C:/").free < 4_000_000_000:
        raise RuntimeError("C: below 4 GB operating headroom; waiting for manual reclamation.")
    total=size(ACTIVE)+size(ROOT/"review")+size(ROOT/"local-active")
    for checkout in CHECKOUT.values():
        total+=size(checkout)+size(checkout.parent.parent/"_temp")
    print(f"Active CI, checkouts, local scratch and retained review bytes: {total}/{LIMIT}",flush=True)
    if total>LIMIT-RESERVE:
        raise RuntimeError("Active data budget exhausted. Preserve evidence and close or reclaim completed work.")
    if shutil.disk_usage("D:/").free < 10*1024**3:
        raise RuntimeError("D: operating headroom is below 10 GiB; manual reclamation required.")

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("action",choices=["open","check","close"])
    parser.add_argument("--status",choices=["success","failure","cancelled","skipped"],default="failure")
    args=parser.parse_args()
    repo=os.environ["GITHUB_REPOSITORY"].split("/")[-1]
    checkout=CHECKOUT[repo]
    if checkout!=Path(os.environ["GITHUB_WORKSPACE"]):
        raise ValueError("Unexpected runner checkout")
    run=os.environ["GITHUB_RUN_ID"]; attempt=os.environ["GITHUB_RUN_ATTEMPT"]
    key=f"{repo}-{run}-{attempt}"
    if not all(re.fullmatch(r"[1-9]\d*",x) for x in (run,attempt)):
        raise ValueError("Invalid run identity")
    pid=worker()
    owner={"key":key,"pid":pid,"created":stamp(pid)}
    if not owner["created"]: raise RuntimeError("Runner worker exited")
    deadline=time.monotonic()+30*60
    while True:
        with locked():
            prior=json.loads(LEASE.read_text()) if LEASE.exists() else None
            if args.action in ("close","check"):
                if owner!=prior:raise RuntimeError("Job does not own this lease")
                if args.action=="check":admit(repo);return
                try:
                    admit(repo)
                finally:
                    relocate(key,"cold" if args.status=="success" else "held")
                    LEASE.unlink()
                return
            if prior and stamp(prior["pid"])!=prior["created"]:
                # Interrupted jobs might contain unique diagnostics.
                relocate(prior["key"],"held")
                LEASE.unlink()
                prior=None
            if prior is None:
                admit(repo)
                active=ACTIVE/key
                ordinary(active)
                active.mkdir(parents=True,exist_ok=False)
                tmp=LEASE.with_suffix(".new")
                tmp.write_text(json.dumps(owner))
                os.replace(tmp,LEASE)
                temp=active/"temp"
                temp.mkdir()
                with open(os.environ["GITHUB_ENV"],"a",encoding="utf-8") as env:
                    if repo=="NewFitLabGui":
                        for k in ("TEMP","TMP","TMPDIR"):print(f"{k}={temp}",file=env)
                    print(f"FITLAB_JOB_ROOT={active}",file=env)
                return
        if time.monotonic()>=deadline:raise RuntimeError("Timed out waiting for other FitLab CI job")
        time.sleep(4)

if __name__=="__main__":
    main()
