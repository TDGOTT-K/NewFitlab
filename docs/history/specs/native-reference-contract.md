# 普通配装冻结参考与共同语义投影

参考为冻结提交 `d45e7547f6daba2a9d94707ac30d85b2e60b59c8` 的未修改原版。
`FrozenFitReference` 从 T113 manifest 所列原始文件经既有 `InstanceFixture.Store` 导入独立 SDE，
只调用公开 `Wire.Parse → Analyze → Compile → ExportGraph/EvaluateBase`。
不调用私有构图方法，不从新实现生成期望。Store 的派生 ZIP 哈希不是官方归档哈希：
前者与 snapshot.Source 绑定，后者与原始 manifest/文件及新数据 Binding 独立核查。

## 固定资格

输入是 `Dogma/Fixtures/rifter-example-skills.request.json` 和
`caracal-heavy-example-skills.request.json`。仅以下固定变体：Original 原文语义；Offline 首模块离线；
Active 首模块在线激活；Overheated 首模块在线激活并过热；Reversed 仅反转 items；
AllActive 全模块激活；AllOverheated 全模块激活并过热。所有其他字段保留。

| 输入 | 变体 | 实例 | Compact 定义 | 边 | 观察根 | 公开 Compile |
|---|---|---:|---:|---:|---:|---|
| Rifter | Original / Reversed | 16 | 178 | 67 | 330 | 成功 |
| Rifter | Offline | 16 | 178 | 65 | 329 | 成功 |
| Rifter | Active | 16 | 179 | 67 | 331 | 成功 |
| Rifter | Overheated | 16 | 179 | 68 | 331 | 成功 |
| Rifter | AllActive / AllOverheated | — | — | — | — | 拒绝 |
| Caracal | Original / Reversed | 19 | 178 | 111 | 503 | 成功 |
| Caracal | Offline | 19 | 178 | 105 | 501 | 成功 |
| Caracal | Active | 19 | 179 | 111 | 505 | 成功 |
| Caracal | Overheated | 19 | 179 | 112 | 505 | 成功 |
| Caracal | AllActive | 19 | 179 | 111 | 513 | 成功 |
| Caracal | AllOverheated | 19 | 179 | 116 | 513 | 成功 |

12 个成功样本的 Analyze.Errors/Warnings 均空，StaticCoverageComplete=true。
两个 Rifter 拒绝的 Compile 代码均为 `EVE_COMPILE_COVERAGE`；Analyze 仍覆盖完整、Warnings 空。
AllActive 精确错误是实例 `gyro1` 的 `MODULE_ACTIVE_NOT_APPLICABLE`；AllOverheated 按顺序再有
`MODULE_OVERHEAT_NOT_APPLICABLE`。错误消息和 Details=null 也有断言。不能推断为资源超限，
不能把所有激活/过热输入概括为拒绝。拒绝没有 ExportGraph，不用空图冒充成功。

## 可见范围与比较合同

原 Store 公开 `EveDogmaAttributes.Load` 提供完整 **1126** 个定义；Analyze 使用这个定义集，
但不公开完整构图对象，只公开覆盖、错误与属性迹线。Compile 构造中无条件 Compact，ExportGraph
只导出裁剪图：本样本 178 或 179 个定义，分别省略 948 或 947 个定义。没有私有绕过。
这些数量只说明固定样本资格，不能成为装备 TypeId 白名单。

- 完整定义按 AttributeId 对齐，名字、单位、默认值、stackable、上下界逐字段核查；默认值逐64位。
  新实例计划仍保留全部定义。所有原始文件的长度、SHA256、Git blob 和记录行/身份单独核查。
  未参加计算的定义因此仍有来源证明，不能简单删除或只比较交集。
- Compact 图中全部实例按 Id 对齐并另核原序。TypeId、group/category、owner/ship/location/other、
  online/overheated、requiredSkills 和全部属性键、来源、数值逐字段比较；数值逐64位。
  Active 是声明状态，不是 DogmaItem 字段，其效果资格由真实 Analyze/Compile 和状态变体核定。
- 全部边保留原序与 Id，比较 source/target 属性、operation、effect、penalty eligibility/group，
  公式递归比较 operation/constant/reference/positive/arguments。原生声明边不支持公式时明确失败。
  不排序边凑相等，不忽略 effect=16 或无声明 modifierInfo 的边。
- 全部 EvaluationKeys（ordinal 原序）作为根，不挑选方便相等的少量属性。按入口256上限分批，
  每批保请求索引、成功状态/故障与完成顺序；所有根结果逐64位。参考 Analyze（裁剪前）、
  Compiled.EvaluateBase、Snapshot.EvaluateBase 的迹线字段、依赖、步骤、公式和值逐项比较。
- Compact 中每个存储属性、边源/目标、公式引用、观察根及递归上下界必须仍有定义。
  旧原版负责实际 Compact；测试不重写裁剪算法代替参考。源完整集与 Compact 可见集分别核查。
- Native 的来源哈希编码不同于旧 Wire.Hash，不跨格式要求字符串哈希相等；各自来源独立绑定，
  共同字段做语义与逐位比较。StaticSnapshot 使用相同线格式时核对其完整绑定和图哈希。

## 复用边界

`ReferenceProjection.Instances/Edges/Roots` 可直接比较 T129 提供的真实 Native 查询。
实例比较已在12成功样本运行；原生边/根比较器有缺边、漏效果导致根值改变的反例和不受影响根正例。
当前完整新旧图数字比较由既有 `StaticSnapshotAdmission` 消费未经修改的 ExportGraph 完成，
覆盖12个成功图、全部边/公式/元数据与全部观察根；这只证明参考可用和已有图计算器一致。

当前 Native 显式入口并不能消费这些完整冻结图。按冻结全部边首次出现的 (SourceId,EffectId)
生成显式选择时，以下首次拒绝是固定断言，不能裁掉后续边将其包装成完整 Native 成功：

| 输入 | 变体 | 0起始选择位置 | SourceId | EffectId |
|---|---|---:|---|---:|
| Rifter | Original | 35 | module.gun1 | 16 |
| Rifter | Offline | 35 | module.gun2 | 16 |
| Rifter | Reversed | 35 | module.gyro1 | 16 |
| Caracal | Original / Offline | 17 | skill.3321 | 660 |

诊断均为 RequiresAdapter，Path=selections[位置]，EffectError=null，GraphError=None，Location空。
Rifter 是 online 资源生成边；Coverage 中 installation_marker 不表示最终图没有边。
冻结 EveFitting.cs 722–735 在模块槽位检查后，对每个 Online 模块另加两条：
`<id>.cpu-load`（自身50→ship49）和 `<id>.power-load`（自身30→ship15），
operation=2、PenaltyEligible=false、EffectId=16，保原模块次序。
这发生在效果dispatch之后，不能把installation marker分类结果替代全图。
Caracal 是命令式技能效果。这里列的是首次缺口，不宣称是全部缺口清单。
T128/T129 的自动应用、安装/技能/资源 adapter 与完整产品资格另验；本卡不修改生产实现。
