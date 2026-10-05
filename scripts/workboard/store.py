"""SQLite transactions fence claims and keep messages outside shared source files."""
import json
import sqlite3
import time
from contextlib import contextmanager
from pathlib import Path

from .model import AssetDiscovery, fingerprint, git, machine_files, overlaps, read_json
from .evidence import catalog
from .integration import verify_integration
from .dependencies import resolve, require_declared_closed, require_unheld


class Board:
    def __init__(self, root, path=None):
        self.root = Path(root).resolve()
        if path is None:
            common = Path(git(root, "rev-parse", "--git-common-dir"))
            if not common.is_absolute():
                common = self.root / common
            path = common / "workboard.sqlite3"
        self.path = Path(path)
        self.path.parent.mkdir(parents=True, exist_ok=True)
        self.db = sqlite3.connect(self.path, timeout=10, isolation_level=None)
        self.db.row_factory = sqlite3.Row
        self.db.executescript("""
            CREATE TABLE IF NOT EXISTS claims (
              task TEXT PRIMARY KEY, owner TEXT, epoch INTEGER, state TEXT, expires REAL,
              details TEXT NOT NULL DEFAULT '{}');
            CREATE TABLE IF NOT EXISTS messages (
              seq INTEGER PRIMARY KEY AUTOINCREMENT, task TEXT, author TEXT, kind TEXT,
              body TEXT, created REAL);
            CREATE TABLE IF NOT EXISTS acceptances (
              task TEXT PRIMARY KEY, reviewer TEXT, head TEXT, stamp TEXT, evidence TEXT, created REAL);
            CREATE TABLE IF NOT EXISTS coordinator (
              singleton INTEGER PRIMARY KEY CHECK(singleton=1), owner TEXT, cursor INTEGER,
              note TEXT, head TEXT, updated REAL);
            CREATE TABLE IF NOT EXISTS candidates (
              task TEXT PRIMARY KEY, id TEXT, head TEXT, reviewer TEXT, details TEXT, created REAL);
            CREATE TABLE IF NOT EXISTS dependency_changes (
              id TEXT PRIMARY KEY, provider TEXT, paths TEXT, reason TEXT, reviewer TEXT,
              created REAL, resolved TEXT);
            CREATE TABLE IF NOT EXISTS work_holds (
              task TEXT, epoch INTEGER, change_id TEXT, reason TEXT, created REAL,
              PRIMARY KEY(task,epoch,change_id));
            CREATE TABLE IF NOT EXISTS submission_times (
              task TEXT, epoch INTEGER, submitted REAL, PRIMARY KEY(task,epoch));
        """)

    def close(self):
        self.db.close()

    @contextmanager
    def transaction(self):
        self.db.execute("BEGIN IMMEDIATE")
        try:
            yield
            self.db.execute("COMMIT")
        except BaseException:
            self.db.execute("ROLLBACK")
            raise

    def claims(self):
        return {row["task"]: dict(row) for row in self.db.execute("SELECT * FROM claims ORDER BY task")}

    def input_stamp(self, task, *, discovery=None):
        machine = task.get("machine_read", [])
        assets = machine_files(self.root, task, discovery=discovery)
        scopes = task["read"] + task["write"] + [task["card"]] + machine + assets
        stamp = fingerprint(self.root, scopes, discovery=discovery)
        if machine:
            stamp["machine_read"] = machine
        return stamp

    def accepted(self, tasks, plan=None, *, evidence=None, discovery=None):
        if discovery is not None:
            discovery.check_root(self.root)
        result = {}
        if evidence is None:
            evidence = catalog(self.root, plan["suites"], discovery=discovery) if plan else []
        by_id = {item["id"]: item for item in evidence}
        rows = self.db.execute("SELECT * FROM acceptances ORDER BY task").fetchall()
        for row in rows:
            task = tasks.get(row["task"])
            if task:
                proof = json.loads(row["evidence"])
                proofs_current = not plan or all(by_id.get(key, {}).get("current", False) for key in proof)
                if plan:
                    proofs_current = proofs_current and all(any(by_id.get(key, {}).get("suite") == suite
                        and by_id.get(key, {}).get("current") for key in proof) for suite in task["suites"])
                stamp = None
                if proofs_current:
                    try:
                        stamp = (self.input_stamp(task) if discovery is None
                                 else self.input_stamp(task, discovery=discovery))
                    except ValueError:
                        stamp = None
                result[row["task"]] = {"current": stamp is not None and stamp == json.loads(row["stamp"])
                                       and proofs_current,
                                       "head": row["head"], "reviewer": row["reviewer"],
                                       "evidence": json.loads(row["evidence"])}
        ledger = self.root / "LEDGER.json"
        if plan and ledger.is_file():
            for item in read_json(ledger).get("preparation", []):
                task = tasks.get(item["id"])
                if not task or task["kind"] != "preparation" or item["state"] != "verified":
                    continue
                current = all(any(e["suite"] == s and e["current"] for e in evidence) for s in task["suites"])
                result[item["id"]] = {"current": current, "reviewer": "preparation owner; no independent review",
                                      "head": None, "evidence": [e["id"] for e in evidence if e["current"]]}
        return result

    def ready(self, plan, tasks, *, accepted=None, claims=None, construction=None):
        claims = self.claims() if claims is None else claims
        accepted = self.accepted(tasks, plan) if accepted is None else accepted
        active = [tasks[key] for key, claim in claims.items()
                  if key in tasks and claim["state"] in ("running", "submitted", "blocked")]
        ready = []
        for task in tasks.values():
            if task.get("lifecycle") == "historical":
                continue
            if task["kind"] == "execution" and not plan["execution_enabled"]:
                continue
            if claims.get(task["id"], {}).get("state") in ("running", "submitted", "blocked"):
                continue
            # Stale evidence requires revalidation, not a second implementation of accepted work.
            if claims.get(task["id"], {}).get("state") == "accepted":
                continue
            if accepted.get(task["id"], {}).get("current"):
                continue
            availability = construction.get(task["id"]) if construction is not None else None
            availability = availability if availability is not None else resolve(self, task, accepted)
            if task.get("gate") or not availability["ready"]:
                continue
            # Submitted upstream checkpoints may be consumed in another checkout. Concurrent writers remain fenced.
            writers = [t for t in active if claims[t["id"]]["state"] != "submitted"
                       or not self.db.execute("SELECT 1 FROM candidates WHERE task=?", (t["id"],)).fetchone()]
            if any(overlaps(a, b) for other in writers for a in other["write"] for b in task["write"]):
                continue
            ready.append(task["id"])
        return ready

    def claim(self, plan, tasks, task_id, owner, seconds=3600):
        if seconds <= 0 or seconds > 86400:
            raise ValueError("lease must be 1..86400 seconds")
        with self.transaction():
            running = sum(c["state"] == "running" for c in self.claims().values())
            if running >= plan.get("max_workers", 4):
                raise ValueError("configured worker limit reached")
            accepted = self.claim_acceptances(plan, tasks, task_id)
            if task_id not in self.ready(plan, tasks, accepted=accepted):
                raise ValueError("task is gated, dependent, accepted, or its paths are claimed")
            prior = self.claims().get(task_id)
            epoch = 1 if prior is None else prior["epoch"] + 1
            pins = resolve(self, tasks[task_id], accepted)["pins"]
            details = {"dependency_pins": pins} if tasks[task_id].get("consumes") else {}
            self.db.execute("INSERT OR REPLACE INTO claims VALUES (?,?,?,?,?,?)",
                            (task_id, owner, epoch, "running", time.time() + seconds, json.dumps(details)))
        return {"task": task_id, "owner": owner, "epoch": epoch}

    def claim_acceptances(self, plan, tasks, task_id):
        if task_id not in tasks:
            raise ValueError("task is gated, dependent, accepted, or its paths are claimed")
        names = {task_id, *tasks[task_id]["depends"]}
        relevant = {name: tasks[name] for name in names}
        result_ids = set()
        for row in self.db.execute("SELECT task, evidence FROM acceptances"):
            if row["task"] in names:
                result_ids.update(json.loads(row["evidence"]))
        # Verified preparation uses the global current-suite fallback in accepted().
        if any(task["kind"] == "preparation" for task in relevant.values()):
            result_ids = None
        with AssetDiscovery(self.root) as discovery:
            evidence = catalog(self.root, plan["suites"], discovery=discovery, result_ids=result_ids)
            return self.accepted(relevant, plan, evidence=evidence, discovery=discovery)

    def require_owner(self, task_id, owner, epoch):
        row = self.claims().get(task_id)
        if row is None or row["owner"] != owner or row["epoch"] != epoch:
            raise ValueError("stale claim token or wrong owner")
        if row["expires"] <= time.time() or row["state"] != "running":
            raise ValueError("lease expired or task is not running; coordinator must recover it")

    def heartbeat(self, task_id, owner, epoch):
        with self.transaction():
            self.require_owner(task_id, owner, epoch)
            self.db.execute("UPDATE claims SET expires=? WHERE task=?", (time.time() + 3600, task_id))

    def submit(self, task_id, owner, epoch, details):
        with self.transaction():
            self.require_owner(task_id, owner, epoch)
            require_unheld(self, task_id, epoch)
            request = json.loads(self.claims()[task_id]["details"])
            if "claim" in request and "command" in request:
                head = details.get("head") if isinstance(details, dict) else None
                if not isinstance(head, str) or not head.strip():
                    raise ValueError("launched submission requires an explicit nonempty head")
                for key, value in request.items():
                    if key in details and json.dumps(details[key], sort_keys=True) != json.dumps(value, sort_keys=True):
                        raise ValueError("submission conflicts with launch identity: " + key)
                details = {**details, **request}
            elif request.get("dependency_pins") is not None:
                details = {**details, "dependency_pins": request["dependency_pins"]}
            self.db.execute("INSERT OR REPLACE INTO submission_times VALUES (?,?,?)",
                            (task_id, epoch, time.time()))
            self.db.execute("UPDATE claims SET state='submitted', details=? WHERE task=?",
                            (json.dumps(details, ensure_ascii=False), task_id))

    def recover(self, task_id, coordinator, reason):
        # No automatic expiry reassignment: an old worker may still be writing its checkout.
        if not reason.strip():
            raise ValueError("recovery needs termination/worktree inspection evidence")
        with self.transaction():
            row = self.claims().get(task_id)
            if row is None:
                raise ValueError("unknown claim")
            self.db.execute("UPDATE claims SET state='released', epoch=epoch+1 WHERE task=?", (task_id,))
            self.message(task_id, coordinator, "recovery", reason)

    def message(self, task_id, author, kind, body):
        if kind not in ("question", "decision", "handoff", "blocker", "recovery"):
            raise ValueError("unknown message kind")
        self.db.execute("INSERT INTO messages(task,author,kind,body,created) VALUES (?,?,?,?,?)",
                        (task_id, author, kind, body, time.time()))

    def inbox(self, after=0, limit=1000):
        if after < 0 or not 1 <= limit <= 1000:
            raise ValueError("invalid inbox cursor or page size")
        return [dict(row) for row in self.db.execute("SELECT * FROM messages WHERE seq>? ORDER BY seq LIMIT ?",
                                                    (after, limit))]

    def coordinator_state(self):
        row = self.db.execute("SELECT * FROM coordinator WHERE singleton=1").fetchone()
        return dict(row) if row else {"owner": None, "cursor": 0, "note": "", "head": None}

    def checkpoint_coordinator(self, owner, cursor, note):
        if len(note) > 4000:
            raise ValueError("coordinator note exceeds 4000 characters; move detailed decisions into task requests")
        with self.transaction():
            last = self.db.execute("SELECT COALESCE(MAX(seq),0) FROM messages").fetchone()[0]
            if not 0 <= cursor <= last:
                raise ValueError("cannot acknowledge messages that do not exist")
            self.db.execute("INSERT OR REPLACE INTO coordinator VALUES (1,?,?,?,?,?)",
                            (owner, cursor, note, git(self.root, "rev-parse", "HEAD"), time.time()))
        return self.coordinator_state()

    def accept(self, task, reviewer, evidence, integrated_head=None):
        with self.transaction():
            row = self.claims().get(task["id"])
            if row is None or row["state"] not in ("submitted", "accepted") or row["owner"] == reviewer:
                raise ValueError("acceptance requires submitted work and a separate reviewer identity")
            details = json.loads(row["details"])
            ao = details.get("ao_submission", {})
            if reviewer in (ao.get("producer"), ao.get("tester")):
                raise ValueError("AO acceptance requires a reviewer separate from production and testing")
            if ao:
                raise ValueError("AO deliveries require accept-batch for transactional evidence validation")
            require_unheld(self, task["id"], row["epoch"])
            require_declared_closed(self, task, details)
            if "head" not in details:
                raise ValueError("submission has no committed head")
            if details.get("base") == details["head"]:
                raise ValueError("worker returned without a new commit")
            if any(not (self.root / path).is_file() for path in task.get("outputs", [])):
                raise ValueError("required task output missing from integrated checkout")
            git(self.root, "diff", "--quiet", "HEAD")
            mapping = verify_integration(self.root, task, details, integrated_head)
            details["integration"] = mapping
            self.record_acceptance(task, reviewer, evidence, details)

    def record_acceptance(self, task, reviewer, evidence, details):
        """Store a validated final decision inside the caller's acceptance transaction."""
        self.db.execute("UPDATE claims SET details=? WHERE task=?", (json.dumps(details), task["id"]))
        stamp = self.input_stamp(task)
        self.db.execute("INSERT OR REPLACE INTO acceptances VALUES (?,?,?,?,?,?)",
                        (task["id"], reviewer, git(self.root, "rev-parse", "HEAD"), json.dumps(stamp),
                         json.dumps(evidence), time.time()))
        self.db.execute("UPDATE claims SET state='accepted' WHERE task=?", (task["id"],))
