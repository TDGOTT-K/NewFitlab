# 冻结静态图输入适配

## 来源与计算边界

数值格式依据冻结提交 `d45e7547f6daba2a9d94707ac30d85b2e60b59c8` 的
`DogmaGraph.cs` 与 `DogmaGraphCopy.cs`。适配代码位于 `src/NEngine.Dogma/Import/`，
只在冷路径读取 JSON、投影数值图；产品运行依赖仅为现有 Dogma 与 Kernel，不引用旧 DLL。
公开入口为 `FrozenGraphAdapter.Read(string json) -> AttributeGraph`，
已由主控决定 114 批准；见 `docs/requests/T103/adapter-and-fixtures.md`。

输入为冻结图本身的 camelCase 对象，含 definitions、items、modifiers，
不是完整配装请求、SDE 目录、会话文件或图快照包装。省略容器采用冻结 DTO 的空容器默认值；
显式 null 容器、null 定义/实例/修改器/数值及 null 公式参数拒绝。
重复字段、未知字段、非规范整数键、定义键与 Id 不一致、未知公式操作、
超出 -1～7 的修改器操作明确拒绝，防止整数转换或丢字段改变含义。

## 保留字段与准入分工

| 冻结字段 | 当前数值图 |
|---|---|
| 定义 Id、DefaultValue、Stackable | 同值；缺省值保持缺失，不补零 |
| MinAttributeId、MaxAttributeId | 同实例上的下界、上界引用 |
| 实例 Id、Attributes[].Value | 独立实例身份与原始 binary64 值，包含负零 |
| 修改器 Id、SourceId/Attribute、TargetId/Attribute | 同身份、同引用；不根据名称重写 |
| Operation、PenaltyEligible、PenaltyGroup | 原操作码、惩罚资格及精确组身份 |
| 公式 Operation、Constant、ItemId/AttributeId、RequirePositive、Arguments | 原运算、引用、正值域和左/右参数顺序 |

公式深度最多 24、节点最多 128，与冻结复制器一致。JSON 深度限制为 64。
适配器验证外部字段形状与可忠实投影的范围，现有 `DogmaProgramCompiler.Compile` 负责
全图数值/身份/引用/公式结构和有序请求根准入；运行期不重新解析 JSON。
公式的名义修改器 Source 仍保留，实际依赖只由公式引用决定。

Name、UnitId、Origin、TypeId、GroupId、CategoryId、OwnerId、ShipId、LocationId、OtherId、
Online、Overheated、RequiredSkills、EffectId 是冻结格式的已知元数据字段；
读取器核对其格式，数值 AttributeGraph 不承载它们。夹具原始 JSON 保留全部元数据。
本入口不提供原始 trace/物理指标、作用域解析、安装/变异/技能资格或编辑事务，
这些仍按静态迁移契约由各层负责。

## 有序根与能力限制

读取后使用现有编译器和调用者明确提供的有序根，不用 EvaluateAll 推断请求完整性。
编译成功后按 RootSlot/RootKey 比对每个请求根的值位模式或故障类别，
FirstFaultedRoot 表示请求顺序中的首个故障根；错误不转换为默认值。

请求闭包内循环或不支持的查询深度保留 UnsupportedCycle/UnsupportedQueryDepth。
不删边，不用最大 DAG 深度替代有序查询缓存，也不把 Unsupported 映射成 oracle 的故障码。
运行守卫、条件环及早期故障隐藏后续循环/超深的完整惰性语义不在本适配范围。

## 夹具口径

真实图需要绑定冻结源码、规则数据/导出来源 SHA-256、有序请求根与适用范围。
主控决定 134 批准的四图来自冻结原生 `EveFitting.Compile(...).ExportGraph()`：

| 夹具 | 输入技能 | 原有序请求根数 |
|---|---|---|
| rifter-example-skills | 原示例 7 项五级；遗漏技能 untrained | 330 |
| rifter-all-skills | 固定 511 项 published 技能全五级 | 6023 |
| caracal-heavy-example-skills | 原示例 7 项五级；遗漏技能 untrained | 503 |
| caracal-heavy-all-skills | 固定 511 项 published 技能全五级 | 6195 |

`native-graphs.json` 绑定 31 个固定来源文件的 SHA-256/blob/字节、原输入 hash、
完整快照 hash、图/trace hash、派生 index/ZIP hash 与适用范围。
五个来源目录是 eve-static、dogma-bounds、online-limit、carrier-static、static-skills；
所有记录保留冻结数据原值，重复记录必须 DeepEquals 相同，不拼造默认值或使用 mutate 变体。

官方完整原档哈希 `ae0c9a8f…` 与冻结导入器的派生子集 ZIP 哈希 `83e3f645…` 分开保存。
快照 Source.ArchiveSha256 精确绑定派生 ZIP，不能称它是完整官方原档。
来源清单的官方 SHA 是原 provenance 的本地校验声明，不是发布者签名。

`NativeFrozenGraphTests` 先核快照图/trace 一致性，再用同一有序 EvaluationKeys
逐根比较现有编译器输出和冻结求值器的 binary64 位模式。
四图共 13051 个请求根全部逐位相同；零图或缺少 manifest 明确失败。
专用生成命令与机器阅读边界见 `docs/requests/T103/native-fixture-repro.md`。
手工机制图明确标为 controlled；已有 12 图、缓存、所有权和快照测试继续保留。
新增 22 个适配机制断言覆盖实例区分、负零、公式/界限/惩罚和故障类别及首根优先级。
本覆盖不证明变异、脑插、增效剂、编辑事务、运行守卫环或完整 EVE 产品能力。
