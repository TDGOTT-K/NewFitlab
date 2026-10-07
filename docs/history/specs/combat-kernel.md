# 战斗内核与机制模块契约

本文是战斗纵切（T201～T205、T110 及之后全部机制迁移）的共同契约。
范例代码在 `src/NEngine.Rules.Eve/Combat/`，验收门在 `tests/NEngine.Integration.Tests/Combat/`。
执行者从 `combat-authoring.md` 的局部阅读表进入，只读对应范例；不读旧引擎 Simulation 全文。

## 1. 已验收的事实

- 4 个真实 EVE 对决（冻结装配管线、固定 SDE 子集、DetMath 补丁 oracle）共 1322 个事件，
  新引擎逐事件、逐秒状态字段 64 位逐位一致。见 `CombatDifferentialTests`。
- 100 舰、300 模拟秒是架构探针，队列事件数与墙钟耗时分别报告，不作为完整 B1 性能验收。
  伤害批处理另计实际命中访问、目标访问和排序比较；相同四舰交战增加 257 艘闲置舰船时，
  这些计数和交战输出须完全相等。计数不参与游戏哈希，恢复检查点不回退诊断历史。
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
| 读别人 | 用 `rows.View` 构造并 Publish 只读 API；Bind 里 `Api<T>` 取一次 | `CapacitorApi` |
| 改别人 | Bind 取得领域发送端，只提交意图；接收者拥有路由与编码 | `DefenseCommands` |
| 暂存 | Initialize 注册有界工作区，本边界消费并 Clear | `CreateBoundaryBuffer<Hit>` |
| 定时 | 每个模块自己 Schedule 下一次事件；绝不扫描全部实体找到期 | `ModuleCycle.Activation` |
| 阶段 | 用 `EvePhase`；排序键=实体索引或 `OrdinalKey`；新增阶段需架构评审 | `EvePhase` |
| 事件 | `Emit(code, source, target, subject, value, cause, reason)`；码用枚举 | `EveEvent` |
| 解析量 | 资源按锚点解析计算，不做每 tick 积分 | `Recharge.At` |
| 未迁移行为 | 准入拒绝；运行中遇到抛 `EveCapabilityGapException`，不猜 | 舰船毁灭 |

三种数据有不同的所有权和生命周期：

- 准入定义取得编译数组所有权，只公开 `ReadOnlySpan` 和不可变舰船定义；外部输入数组的后续
  修改不能影响运行，不允许通过定义或锁列表取得写入口。
- 跨边界的游戏状态进入注册表，自动参与快照、恢复和哈希；同一编译定义可独立分叉。
- 边界内暂存使用注册的 `BoundaryBuffer<T>`，正常结算后 Clear；内核恢复时自动清空，
  忘记消费则以 UnsettledScratch 拒绝返回完整边界。不能把持久游戏状态放进暂存区。

同一阶段内需要"前一个结果立即可见"时，阶段策略用 `AfterEvent`（激活付电容就是这样）。
需要"同一前态、统一结算"时，接收方缓冲到本边界的批处理阶段（伤害就是这样，
见 `DefenseModule.Batch`）。不确定选哪种时，看冻结代码是在循环里立即改值还是先收集后结算。

领域发送端只负责路由和编码，不直接写接收者。维修发送端提交请求量与激活 cause，Defense
在每条命令执行时读取最新层 HP、限制实际维修量、写入并发出 RepairApplied。因此同一事件发出
多个维修请求也不会超过容量；RepairApplied 的内核 Module 身份属于实际执行写入的 Defense。
冻结对外投影中的来源舰船、装备、原因及事件顺序保持原语义。
电容 Spend 只用于已通过可用量检查的支付；逐激活 AfterEvent 屏障使下一次检查看到前次支付。

Defense 对本边界的 H 次命中排序并分组，只访问实际受击目标，不扫描全部舰船。
每组先按到达次序输出 DamageRequested 并求和，再按来源/因果序求伤害向量。
总工作量为 O(H log H)，存储容量按准入武器数预分配，不随世界中的闲置舰船增加扫描工作。

## 4. 数值必须逐位

- 算术顺序照抄冻结代码，包括加法结合顺序、`0d + a + b` 这类求和起点。
- 超越函数只用 `DetMath`；oracle 用补丁版，所以两边同一函数。
- 采样键在准入编译（`SampleKeyCompiler`），热路径只插入序号。
- 外部伤害 profile 是相对权重；准入按冻结 DamageProfile.Normalize 归一化一次，包括有限权重
  求和溢出的缩放分支。运行只消费编译结果，不重复归一化。冻结捕获器保留原始相对权重。
- 非有限初始电容、未知模块/维修层枚举及非法权重在准入拒绝，不能进入运行后静默降级。

## 5. 验收门怎样扩展

1. 在 `Combat/Fixtures/CombatFixtureCases.cs` 加用例（真实装配、真实 SDE），说明它命中哪些分支。
2. 若新机制产生新事件或状态，同步扩展 `Capture/CombatCaptureProjection.cs` 的事件白名单与字段，
   以及测试侧 `CombatDifferentialTests.Project`、`CombatEventText`。
3. 架构负责人运行 `Combat/Capture/capture-combat.ps1` 重新捕获并提交记录；执行者不重捕获。
4. 测试只读提交的记录，与新引擎新运行比较。用例定义独立规定完整时间范围，记录必须含每秒
   边界、完整舰船/模块集合与匹配的事件前缀；JSON 必需字段（包括可空字段）不得缺省，拒绝未知字段。
   空记录、截断记录、丢字段或漏实体都必须失败；改弱期望、跳过事件或放宽比较都不允许。
5. 为新分支做至少一个有界反例，证明门会失败；跨边界状态还需验证正常续跑、恢复和分叉。
6. `CombatCodecTests` 自动发现规则行 codec，逐个标量叶字段变异；包括嵌套向量、double 正负零
   与 int64 高位。加字段不需要手工列测试清单，不支持的字段类型明确失败。它证明字段参与哈希，
   不代替字段顺序评审、游戏语义差分或跨机器验收。

## 6. 下一步（架构负责人顺序）

运动（T201）接入 `Space` 模块；锁定进度与丢锁（T203）替换 `Targeting` 内部；
舰船毁灭与死亡尾处理（需要阶段扩展，参照 boundary.md 第 7 行）；
导弹/炸弹与同刻 AOE；无人机作为独立实体。每项一张卡，范例与本文为必读，旧代码只读卡内窗口。
