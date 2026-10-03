# T900：内核初始属性求值的有界冷重放契约

状态：公共冷重放已实现，完整九文件/新增97行API及38项控制经独立审查；
完整主线38项重放断言通过；当前数字为dotnet-40c708ce05f3(890/890)，
build-be995e2348de通过。协调查询工具修复后的治理证据按board当前性核对。
授权来自static-workflow-scope及T900架构继任职责；不将Kernel/API权限授予普通执行者。
这是后继原生解释所必需的共享观测，不改变游戏规则、完整机制迁移或现有运行资格。

## 允许路径与共享入口

仅src/NEngine.Kernel/Attributes/AttributeState.cs、AttributeState.Evaluate.cs，
新增该目录AttributeEvaluationReplay.cs、AttributeReplayRecorder.cs，
tests/NEngine.Kernel.Tests/Attributes/Replay/、api/NEngine.Kernel.txt、本请求及对应LEDGER。
不改原算术表达式/排序/故障优先、compiler/快照/哈希、运行注册、build/分析器或旧冻结参考。
只读既有OracleCases.cs、OracleDifferentialTests.cs、AttributeSnapshotTests.cs及冻结
DogmaGraph.cs的trace/求值/公式窗口作独立对照，不修改这些helper或冻结期望。
公开AttributeEvaluationReplay.ReplayInitialEvaluation(AttributeProgram)，返回不可外构封闭结果，
只读Events与Slots。事件/槽为不可变类型；外部不能获得可写AttributeState或记录器。
所有数值以原double及可空值保留（含非有限尝试的原位），外层解释协议另卡处理JSON。

内部用私有可空记录器创建一个新状态，直接复用现有初始构造完整拓扑Recompute/Evaluate。
普通AttributeState(program)不记录、不创建步骤列表，不将追踪默认装到模拟/每个请求。
不复制算术、不为记录再计算factor或before/after、不改变初始求值或增量/动态执行行为。
记录器仅存在于此次独立冷重放，结果只读，输入程序/普通状态不被修改；不是快照重放API。
多次/有界交错调用独立。事件数由既有有限编译程序执行工作量决定，不截断或默认吞错误。

## 事件语义

采用enum Kind而非字符串状态；记录槽、实际静态modifier ID、source/bound槽或公式节点索引。
事件区分SlotStart/End、Source、Formula、Factor、Penalty、AssignmentCheck、Apply、
Lower/UpperRead与Lower/UpperApply、BoundRangeCheck；fault保留实际阶段与原类别。
字段为有实际取得值才存在的Input/Operand/Factor/Penalty/Result及相关身份/operation/rank/group，
未到达算术或未知值为null，不将占位0/NaN冒充故障结果；尝试所得Infinity按原位保留。
来源先Collect，成功后才排名，之后operation组检查/应用，再读取上下界/校验/夹界。
这是真实新Kernel拓扑计算，不能命名为冻结递归trace；原生查询读取次序另由后继入口表达。

## 受影响卡与固定验证

T119仍消费既有服务/输出，不改该执行树、任务卡或权限；接回后在新main完整复验。
后继普通原生解释卡只消费新API，仍不修改Kernel；T118既有输出格式不变。
新增控制断言覆盖全部operation、来源/排名/assignment先后、±0冲突、bound fault/范围、
公式到达/除零/正域/非有限、fault后无伪造应用、普通与重放所有槽结果/fault原64位一致。
固定冻结Kernel原有数值覆盖和同图成功步骤的独立冻结差分均保持；不修改原期望。
调用前后普通状态哈希/快照行为不变，普通构造无事件集合分配；有界交错/并发拥有权独立。
T900运行架构授权ne.ps1 api生成新公开快照，完整检查实际变化仅上述接口/模型；
固定board build→dotnet→handoff，原180/180/60秒、零警告/失败/跳过，当前主线通过才供后继卡。
正式完成后精确记录main提交/新API、实际证据和未覆盖项，不以共享重放报完整静态解释。

## 实际入口与局部验证

公开结果为AttributeEvaluationReplay，Events/Slots只读且返回事件和值类型副本；
AttributeReplayEvent保留Kind/Slot/ModifierId/Operation/SourceKind/RelatedSlot/NodeIndex/
FormulaOperation/Group/Rank/Input/Operand/Factor/Penalty/Result/Fault；
Slot结果保存Slot/Value/Fault。PenaltyFactor与应用Factor分开，不混淆先排名再应用的阶段。
私有记录器只在初始重放构造时存在；普通构造的记录器为null，没有事件集合。
静态身份从原ModifierIds及Order的原ordinal rank映射，不另引入热scratch数组。
API授权生成后快照只新增三类型和Kind枚举，共97行，既有公开成员无删除/改变。
38用例在完整主线TRX中实际通过，含每operation/冻结steps、group/sign/tie、guard跳过、fault停止、
formula与bound、±0/非有限尝试及只读/并发/普通hash/恢复；独立Factor和assignment覆盖完整。
首次局部编译发现新增测试nullable集合类型不匹配及xUnit2031，已按类型/Single谓词准确修正，
未删断言或降分析器；原局部TRX保留artifacts/tests/785292bd30534b239aa84e08d4d2964a，
成功TRX在artifacts/replay-preflight；它们不替代完整suite current证据。
九文件独立实现审查确认原表达式/顺序/故障优先、readonly/API、普通零记录分配及
guard跳过身份映射，无生产阻断项；要求补强独立Factor原位、排名失败优先于冲突assignment、
重复相同位模式assignment保留两来源/两应用。新增控制覆盖这些观测边界，不改生产/冻结。
7305e4a三项控制经独立差分审查，无新增阻断或错误期望；完整main固定套件已实际执行。
AssignmentCheck表示整个operation组检查结果；成功记录第一来源，冲突记录首个不同来源及
第一来源，不宣称每一次比较都是事件。共享API通过不代表原生解释或完整静态产品可用。
