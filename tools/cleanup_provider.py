"""One provider page per bounded helper; cursors live only inside the calling cleanup pass."""
import asyncio
import json
import subprocess
import time


async def read_query(arguments, deadline, usage, read_limit):
    # Both pipes share a precharged allowance. No unbounded communicate/ReadToEnd buffer.
    process = None
    creation = None
    async def drain(stream):
        chunks = []
        while True:
            size = min(65536, read_limit - usage["ReadBytes"])
            if size <= 0:
                raise ValueError("Provider pipe read allowance exhausted")
            usage["ReadBytes"] += size
            data = await stream.read(size)
            # Charge a one-byte EOF sentinel, not a free read after the last data byte.
            usage["ReadBytes"] -= size - max(1, len(data))
            if not data:
                return b"".join(chunks)
            chunks.append(data)
    try:
        remaining = min(10, deadline - time.monotonic())
        if remaining <= 0:
            raise TimeoutError("Provider deadline expired before start")
        # Startup, both drains, exit and termination share this original request deadline.
        end = time.monotonic() + remaining
        creation = asyncio.create_task(asyncio.create_subprocess_exec(
            "gh", "api", *arguments, stdout=asyncio.subprocess.PIPE, stderr=asyncio.subprocess.PIPE,
            creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0)))
        process = await asyncio.wait_for(asyncio.shield(creation), max(0, end - time.monotonic()))
        output, errors, code = await asyncio.wait_for(
            asyncio.gather(drain(process.stdout), drain(process.stderr), process.wait()),
            max(0, end - time.monotonic()))
        if code:
            raise ValueError("Provider request failed: " + errors.decode("utf-8", errors="replace"))
        return json.loads(output)
    finally:
        if process is None and creation is not None:
            # Preserve the owned startup task on request timeout so its handle can still be stopped.
            process = await asyncio.wait_for(asyncio.shield(creation), max(0, deadline - time.monotonic()))
        if process is not None and process.returncode is None:
            process.kill()
            # Stop/exit observation may use only the caller's original remaining <=15s, no added grace.
            await asyncio.wait_for(process.wait(), max(0, deadline - time.monotonic()))


def connection_arguments(task):
    owner, name = task["Repo"].split("/")
    kind = task["Collection"]
    reviews = ("reviews(first:100){nodes{url body comments(first:100){nodes{url body}pageInfo{hasNextPage}}}"
               "pageInfo{hasNextPage}}") if kind == "pullRequests" else ""
    query = ("query($owner:String!,$name:String!,$after:String){repository(owner:$owner,name:$name){"
             + kind + "(states:OPEN,first:20,after:$after){nodes{number url title body "
             "comments(first:100){nodes{url body}pageInfo{hasNextPage}} " + reviews
             + "}pageInfo{hasNextPage endCursor}}}}")
    fields = ["graphql", "-f", "query=" + query, "-f", "owner=" + owner, "-f", "name=" + name]
    if task.get("After"):
        fields.extend(["-f", "after=" + task["After"]])
    return fields


def page_records(task, payload):
    """Return this complete page and its exact pending requests, never a truncated negative proof."""
    refs, pending = [], []
    if task["Kind"] == "discussion":
        refs = [{"Source": c["html_url"], "Text": c["body"] or ""} for c in payload]
        if len(payload) == 100:
            pending.append(dict(task, Page=task["Page"] + 1))
        return refs, pending
    if payload.get("errors"):
        raise ValueError("Incomplete provider connection")
    connection = payload["data"]["repository"][task["Collection"]]
    for record in connection["nodes"]:
        refs.extend({"Source": record["url"], "Text": record[key] or ""} for key in ("title", "body"))
        discussion = record["comments"]
        reviews = (record["reviews"] if task["Collection"] == "pullRequests" else
                   {"nodes": [], "pageInfo": {"hasNextPage": False}})
        overflow = discussion["pageInfo"]["hasNextPage"] or reviews["pageInfo"]["hasNextPage"]
        overflow |= any(r["comments"]["pageInfo"]["hasNextPage"] for r in reviews["nodes"])
        # Consume included references immediately even when further pages are necessary.
        refs.extend({"Source": c["url"], "Text": c["body"] or ""} for c in discussion["nodes"])
        for review in reviews["nodes"]:
            refs.append({"Source": review["url"], "Text": review["body"] or ""})
            refs.extend({"Source": c["url"], "Text": c["body"] or ""} for c in review["comments"]["nodes"])
        if overflow:
            routes = [f"issues/{record['number']}/comments"]
            if task["Collection"] == "pullRequests":
                routes += [f"pulls/{record['number']}/{kind}" for kind in ("reviews", "comments")]
            pending.extend({"Kind": "discussion", "Route": f"repos/{task['Repo']}/{route}", "Page": 1}
                           for route in routes)
    if connection["pageInfo"]["hasNextPage"]:
        after = connection["pageInfo"]["endCursor"]
        if not after or after == task.get("After"):
            raise ValueError("Provider cursor made no progress")
        pending.append(dict(task, After=after))
    return refs, pending


def count_entries(value, usage, maximum):
    if isinstance(value, dict):
        children = value.values()
    elif isinstance(value, list):
        children = value
    else:
        return
    for child in children:
        if usage["Entries"] >= maximum:
            raise ValueError("Provider scan allowance exhausted")
        usage["Entries"] += 1
        count_entries(child, usage, maximum)


def provider_step(request, repositories, ownership, referenced, fetch=None, clock=time.monotonic):
    """A receipt grants progress only. The parent reserves usage before launching each helper."""
    usage = {"ApiCalls": 0, "Entries": 0, "ReadBytes": 0}
    receipt = {"PassId": request["PassId"], "Candidate": request["Candidate"], "State": "pending",
               "Step": request["Step"], "Complete": False, "Cursor": None, "Usage": usage, "StopParent": False}
    deadline = clock() + min(15, request["DeadlineUtcMs"] / 1000 - time.time())
    try:
        if deadline <= clock():
            raise TimeoutError("Provider caller deadline expired")
        cursor = request.get("Cursor")
        if cursor is None:
            count_entries(request["Snapshot"], usage, request["MaxEntries"])
            repos = repositories(request["StatePath"])
            count_entries(repos, usage, request["MaxEntries"])
            owner = ownership(request["Candidate"], request["Snapshot"], repos)
            if isinstance(owner, dict):
                receipt.update(owner, Complete=True)
                return receipt
            repo, issues = owner
            work = [{"Kind": "owner", "Route": f"repos/{repo}/issues/{issue}"} for issue in issues]
            work += [{"Kind": "connection", "Repo": source, "Collection": kind}
                     for source in sorted(set(repos.values())) for kind in ("issues", "pullRequests")]
        else:
            if cursor["PassId"] != request["PassId"] or cursor["Candidate"] != request["Candidate"]:
                raise ValueError("Cursor belongs to another pass/candidate")
            work = cursor["Work"]
        task, rest = work[0], work[1:]
        if request["MaxCalls"] < 1 or deadline <= clock():
            raise TimeoutError("Provider parent API/time allowance exhausted")
        usage["ApiCalls"] = 1
        arguments = (connection_arguments(task) if task["Kind"] == "connection" else
                     [task["Route"] + (f"?per_page=100&page={task['Page']}"
                                        if task["Kind"] == "discussion" else "")])
        payload = (fetch(arguments, deadline, usage, request["MaxReadBytes"]) if fetch else
                   asyncio.run(read_query(arguments, deadline, usage, request["MaxReadBytes"])))
        count_entries(payload, usage, request["MaxEntries"])
        if deadline <= clock():
            raise TimeoutError("Provider page completed after caller deadline")
        if task["Kind"] == "owner":
            state = "unknown-owner" if "pull_request" in payload else (
                "open-issue" if payload["state"] != "closed" else None)
            refs, pending = [], []
        else:
            refs, pending = page_records(task, payload)
            state = "protected" if referenced(request["Candidate"], refs) else None
        work = pending + rest
        if state or not work:
            receipt.update(State=state or "closed-owner", Complete=True)
        else:
            receipt["Cursor"] = {"PassId": request["PassId"], "Candidate": request["Candidate"], "Work": work}
        return receipt
    except (TimeoutError, asyncio.TimeoutError, OSError, ValueError, KeyError, TypeError, IndexError) as error:
        # An incomplete pipe/page/ledger is never a zero-use receipt or a resumable negative proof.
        receipt.update(Usage=None, StopParent=True, Detail=str(error))
        return receipt
