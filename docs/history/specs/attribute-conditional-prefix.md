# 条件根物理布局与实际资格游标

`DogmaProgramCompiler.CompileConditionalPrefix(graph, qualificationCandidates, userCandidates)`
只构造冷布局，不判定业务资格。返回 `GraphConditionalPrefixCompileResult`，成功的 `Value`
是封闭 `ConditionalPrefixDescriptor`。全图结构错误或任一非法候选冷拒绝，`Value=null`；
`InvalidSegment/InvalidRootIndex` 表示非法根的原段/序号，结构错误为 None/-1。

一次原 `GraphValidation` 后冻结两段候选原序及完整可达依赖表。修改器沿原 operation/id 序，
公式引用沿 arguments 原序，公式引用和普通 modifier source 都只增加一层属性查询深度；
最后是 lower/upper。重复引用保留，不持输入 DTO、字典、公式 arguments 或候选列表。

物理闭包用节点有界显式栈，忽略 128 查询限制；循环候选回滚其新增物理键，保留完整依赖
描述并继续后续候选。完整无环闭包 union 沿原 private Build 只构建一次程序，稳定 key/slot
及公式/修改器数学保持。内部构建根为空，不将此布局包装成旧成功用户前缀。129 乃至更深
无环布局可以存在；物理键存在不能授予实际资格。

descriptor 提供同一个 `Program`、物理 `Key/TrySlot`、只读候选列表及
`CreateQualificationCursor/CreateUserCursor`。每次创建都是全新独立事务缓存；调用方每个
session 使用两游标，物理初始化、另一段或另一 session 的成功都不能预热它。

`cursor.TryRoot(candidateOrdinal)` 仅遍历实际选择的候选，依次检查 successful cache、
depth>=128、visiting，保持原 RootClosure 错误与 location。返回封闭 `ConditionalRootResult`：
成功有 RootSlot 和本次新增资格闭包 DependencyPostOrderSlots；重读成功根返回同槽及空列表。
失败回滚本次新增 logical keys、保留旧成功，RootSlot=-1 且 slots 为空。每次独立返回错误，
后续成功 Error=None/Location 空；先前结果不会随后续尝试改变。业务消费者仍须遇首失败停，
不能把游标结构成功当作数值成功。未选根不调用 TryRoot，就没有资格遍历或缓存更新。

本模块不创建 AttributeState/Replay、不重建图、不消费 T163 接点，无谓词、回调、通用框架。
后继消费者负责同一初态的实际初始化与资格数值故障；本模块不承诺早期数值故障隐藏后续
循环/深度的完整惰性等价，未接 Admission/Host 或发布新 Scope。

固定测试涵盖真实 129 链两段各自冷/暖、独立 session、失败 sibling/cycle/depth 回滚、128
边界先 depth 后 cycle、cycle 后正常候选、4096 链物理收集、operation/id/formula/bounds 顺序、
重复/重叠根、单次输入读取、稳定槽与输出/DTO 所有权。129 冷拒绝与叶先读暖成功由冻结
DogmaEvaluator 独立复核，成功链及公式/界限数值逐位比较；旧 Prefix/Segmented 断言保持。

来源为 T900/conditional-root-bridge、attribute-compiler、attribute-segmented-prefix，
GraphValidation/RootClosure/原 Build、GraphFixture 与 Segmented 固定 129 夹具。普通有界补读
限 Dogma/Integration 项目文件及冻结 raw `DogmaGraph.cs` 87–167 的缓存/深度/依赖顺序；
冻结资产未改写或重建。
