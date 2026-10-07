# 会话协作协议

当前验证/环境规则见 docs/WORKFLOW.md：轻量定向检查自主执行，完整verify自动排队；
launch先做环境预检。该规则替代历史卡的人工数字窗口/主控复制预热要求，写路径和产品门控不变。

## 数据与责任

`docs/plan/tasks.json` 是受版本控制的任务图、允许路径、阅读包和固定验收命令。
`requirements.json` 是产品能力分母。`LEDGER.json` 保存准备交付与未验证项。
认领/消息/集成状态存放于 `git rev-parse --git-common-dir` 下 `workboard.sqlite3`，
worktree 共用同一事务数据库，执行者不争抢修改 LEDGER。

主控会话负责日常分配、技术决定、回答问题、评审、集成和下一批小卡；客户不当消息中转。
主控是独立的约 250k 会话，原准备会话正式施工后不承担日常职责。
接手/重启先运行 board coordinator，按 docs/COORDINATOR.md 和 T900 恢复，不依赖原聊天。
执行者只完成一张卡，严格按允许路径写入，用 board message 交接问题。
一个执行者完成不代表产品可用；主控负责各层事实的区别。

## 准备与执行的分界

execution_enabled=false 时，ready 不提供执行卡，launch 在任何认领、worktree 或进程创建前拒绝。
`dispatch-plan` 仅生成数据；不会调用模型。实际执行入口只有明确授权后由主控启用的 launch。
首批真实连接已验证；用户已明确恢复正式派工，当前状态与新协议实际连接从board核对。
离线测试的普通Python子进程不是模型会话；没有具体环境变化不重做首批连接试运行。

CLI 连接依据：OpenAI 官方 non-interactive 文档
https://developers.openai.com/codex/noninteractive/ ，以及本机 `codex exec --help`。
使用 `codex exec --model gpt-6.1-sol -c 'model_reasoning_effort="high"' -C <worktree>`，
其余参数为 `-s workspace-write --add-dir <git-common-dir> --add-dir <actual-git-dir> --json -o <last-message> -`。
用户明确限制执行者只用6.1 Sol，禁止Astra；每次启动及原树续作均显式覆盖模型，
请求回执与实际命令记录模型/思考强度，不继承全局Astra默认，也不改用户全局配置。
独立审查执行者同样只用6.1 Sol；思考强度由主控判断，当前CLI固定high。
复用现有认证，不新增 API key、不声称命令能强制设定 250k 上下文。
实际 git-dir 由 Git 解析并记录；追加目录参数避免拒写的效果待真实验证，不能保证长期防止 Deny 重施。
本次执行显式开启 workspace-write 的网络访问以还原锁定依赖，
NUGET_PACKAGES 指向各工作树内的 .tools/nuget-packages，不修改用户全局缓存或版本要求。
launch用固定SDK和原生NuGet预热锁定包，首次复制种子到任务缓存，恢复时不覆盖。
新launch的NUGET_HTTP_CACHE_PATH使用本工作树.tools/nuget-http，预检执行原生locked还原；
缓存/签名/审计失败阻止模型启动，原失败留证；旧运行身份不重写。
正常还原和审计由prepare负责，不以手工检查缓存时间替代工具结果。遇NU1900保原失败，
按真实原因在任务两缓存有界处理，不关闭审计/改源/TLS/锁或手改缓存时间。
各构建入口显式关闭共享 C# 编译进程，避免不同工作树的受限权限互相影响；
活跃旧基线可在实际工具进程设置 UseSharedCompilation=false，固定 SDK、套件和断言要求不变。
launch预检还原完整NEngine.slnx，Probe项目按其锁另行prepare。正常操作自主执行，
不申请数字窗口。环境receipt是新工作树参考基线，旧捕获链原样保留，不重写旧Seal。
连接层写持久请求、提示词指纹、事件日志和退出回执；现指纹是UTF8/LF逻辑提示文本，
Windows文本写入的物理CRLF另核字节SHA，不将两种哈希冒充相等或改旧launch身份。
共享写授权仅指当前仓库 Git 目录。
真实模型、工作树读取、消息往返与固定构建/测试已验证；提交试运行状态见 LEDGER 的 pilot 字段。

## 主控循环（后续施工授权后）

按当前next-wave提前准备至少两项独立有用工作；不能并行时给出真实依赖原因。
depends只声明消费的产物/API，不表达施工先后偏好。普通相关补读由执行者自主完成并记录来源。
一次深入一份评审包只限制主控阅读；其他执行者可同时实现、调查或准备夹具。
主线写入/集成及重测试分别串行，不能因此禁止并行编程或轻量测试。


1. status / inbox 恢复上下文；确认 HEAD 和证据，不依赖旧聊天。
2. ready / dispatch-plan 给出依赖满足且路径不冲突的候选。默认最多 4 个执行者，控制总成本。
3. 对候选 launch：事务认领 → 独立 `codex/t编号-代次` worktree → 持久连接回执。
4. 主控在做评审/共享工作时周期 poll 并读取 inbox；独立路径可继续，不因一张卡的问题全停。
   执行者开工发送 handoff 环境探针，读取 inbox；提问后和提交前再次读取主控决定并记录序号。
5. 进程返回只变 submitted/blocked。读返回结果、最小复现和 diff，运行 scope 检查，不把退出 0 当验收。
6. 集成前检查卡的语义条件和测试证据。主控按 commit 串行 cherry-pick，解决实际冲突，
   在当前主线复验，再以独立于执行者的身份 accept，cherry-pick 用 --integrated-head 标实际主线提交。
   工具校验原任务改动文件内容、模式与删除状态，不要求 cherry-pick 保留原提交身份。
7. 普通局部错误有因修复并保日志；同类基础问题复发两次交主控集中解决，
   不把任意两个语法/参数错误累计成禁止继续工作的额度。客户只决定真正产品取舍。

不会自动无限重试、无限开新会话、自动放宽容差或从任务结束推导用户已授权下一阶段。
工具没有常驻后台守护；持续主控由后续独立会话承担。架构职责由新主控按 T900 有界处理，
不将疑难任务默认退回原准备者。协调游标和短断点保存在同一 SQLite，技术结论进入版本控制文件。

## 认领、失联与恢复

认领在 BEGIN IMMEDIATE 事务中检查依赖与路径；同任务或重叠路径只能有一个运行者。
heartbeat 带 owner 与 epoch，旧代次不能提交新任务。失效租约保留占用，不能时间一到就再派一人互写。
主控确认旧进程停止，保留并检查 worktree 后，用 recover 记录原因、撤销旧 token，再决定续作/重派。
续作使用 `launch T编号 --resume`；只在旧退出回执存在且 recover 已释放时允许，
复用原分支/工作树/基线，新代次独立保存连接回执。权限修复不要求丢弃已有任务草稿。
工作区不会被自动删除。进程预算默认 4 小时，超时回执是 blocked；不是完整卡必须耗时 4 小时。

工具状态不是操作系统隔离：可信执行者必须遵守路径约束。合并前 scope 会检查已提交、未提交、
未跟踪、删除与重命名的两端；不宣称可以防止恶意执行者修改本地数据库。
scope 还检查任务基线后的逐提交路径，不能以最终还原隐藏越界修改。
执行者保留 verify 生成的未跟踪证据，不混入源码提交；scope 仅识别本卡声明套件、定义相同、
文件清单与哈希完整且在基线/提交历史均未跟踪的生成回执。失败或源码过期回执可留存，
scope 明示其失效原因，accept 仍只选择 current 证据。损坏/不完整回执由主控定位并归档，不靠删除过关。

## 常用命令

```
python scripts/board.py status
python scripts/board.py coordinator
python scripts/board.py ready
python scripts/board.py packet T101
python scripts/board.py dispatch-plan
python scripts/board.py launch T101
python scripts/board.py poll T101
python scripts/board.py inbox --after 0
python scripts/board.py message T101 --owner worker-T101 --kind question --body "具体问题与候选处理"
python scripts/board.py scope T101 --base <派工基线提交>
python scripts/board.py accept T101 --owner coordinator
```

接受前必须在主线运行卡内套件且证据current；不能由worker自己accept。
施工许可与正式接受分开，候选发布、consumes、受影响整树停止与原树rebase恢复按WORKFLOW。
旧文中人工缓存核验/数字窗口/逐卡全套要求被WORKFLOW替代；不重复审批已预检的本树环境。
完整状态/日志用于追查，日常用 coordinator、分页 inbox 与 review-packet 限制主控阅读量。
基线、指纹、问题、批准和消息序号足够另一位主控接管；不要求客户复述历史。
