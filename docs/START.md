# 接手入口

施工接法见docs/WORKFLOW.md：候选允许下一层开发、定向检查后早提交、稳定组合完整验收。
用户已明确恢复正式派工；T158/T159原树/旧request保持。新入口dev-build/dev-test、
candidate、dependency-change/control/dependency-resolved、throughput使用按对应证据核验。
已完成准备卡T040与T010同样作为历史入口保存，当前维护由T900承担；不再加载增长的旧全图阅读包。

主工作区 `D:/AI/Workspaces/NewFitlab`，代码主线 main。用户已明确恢复施工。
自动派工、持续goal及newfitlab自动唤醒恢复；已核旧T158/T159退出，原树和产物保留。
按新协议保原提交、rebase当前main后recover/resume；实际连接与进度从board核对。
T150/T151/T152已精确集成并正式接受；T153舰体绑定与T154整树控制也已精确集成。
T155完整武器来源参考已接受；T156原配对周期/伤害来源已接受，原17产物保持。
T157正式五项最终武器参考已逐包审查并精确集成原23产物；19新增断言实际通过。
最后产品基线31f2bb零警告构建、2358/2358数值与166/166工具回归通过；当前性由board核对。
工具升级的独立验证见workflow及当前tooling/build/handoff回执，不把历史数值证明自动称为current。
工作流升级已另有247项工具回归、2358项数值回归和零警告构建；确切回执见LEDGER.workflow。
T158/T159均已在原树rebase当前main后用协议2真实恢复；Sol/high连接与消息往返已核。
T158原24产物已精确集成并正式接受；当前组合2446/2446、零警告构建及256工具回归通过。
旧pilot故障控制与前置资格的边界见final-weapon-pilot-fault-boundary，原失败和断言保持。
T159原37产物已精确集成并正式接受，当前组合2377/2377、零警告构建与handoff通过。
正式round3六原文件、历史runtime/源码副本及原request/退出/失败保持，current由board核对。
其消费者历史身份局部修复见ordinary-missile-flight-freeze；不因当前重编要求重捕获。
T160完整round2 manifest323b294d已获批机械发布，3721原产物已精确集成并正式接受，11消费者定向通过；
T163/T164条件底层也已精确集成并正式接受，104/56定向及2626/2626组合通过。
T165同session条件接线与T166静态reload前提已逐包亲审、精确集成并发布固定开发候选；
原树exit0、191/350定向及主线120断言已核，正式组合验收尚待闭合。
T167新增Scope4逐pair条件换弹与最后DPS，原18件已亲审及独立Sol审查、精确集成，
原311实际断言及主线55定向通过；Host未切换，正式组合接受仍待闭合。
T168正式六例混合参考的完整f66b3e8d已按1223具体批准，原3677件已精确集成，
816输入/3648发布成员、全部来源/历史身份及原17消费者断言已核；不把参考当生产验收。
完整尾部与条件桥梁已实现并集成，待正式组合接受；Host尚未接线，原树/失败保持，
不重捕获。T161有限flight与T162局部reload已正式接受，
最新稳定组合2626/2626、零警告构建、280工具与交接通过，current由board核对；
条件桥梁与完整尾部待正式组合接受，普通Host接线尚缺；不将有限模块或参考当完整产品。
已完成代码与当前范围见 LEDGER.json；运行状态由 `python scripts/board.py coordinator` 核对。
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
执行回执在共同 Git 目录 workboard.sqlite3，产物与历史在 Git，验证在 evidence/<run>/result.json。
只有 current 证据说明当前输入；曾经接受的卡无需因后继文件演进被重新派发。
运行 board status 可查详细证据；日常使用有界 coordinator/inbox，避免反复加载全部日志。

## 验证入口

`python scripts/board.py verify build|dotnet|tooling|oracle|handoff` 各接受一个套件名。
选择规则见 ACCEPTANCE；代码变化要求 build/dotnet，治理文档变化要求 handoff，工具变化加 tooling。
SDK 固定10.0.401，ne.ps1可使用 NENGINE_DOTNET_ROOT 或旧仓库已验证SDK；原oracle只读。
受控checkout默认禁MSBuild节点复用；真实默认prepare及launch回归见native-sdk-tree-lifetime。
完整产品、战斗纵切门控、100舰性能、跨平台、外部保存与控制政策仍按各自证据验收。

保留所有原工作树与失败证据，不重启旧T126；实际派工/证据/运行状态从工具核对。
