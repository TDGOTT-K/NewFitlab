# 战斗内核与机制模块契约

本文是战斗纵切（T201～T205、T110 及之后全部机制迁移）的共同契约。
范例代码在 `src/NEngine.Rules.Eve/Combat/`，验收门在 `tests/NEngine.Integration.Tests/Combat/`。
写新机制前先读本文和两个范例模块（Turrets、Repairs），不读旧引擎 Simulation 全文。

## 1. 已验收的事实

- 4 个真实 EVE 对决（冻结装配管线、固定 SDE 子集、DetMath 补丁 oracle）共 1322 个事件，
  新引擎逐事件、逐秒状态字段 64 位逐位一致。见 `CombatDifferentialTests`。
- 变异检查：命中倍率、层溢出、回充、伤害目标顺序、激活顺序、维修阶段、换弹后重激活，
  任一改动都会使门失败。
- 100 舰、300 模拟秒：内核处理 17540 个队列事件，与活跃周期数成正比，与世界规模无关（确定性门）。
  共享测试进程中总耗时约 0.1 s、最坏 tick 约 2～15 ms，内核预算 250 ms。这是架构探针，不是 B1。
- 纵切范围：混合/射弹炮台（含弹药与周期末换弹）、本地自维修、三层伤害、电容与护盾解析回充、
  场景给定锁定。其余一律在准入或捕获时拒绝，不静默放行。

## 2. 实体编号就是冻结迭代顺序

Admission 先按外部 id 序数排舰船，再按（舰船、模块 id）序数排已装配模块，依次编号。
冻结引擎所有 `OrderBy(Id, Ordinal)` 都由实体索引直接表达，规则运行期不排字符串。
冻结事件序号是 1 起的十进制文本，按字符串序比较（"103" < "95"）：一律用
`EveSequence.OrdinalKey`，不要用数值序代替。

## 3. 模块怎样工作

| 规则 | 做法 | 范例 |
|---|---|---|
| 状态 | 只写自己 `CreateTable` 的行；行是 unmanaged，codec 写全部字段 | `TurretRow` |
| 读别人 | Initialize 里 `Publish` 只读 API；Bind 里 `Api<T>` 取一次并保存 | `CapacitorApi` |
| 改别人 | 发 `CommandData`，由所有者 Apply；用所有者提供的静态构造函数 | `DefenseApi.Damage` |
| 定时 | 每个模块自己 Schedule 下一次事件；绝不扫描全部实体找到期 | `ModuleCycle.Activation` |
| 阶段 | 用 `EvePhase`；排序键=实体索引或 `OrdinalKey`；新增阶段需架构评审 | `EvePhase` |
| 事件 | `Emit(code, source, target, subject, value, cause, reason)`；码用枚举 | `EveEvent` |
| 解析量 | 资源按锚点解析计算，不做每 tick 积分 | `Recharge.At` |
| 未迁移行为 | 准入拒绝；运行中遇到抛 `EveCapabilityGapException`，不猜 | 舰船毁灭 |

同一阶段内需要"前一个结果立即可见"时，阶段策略用 `AfterEvent`（激活付电容就是这样）。
需要"同一前态、统一结算"时，接收方缓冲到本边界的批处理阶段（伤害就是这样，
见 `DefenseModule.Batch`）。不确定选哪种时，看冻结代码是在循环里立即改值还是先收集后结算。

## 4. 数值必须逐位

- 算术顺序照抄冻结代码，包括加法结合顺序、`0d + a + b` 这类求和起点。
- 超越函数只用 `DetMath`；oracle 用补丁版，所以两边同一函数。
- 采样键在准入编译（`SampleKeyCompiler`），热路径只插入序号。
- 冻结代码先归一化再缩放的，就先归一化（伤害 profile 在准入归一化）。

## 5. 验收门怎样扩展

1. 在 `Combat/Fixtures/CombatFixtureCases.cs` 加用例（真实装配、真实 SDE），说明它命中哪些分支。
2. 若新机制产生新事件或状态，同步扩展 `Capture/CombatCaptureProjection.cs` 的事件白名单与字段，
   以及测试侧 `CombatDifferentialTests.Project`、`CombatEventText`。
3. 架构负责人运行 `Combat/Capture/capture-combat.ps1` 重新捕获并提交记录；执行者不重捕获。
4. 测试只读提交的记录，与新引擎新运行比较。改弱期望、跳过事件或放宽比较都不允许。
5. 为新分支做至少一个变异检查，证明门会失败；写进提交说明。

## 6. 下一步（架构负责人顺序）

运动（T201）接入 `Space` 模块；锁定进度与丢锁（T203）替换 `Targeting` 内部；
舰船毁灭与死亡尾处理（需要阶段扩展，参照 boundary.md 第 7 行）；
导弹/炸弹与同刻 AOE；无人机作为独立实体。每项一张卡，范例与本文为必读，旧代码只读卡内窗口。
