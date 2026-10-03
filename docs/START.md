# 接手入口

当前 `main` 采用 codex/combat-hardening 的实现作为后续基础，用户选择与范围见
`docs/requests/T900/combat-mainline.md`。主工作区为 `D:/AI/Workspaces/NewFitlab`。
用户要求本轮后暂停供Astra审查，execution_enabled=false；T126候选未接受，见T900/t126-frozen-reference-blocker。
战斗模块作者先读 `docs/specs/combat-authoring.md`，再按局部阅读表进入实现。

正式主控由用户另开的约 250k 会话承担。先读 `docs/COORDINATOR.md` 并运行
`python scripts/board.py coordinator`；不需要加载准备会话的历史，也不等待准备者继续处理技术问题。
用户准备正式开工时，可把 `docs/COORDINATOR-PROMPT.md` 的全文作为新主控首条消息；
该提示词包含首批施工授权，尚未打算开工时只指定接任角色即可。

首批基础已集成且真实执行链路通过；静态贯通范围见 static-workflow-scope 和 T112。
战斗骨架已包含四组冻结对决差分，以及只读定义、工作区生命周期、领域发送端和状态行覆盖检查。
这些有限证据不等于完整 EVE 产品验收；纵切契约门控保持关闭。恢复施工须基于用户后续授权。
历史产品与用户决定仍可从 `doc/ClaudeCode-上下文交接.md` 定向溯源。

公共桥梁接法：静态属性见 `docs/specs/attribute-compiler.md`，运行属性/快照见
`docs/specs/attribute-runtime.md`，共享差分见 `docs/specs/differential-framework.md`。
T103/T106 已按这些现成基础缩小范围，执行者不需要重写公共实现。
阶段/计时器见 `docs/specs/phase-timers.md`，事件录制与内部重放见 `docs/specs/session-replay.md`；
T102 使用已有冻结主干锚点，只补真实同刻场景核验，不重做调度框架。

## 陌生会话汇报（不需要历史聊天）

1. 阅读 AGENTS.md、本页、ARCHITECTURE.md 与 docs/ACCEPTANCE.md。
2. 运行 `python scripts/board.py status`，核对当前 HEAD、未提交变化、准备状态、证据及过期原因。
3. 阅读 `LEDGER.json` 的未验证项、`docs/plan/requirements.json` 的完整能力范围。
4. 按“准备已实现 / 已验证范围 / 未验证产品能力 / 下一批及阻塞”向客户汇报。
   不把任务数、代码量或样板测试换算为产品百分比。

证据在 `evidence/<run>/result.json` 与同目录日志/TRX；其源码指纹覆盖已跟踪及未提交输入。
只在 status 标 current 的证据可说明当前文件。历史失败证据可以保留，不用删除它来美化结果。
`LEDGER.json` 是受版本控制的准备记录；执行认领、消息和集成记录在 Git common-dir 下 SQLite。
同一仓库的新会话可直接恢复；另一个 clone 没有本地认领，不应假定存在活跃执行者。

## 复验

- `./ne.ps1 oracle`：核对/生成指定冻结的原版 oracle；旧仓库只读。
- `python scripts/board.py verify build`：源码门控及固定 SDK、锁文件的 Release 构建。
- `python scripts/board.py verify dotnet`：三项目完整测试、TRX 非零且无跳过。
- `python scripts/board.py verify tooling`：离线工具与并发/失效/恢复反例。
- `python scripts/board.py verify oracle`：冻结导出、源码、产物来源验证。
- `python scripts/board.py verify handoff`：任务图、阅读预算与可独立汇报数据检查。
- `./ne.ps1 demo`：运行框架样板，结果不是 EVE 战斗。

SDK 可用 `NENGINE_DOTNET_ROOT` 指向固定 10.0.401；无本地 SDK 时复用已验证的旧仓库 SDK，
或运行 bootstrap。oracle 来源可通过 `NENGINE_ORACLE_SOURCE` 配置，冻结提交不可变。
准备测试用原版 Windows oracle；Linux 完整验收待后续补丁和运行器，不能跳过测试后称通过。

## 开启后续施工

首批及静态阶段授权见 first-wave-authorization、static-workflow-scope 与 automatic-resume；
用户已明确恢复全自动执行与 goal 接续。战斗模板卡仍须按 combat-mainline 请求更新实际路径及局部读包。
`docs/plan/tasks.json` 的 execution_enabled 与 LEDGER.mode 对应施工阶段；
阶段切换后运行 handoff suite 刷新证据，不由客户逐项调度。
之后主控按 COORDINATION 执行 ready → launch → poll/inbox → 检查/集成/验证 → accept 循环。
遇到产品取舍才问客户。没有持续运行的主控时，工具本身不会在后台无限创建会话。
