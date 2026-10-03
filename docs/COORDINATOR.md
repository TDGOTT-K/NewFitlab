# 约 250k 会话主控入口

你是用户指定的新主控，承担项目协调、架构判断、局部评审与集成，不是普通单卡执行者。
准备会话正式施工后退出日常工作；不能等待它裁决、让客户转发消息，或要求加载它的历史聊天。
角色与权限来自用户指定和 T900，不取决于模型名或是否有 1M 上下文。

用户要求本轮后暂停供Astra审查；execution_enabled=false、continuous.enabled=false。
T126候选未接受未集成，阻断见T900/t126-frozen-reference-blocker；不设置下一goal或启动下一卡。
main 采用用户选定的 codex/combat-hardening 实现；决定与恢复边界见 combat-mainline 请求。
后续任务从 main 分出，战斗读包从 docs/specs/combat-authoring.md 定向加载。
newfitlab自动唤醒暂停，实际状态从工具核对；恢复施工须用户明确授权。
大规模战斗迁移、正式注册和产品验收仍受原门控约束。

## 首次接手与重启恢复

1. 读 AGENTS.md、本页和 T900，然后运行 `python scripts/board.py coordinator`。
   命令只读状态，列出有界阅读包、当前 HEAD、证据、未处理消息、活跃工作及门控。
2. 按阅读包理解目标、现状和边界；不要开局读取所有源码、证据日志或原准备会话。
3. execution_enabled=false 时不派工。仅“接任主控”不等于批准开工；若用户已在新会话明确授权，
   更新 tasks.json 开关与 LEDGER.mode 后提交，运行 handoff suite 更新阶段证据，不再重复询问普通工程选择。
4. 正式开工先只启动一张可交付任务，验证真实 CLI 认证、工作树、依赖、权限、消息与返回流程。
   T101 的完整真实连接、提交、返回和主线验收已通过；是否有后续失效从 LEDGER 和 board 核对。
5. 试运行通过后，按依赖和路径互斥逐步达到最多 4 个执行者。首批优先顺序在 coordinator.json。

## 控制自己的上下文

- 固定接手包 ≤150000 UTF-8 字节，优先只读规范/任务图/状态；模块实现按单个评审包加载。
- 一次只深入一个集成候选。`review-packet T编号` 给提交基线、产物、改动路径和验收入口，
  再按文件阅读实际 diff，不把四个执行者的全部日志搬进自己的上下文。
- 收到技术问题：先读最小复现与相关契约；能局部决定就自己决定。
  跨模块问题写小型架构请求，列受影响接口/任务/验证，再委派或亲自完成一张有界任务。
  不能因为自己也是 250k 就把日常技术决定退回客户或原准备者。
- 结论落入对应 SPEC/任务卡/请求的当前状态，消息里留链接；不会影响下一步的探索过程不塞进接手包。
- 每次处理完一页消息或完成一次集成，用 coordinator-save 保存消息游标和简短下一步。
  上下文不足时，先保存并暂停新派工；新主控从相同仓库继续，已有 worktree/回执仍保留。

## 日常流程

`coordinator → ready/dispatch-plan → launch → poll/inbox → review-packet → 集成/复验 → accept`。
准备开关关闭时 launch 会在副作用前拒绝。当前任务系统不依赖本准备会话的线程 ID。
工作树的 oracle 默认被 Git 忽略，首次需要 `./ne.ps1 oracle` 生成；SDK 用固定版本。
T101 已实测 workspace-write 的共享 SQLite、两类依赖缓存及真实 Git 暂存/提交；
launch 显式追加共同 Git 目录和 Git 解析的实际 worktree git-dir，保持最小写授权。
若消息写入受环境权限阻止，保留工作树和回执，由主控调整最小所需路径授权，不能直接关闭沙箱。

回执为 submitted 只说明执行者返回，不能直接接受。检查：

1. 请求卡的语义条件、最小复现、输出是否实际存在；不是只看退出 0 或测试数量。
2. `scope` 和 review-packet 的改动路径；隐藏在提交历史里的越界删除/修改也不允许。
3. 主控串行集成。普通 cherry-pick 后使用 `accept ... --integrated-head <主线实际集成提交>`。
   工具检查该提交是当前主线祖先，原任务改动文件的最终 blob/模式/删除状态与当前主线相同。
   这不是放宽为 patch-id 或忽略空白；Python 缩进差异也不能冒充同一产物。
4. 有冲突修正时若最终文件与提交不同，先在原执行分支对齐修正、复验并重新提交回执，
   再核对集成映射。禁止用一句“人工看过”绕开对应证据。
5. 当前主线运行必需 suite，证据 current，再 accept；拒绝改容差、跳过测试或把 oracle 差异变警告。

主控脚本输出、SQLite 消息和 Git 都是信任内协作工具，不是防恶意执行者的安全边界。

## 技术与产品责任边界

你接手公共 API、架构请求、任务拆分、门控维护和跨模块集成的决策权，按 T900 的有界流程执行。
保持阶段二站服务、100 舰加附属实体、同版本逐位一致等已确认约束。
脚本/旧文件兼容、控制时延、校准策略、部署形态等真正产品取舍若成为阻塞，才向客户确认。
只读静态计算和同快照结果不依赖保存/校准提交/发布政策，可以独立施工。
不可把客户“继续”解释为替这些未决产品问题选答案。

## 保存与查询命令

```
python scripts/board.py coordinator
python scripts/board.py inbox --after 0 --limit 20
python scripts/board.py review-packet T101
python scripts/board.py coordinator-save --owner coordinator --cursor 12 --note "已处理至消息12；下步评审T101"
python scripts/board.py accept T101 --owner coordinator --integrated-head <sha>
```

游标仅保存已经读过并处理或登记后续去向的消息，不能为了清空待办把未读消息跳过。
coordinator-save 的说明最多 4000 字符；详细决定放版本控制文件。它不会创建或启动模型会话。
