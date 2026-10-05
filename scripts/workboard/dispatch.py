"""Opt-in Codex CLI transport. Main coordinator, not the customer, reviews and integrates returned work."""
import hashlib
import json
import shutil
import subprocess
import sys
import time
from pathlib import Path

from .model import contains, git, packet, read_json, write_json
from .integration import changed_paths
from .environment import prepare_environment
from .dependencies import resolve, same_product_contract, snapshot
from .resume_dependencies import dependency_source_extensions
from .resume_contracts import suite_source_extensions


WORKER_MODEL = "gpt-6.1-sol"
WORKER_REASONING_EFFORT = "high"


def seed_dependencies(root, worktree):
    source = Path(root) / ".tools" / "worker-dependency-packages"
    if not source.is_dir():
        return None
    destination = worktree / ".tools" / "nuget-packages"
    copied = not destination.exists()
    if copied:
        shutil.copytree(source, destination)
    return {"source": str(source.resolve()), "copied": copied}


def resumed_checkout(root, board, task, plan):
    task_id = task["id"]
    prior = board.claims().get(task_id)
    if not prior or prior["state"] != "released":
        raise ValueError("resume requires coordinator recovery of a stopped worker")
    details = json.loads(prior["details"])
    previous = task_id + "-" + str(details["claim"]["epoch"])
    run = board.path.parent / "workboard-runs" / previous
    if not (run / "exit.json").is_file():
        raise ValueError("resume requires the previous worker exit receipt")
    request = read_json(run / "request.json")
    if any(request[key] != details[key] for key in ("task", "claim", "base", "branch", "worktree")):
        raise ValueError("resume request differs from the recorded claim")
    result = read_json(run / "exit.json")
    if result.get("base") != details["base"] or result.get("worktree") != details["worktree"]:
        raise ValueError("resume exit receipt belongs to another checkout")
    worktree = Path(details["worktree"]).resolve()
    checkout_epoch = details.get("checkout_epoch", details["claim"]["epoch"])
    expected = (Path(root) / ".worktrees" / (task_id + "-" + str(checkout_epoch))).resolve()
    if worktree != expected or details["task"] != task_id:
        raise ValueError("resume checkout does not match the recorded task")
    registered = git(root, "worktree", "list", "--porcelain", "-z").split("\0")
    if not any(p.startswith("worktree ") and Path(p[9:]).resolve() == worktree for p in registered):
        raise ValueError("resume checkout is not a registered worktree")
    frozen = request.get("task_spec")
    suites = request.get("suite_specs")
    if frozen is None:
        old_plan = read_json(worktree / "docs/plan/tasks.json")
        frozen = next(t for t in old_plan["tasks"] if t["id"] == task_id)
        suites = {s: old_plan["suites"][s] for s in frozen["suites"]}
    common_base = git(root, "merge-base", git(worktree, "rev-parse", "HEAD"), "HEAD")
    dependency_extensions = dependency_source_extensions(
        board, request, frozen, task, {t["id"]: t for t in plan["tasks"]}, worktree, common_base)
    comparison = {**task, "depends": frozen["depends"]} if dependency_extensions else task
    if not same_product_contract(frozen, comparison):
        raise ValueError("resume task or suite contract changed; coordinator must reconcile it")
    extensions = suite_source_extensions(suites, {s: plan["suites"][s] for s in task["suites"]})
    if git(worktree, "branch", "--show-current") != details["branch"]:
        raise ValueError("resume branch differs from the recorded worker branch")
    common = Path(git(worktree, "rev-parse", "--git-common-dir"))
    if not common.is_absolute():
        common = worktree / common
    if common.resolve() != board.path.parent.resolve():
        raise ValueError("resume checkout belongs to another Git repository")
    git(worktree, "merge-base", "--is-ancestor", details["base"], "HEAD")
    return {**details, "resume_source_extensions": extensions,
            "resume_dependency_extensions": dependency_extensions}


def launch(root, plan, tasks, board, task_id, executable="codex", resume=False):
    if not plan["execution_enabled"]:
        raise ValueError("preparation mode: launching execution sessions is prohibited")
    if tasks[task_id]["kind"] != "execution":
        raise ValueError("only execution cards may be dispatched")
    if git(root, "status", "--porcelain"):
        raise ValueError("commit or resolve main checkout changes before dispatch")
    task = tasks[task_id]
    packet(root, task)
    previous = resumed_checkout(root, board, task, plan) if resume else None
    resume_base = None
    if previous:
        availability = resolve(board, task, board.claim_acceptances(plan, tasks, task_id))
        resume_base = git(root, "merge-base", git(previous["worktree"], "rev-parse", "HEAD"), "HEAD")
        for pin in availability["pins"]:
            if snapshot(root, resume_base, pin["paths"]) != pin["entries"]:
                raise ValueError("retained checkout needs dependency reconciliation before resume; no model started")
            scopes = [":(literal)" + p for p in pin["paths"]]
            dirty = git(previous["worktree"], "diff", "--name-only", "HEAD", "--", *scopes).splitlines()
            dirty += git(previous["worktree"], "ls-files", "--others", "--exclude-standard",
                         "--", *scopes).splitlines()
            if any(not any(contains(s, p) for s in task["write"]) for p in dirty):
                raise ValueError("retained checkout has unreviewed dependency edits outside the consumer write scope")
        delta = changed_paths(root, resume_base, git(previous["worktree"], "rev-parse", "HEAD"))
        if any(not any(contains(scope, p) for scope in task["write"]) for p in delta):
            raise ValueError("rebase retained worker commits onto main; dependency repairs are not worker output")
    owner = "worker-" + task_id
    token = board.claim(plan, tasks, task_id, owner, seconds=86400)
    pins = json.loads(board.claims()[task_id]["details"]).get("dependency_pins", [])
    attempt = task_id + "-" + str(token["epoch"])
    base = resume_base if previous else git(root, "rev-parse", "HEAD")
    worktree = Path(previous["worktree"]) if previous else Path(root) / ".worktrees" / attempt
    branch = previous["branch"] if previous else "codex/" + attempt.lower()
    run_dir = board.path.parent / "workboard-runs" / attempt
    run_dir.mkdir(parents=True, exist_ok=False)
    # Failure after claim remains visible and fenced; coordinator recovers it after inspecting the checkout.
    if previous is None:
        git(root, "worktree", "add", "-b", branch, str(worktree), base)
    git_dir = str(Path(git(worktree, "rev-parse", "--absolute-git-dir")).resolve())
    dependency_seed = seed_dependencies(root, worktree)
    workflow_entry = str((Path(root) / "scripts/board.py").resolve())
    workflow_guide = worktree / ".tools/workflow" / attempt / "WORKFLOW.md"
    guide_source = Path(root) / "docs/WORKFLOW.md"
    if guide_source.is_file():
        workflow_guide.parent.mkdir(parents=True, exist_ok=True)
        workflow_guide.write_bytes(guide_source.read_bytes())
    board_command = ("python '" + workflow_entry.replace("'", "''") + "' --root '"
                     + str(worktree).replace("'", "''") + "'")
    prompt = ("你是本任务的执行者。读取 AGENTS.md 和 " + task["card"] + " 及卡内限定材料。\n"
              "当前任务已由主控认领，不要再次认领或修改任务台账。只修改允许路径。\n"
              "开工先用 board message --kind handoff 报告 cwd、branch、HEAD、git-common-dir，\n"
              "以及实际工具 shell 的 NUGET_PACKAGES 和 NUGET_HTTP_CACHE_PATH；不要只复述此提示。\n"
              "message 的 task 为 " + task_id + "，--owner 为 " + owner + "；确认共享消息写入。\n"
              "然后用 board inbox 读取主控决定；提问后及提交前再次读取 inbox，按决定处理。\n"
              "完成卡内有界验收并提交自己的文件；失败写清最小复现，不降低门槛。\n"
              "生成证据保留在工作树，不纳入源码提交；scope 由主控识别有效生成回执。\n"
              "最终 handoff 记录提交 HEAD、验收证据、已读主控消息序号与遗留问题。\n"
              "依赖缓存 NUGET_PACKAGES 已设为本工作树 .tools/nuget-packages；按固定 SDK/锁文件构建。\n"
              "启用预检时NUGET_HTTP_CACHE_PATH为本树.tools/nuget-http，SDK/锁定还原/参考已预检。\n"
              "轻量编译/定向测试用board probe自主执行，无需窗口批准；完整board verify自动排队。\n"
              "本次采用施工与验收分离协议：先完成生产代码和定向断言，稳定后尽早commit并submit候选。\n"
              "dev-build/dev-test生成开发检查点，不要求每张卡先跑全套dotnet/handoff才能提交。\n"
              "主控集中做稳定组合的完整验收，开发检查不冒充正式接受。当前WORKFLOW优先于旧卡顺序。\n"
              "依赖绑定在request.dependency_pins；候选依赖只允许向前一层，不自行声称已接受。\n"
              "每完成一个小步骤和修改依赖前用board control检查；收到stop保存现场停止。\n"
              "操作规则读" + str(workflow_guide) + "（若存在），原树的旧工作流仅作历史。\n"
              "所有board子命令统一使用当前主控工具入口，避免旧树缺命令：" + board_command + " <子命令>。\n"
              "新建Probe项目有锁文件后用board prepare --project 相对路径预热，无需主控复制或刷新缓存。\n"
              "预检/开发回执不是产品验收，冻结资产不得改写或重建，首失败留证后定位。\n"
              "问题用 python scripts/board.py message 记录，主控处理；不要求用户转发消息。\n"
              "不要启动其他会话，不修改任务卡/门控，不自行集成主分支。\n"
              "执行者模型仅限 gpt-6.1-sol；不得另启或切换到 Astra。\n"
              "你的认领标识：" + json.dumps(token, ensure_ascii=False))
    prompt_path = run_dir / "prompt.txt"
    prompt_path.write_text(prompt, encoding="utf-8")
    shared_write_dir = str(board.path.parent.resolve())
    command = [executable, "exec", "--model", WORKER_MODEL,
               "-c", "model_reasoning_effort=" + json.dumps(WORKER_REASONING_EFFORT),
               "-C", str(worktree), "-s", "workspace-write", "--add-dir", shared_write_dir,
               "--add-dir", git_dir,
               "-c", "sandbox_workspace_write.network_access=true",
               "--json",
               "-o", str(run_dir / "last-message.txt"), "-"]
    request = {"task": task_id, "claim": token, "base": base, "branch": branch,
               "model": WORKER_MODEL, "reasoning_effort": WORKER_REASONING_EFFORT,
               "task_spec": task, "suite_specs": {s: plan["suites"][s] for s in task["suites"]},
               "worktree": str(worktree), "command": command, "prompt": str(prompt_path),
               "workflow_protocol": 2, "dependency_pins": pins, "board_path": str(board.path.resolve()),
               "workflow_entry": workflow_entry,
               "workflow_guide": str(workflow_guide),
               "workflow_guide_sha256": hashlib.sha256(workflow_guide.read_bytes()).hexdigest()
               if workflow_guide.is_file() else None,
               "shared_write_dir": shared_write_dir, "git_dir": git_dir, "dependency_seed": dependency_seed,
               "environment": {"NUGET_PACKAGES": str(worktree / ".tools" / "nuget-packages"),
                               "NUGET_HTTP_CACHE_PATH": str(Path(shared_write_dir) / "workboard-dependency-http")},
               "checkout_epoch": previous.get("checkout_epoch", previous["claim"]["epoch"])
               if previous else token["epoch"],
               "prompt_sha256": hashlib.sha256(prompt.encode()).hexdigest(), "started": time.time(),
               "timeout_seconds": task.get("session_timeout_seconds", 14400)}
    if previous:
        request["resumed_from"] = previous["claim"]["epoch"]
        request["previous_base"] = previous["base"]
        if previous["resume_source_extensions"]:
            request["resume_source_extensions"] = previous["resume_source_extensions"]
        if previous["resume_dependency_extensions"]:
            request["resume_dependency_extensions"] = previous["resume_dependency_extensions"]
    write_json(run_dir / "request.json", request)
    # The actual launch identity is durable before preflight can be interrupted.
    with board.transaction():
        board.db.execute("UPDATE claims SET details=? WHERE task=?", (json.dumps(request), task_id))
    if plan.get("worker_environment"):
        try:
            preflight = prepare_environment(root, worktree, plan["worker_environment"],
                                            output=run_dir / "preflight")
            request["environment"] = preflight["environment"]
            request["preflight"] = {"passed": True, "receipt": str(run_dir / "preflight/result.json")}
            write_json(run_dir / "request.json", request)
        except BaseException as error:
            failure = {"error": str(error), "error_type": type(error).__name__,
                       "cancelled": isinstance(error, KeyboardInterrupt)}
            receipt = run_dir / "preflight/result.json"
            if not receipt.is_file():
                write_json(receipt, {"root": str(worktree.resolve()), "source": str(Path(root).resolve()),
                                    "passed": False, **failure})
            request["preflight"] = {"passed": False, "receipt": str(receipt), **failure}
            write_json(run_dir / "request.json", request)
            with board.transaction():
                board.db.execute("UPDATE claims SET state='blocked',details=? WHERE task=?",
                                 (json.dumps(request), task_id))
            # Resume logic also needs an explicit non-model exit receipt, not an invented model return.
            write_json(run_dir / "exit.json", {"exit_code": 125, "timed_out": False,
                       "worktree": str(worktree), "base": base, "model_started": False, **failure})
            raise
    wrapper = Path(root) / "scripts/worker_process.py"
    options = {"creationflags": subprocess.CREATE_NO_WINDOW} if sys.platform == "win32" else {}
    with (run_dir / "wrapper.log").open("wb") as log:
        process = subprocess.Popen([sys.executable, str(wrapper), str(run_dir)], cwd=root,
                                   stdout=log, stderr=subprocess.STDOUT, **options)
    request["wrapper_pid"] = process.pid
    write_json(run_dir / "request.json", request)
    with board.transaction():
        board.db.execute("UPDATE claims SET details=? WHERE task=?", (json.dumps(request), task_id))
    return request


def poll(board, task_id):
    claim = board.claims()[task_id]
    details = json.loads(claim["details"])
    run_dir = board.path.parent / "workboard-runs" / (task_id + "-" + str(claim["epoch"]))
    result_path = run_dir / "exit.json"
    if result_path.is_file():
        result = read_json(result_path)
        details["head"] = git(Path(details["worktree"]), "rev-parse", "HEAD")
        if claim["state"] == "running":
            succeeded = result["exit_code"] == 0 and not result.get("timed_out") and not result.get("error")
            state = "submitted" if succeeded else "blocked"
            with board.transaction():
                board.db.execute("UPDATE claims SET state=?,details=? WHERE task=?",
                                 (state, json.dumps({**details, "result": result}), task_id))
        return {"state": "returned", "result": result, "details": details}
    return {"state": claim["state"], "expired": claim["expires"] <= time.time(), "details": details}
