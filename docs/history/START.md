# 接手入口

施工接法见docs/WORKFLOW.md：生产最小编译后交包，独立测试验证固定版本，稳定组合完整验收。
用户已批准正式 AO 切换与当前接入包自动施工；T158/T159原树/旧request保持。
旧 board 仅保留必要验证、证据与经核实可用的接受入口，不恢复旧 launch/claim 派工。
已完成准备卡T040与T010同样作为历史入口保存，当前维护由T900承担；不再加载增长的旧全图阅读包。

主工作区 `D:/AI/Workspaces/NewFitlab`，代码主线 main。正式 AO 新角色可按接入包施工。
旧 board 自动派工、旧持续goal及newfitlab旧自动唤醒保持停用；常规角色用6.1 Sol/high，
常设高级审查用Astra/high。Sol判断依赖风险和推测推进范围，无固定人数或候选层数上限。
T150至T170已有成果均已逐包审查、精确集成并正式接受，完成卡不重派。
真实Sol/high原树恢复、消息、权限与提交返回已核；旧request、退出、工作树与失败保留。
T163/T164条件底层与T165同session条件接线已接受；T166静态reload前提及T167逐pair完整
Scope4尾部已共同正式接受，保final→flight→条件reload→最后DPS及实际来源/顺序。
T168完整六例混合参考f66b3e8d已具体批准、机械发布并接受，完整历史身份/字段/64位保持。
最新稳定组合2918/2918（三TRX10/2727/181）、零警告构建、317工具回归与交接通过。
证据定位为build-1fb168144c26、dotnet-c45cbc2e20ff、tooling-cd24f160cab7；current由board核对。
原Scope0至3保持；T169默认普通入口已消费完整尾部，T170完整普通计算/解释输出已精确集成。
主控已亲审产物、当前202项定向和完整2918项断言，两个成果已正式接受；旧candidate身份保留。
完整主线失败回执保留，旧交错控制已沿原图条件session最窄修正，原所有实质断言保持。
自然成功及不兼容弹药拒绝的公开Host/完整输出已实际可达，T171接真实普通Files/CLI。
T171普通Files/CLI与T172空无人机三资源后缀已精确集成并接受；默认Host仍Scope4。
历史完整3071实际Passed（三TRX10/2880/181）；T173已专项审查、精确集成及CLI六例最窄迁移，
默认Host已Scope5；T173绑定3113次完整执行、零警告构建与交接检查正式接受。
T174九例完整round16参考已按board1303批准、发布；来源与独立Consumer已精确集成，
已按真实epoch3/accept-batch正式接受；main33e0ef1完整3210/3210、零警告构建与交接通过，
映射与接受身份见main-consumer-integration。
T175/T176固定生产与独立测试包已登记、精确集成；默认Host源码Scope6，共同Prepare/图/session
及两模式/输出/Files/CLI沿原链。映射见T176/main-integration，397工具回归及包/适配专项审查通过。
联合接受以真实175+176 accept-batch/current完整主线证据为准，开发37/377不代替正式接受。
T174原ReferencePath/Analyzer/历史原字节保持，新编译身份不追认原缺口或prior。
工具冻结ca2902f已376/376通过并有真实暂停恢复证据；current仍由board核验。
原存盘失败保留、恢复身份见storage-recovery；不将定向通过或裸规则称为默认接受。
不重捕获已有参考，不把定向通过、候选或局部闭环称完整产品。
已完成代码与当前范围见 LEDGER.json；新角色运行状态由 AO 核对，旧状态按需用 board coordinator 溯源。
主控先读 docs/COORDINATOR.md、docs/plan/next-wave.md 和 T900，再定向读当前任务卡。

当前产品主线是“普通配装输入 → 数据与实例 → 自动效果应用 → 同一图入口 → 数值及解释”。
已有普通自动计算/直接解释、有限资格、原技能诊断与舰体冷检查沿原应用消费。
舰体与普通拒绝九组合只提供完整冻结参考，不承诺固定全局首错。自动效果 T126 是失败候选，
未合入、未接受。不要沿其样本签名表和不成立的完整图比较合同继续开发。
当前能力、保留缺口与恢复动作见 next-wave；技术依据见 architecture-realignment 请求。

公共基础：有序根前缀编译见 attribute-compiler；可信展开消费见 native-explicit-graph；
战斗模块接法见 combat-authoring。静态算术只有 Dogma/Kernel 一套，不另写参考结果计算器。
历史背景从 doc/ClaudeCode-上下文交接.md 定向溯源，不需要原准备会话聊天。

## 汇报与证据

汇报“已实现 / 当前验证范围 / 产品缺口 / 下一动作与阻塞”，不按任务数、测试数折算产品百分比。
正式 AO 保存新角色消息与运行状态；旧执行回执保留在共同 Git 目录 workboard.sqlite3，
产物与历史在 Git，验证在 evidence/<run>/result.json。
只有 current 证据说明当前输入；曾经接受的卡无需因后继文件演进被重新派发。
旧 board status 可查详细证据；日常使用 AO 队列、短交接与证据入口，避免反复加载全部日志。

## 验证入口

`python scripts/board.py verify build|dotnet|tooling|oracle|handoff` 各接受一个套件名。
选择规则见 ACCEPTANCE；代码变化要求 build/dotnet，治理文档变化要求 handoff，工具变化加 tooling。
SDK 固定10.0.401，ne.ps1可使用 NENGINE_DOTNET_ROOT 或旧仓库已验证SDK；原oracle只读。
受控checkout默认禁MSBuild节点复用；真实默认prepare及launch回归见native-sdk-tree-lifetime。
完整产品、战斗纵切门控、100舰性能、跨平台、外部保存与控制政策仍按各自证据验收。

保留所有原工作树与失败证据，不重启旧T126；实际派工/证据/运行状态从工具核对。
