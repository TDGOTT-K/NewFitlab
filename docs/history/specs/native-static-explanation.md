# 原生静态初始求值解释

`AdmittedEveNativeQuery.ExplainInitialEvaluation()` 对同一份已准入查询调用一次
`AttributeEvaluationReplay.ReplayInitialEvaluation(compiled.Program)`，直接使用共享内核的实际算术。
不重新构图、编译或调用普通 Evaluate 再算一遍。普通 Evaluate 不记录事件、不创建事件集合，
两入口复用同一个私有有序读取 helper，先读 fault，成功后才取 value。

结果 `EveNativeQueryExplanation` 不可外构，保存原 Query、原语义 Evaluation 以及三份只读集合。
新增模型封闭且只有 getter，不公开可写状态或编译程序；每次调用独立拥有结果集合。
完整边列表在查询构造时取得只读包装，解释按实际 ModifierId 索引原 EveNativeEdgeSource，
包括未直接查询的依赖目标边，不从 Expansion 重建来源包装。

## 计算、身份与读取

Events 保存每个原 AttributeReplayEvent、目标 Key、RelatedSlot 的可空 RelatedKey 和
实际 modifier 的可空原边来源。原事件顺序、数值、fault 与未取得值的 null 原样保留。
这是新内核实际初始拓扑计算；不是冻结引擎递归 trace，也不是运行历史。
原生声明不产生公式，公式观测仍由内核既有契约和固定断言覆盖。

Slots 保存原 AttributeReplaySlot、Key、原实例 Item、完整 Definition、可空原 Unit、
可空原 ExplicitValue、Origin 与 BaseSource。UnitId=0 按实际单位记录读取，不当成无单位。
显式值沿原 Value/Origin/Source；声明默认用 declared_dogma_default 与原属性定义记录；
缺值的 Origin/BaseSource 为空，不将缺值关联到默认记录。完整 Sources 从原记录原位访问。

Reads 仅记录实际到达的 compiled root，保存 RequestIndex、RootOrdinal、Slot、Key 与
Evaluation 中同一个 Result 对象，包含首个故障读取。预筛未知/默认未授权/缺值不成为读取，
故障后缀即使已经拓扑预计算，也不成为读取。无 compiled roots 时三份集合均为空。
Evaluation 保留原 status、Location、CompletedRootIndices、FirstFaultIndex、UnsupportedQueryIndex
和故障遮蔽规则，不补零、换单位、重排根或伪造故障后的结果。

## Host 组合

`EveNativeStaticExplanation.ExplainInitialEvaluation(service, requestJson, orderedSelections, orderedQueries)`
复用 service.Data，依次执行 T114 实例准入、T116 图准入与已准入 Query 的解释。
`EveNativeStaticExplanationResult` 保存原 InstanceAdmission、可空 GraphAdmission/Explanation。
输入错误优先；InstanceRejected/GraphRejected 的 Explanation=null。
Evaluated 只说明取得求值解释，仍可有未知、Unsupported、数值 fault 或未读取后缀。
Effects、ChargeCompatibility、ActivationApplicability、Installation、Resources 五项均 Pending。

## 验证边界

同图普通求值与解释 Evaluation 逐字段、原 64 位比较，保留既有 ServiceAssertions、
NativeGraphOracle 和所有原测试。独立冻结图验证 Rifter/Caracal 与选择、根、实例重排，
实际 Apply 按 modifier 身份比较 before/source/penalty/after；界限步骤独立对照冻结派生赋值。
不宣称跨惩罚组的全局 trace 次序相同。另从冻结图编译共享重放，逐事件、逐槽核对原模型保留。
控制覆盖全部 operation、±0、默认授权/未授权/缺值/未知、source/assignment/排名/bound fault、
循环/深度与有序缓存、较早 fault 遮蔽 Unsupported、预计算未读取后缀、空编译根集合，
以及单位0、完整原来源、未直接查询依赖边、只读所有权与交错调用。

解释不提供 JSON/CLI/MCP 传输、文件或网络写入、旧 DLL 产品计算、服务器、保存/部署、
正式运行注册、完整效果集合或完整配装/安装/资源/弹药资格。

普通入口 `service.ExplainOrdinaryInitialEvaluation(requestJson, orderedQueries)` 复用本结果，
Application保原普通应用及全部StateDiagnostics；拒绝时ApplicationRejected且图与解释均null。
显式解释的Application仍为null。普通解释单次准入/应用/CompileExpanded，随后直接调用同一Query
的ExplainInitialEvaluation，不先Evaluate；详细结果与资格边界见
[普通入口](native-ordinary-static-service.md)。
