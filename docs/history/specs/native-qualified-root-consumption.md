# 同图资格读根与顺序消费

`EveNativeQualificationRootAdmission.Admit(instances, orderedRoots)` 接受真正实例计划和有序
`EveNativeQualificationRoot(ItemId, AttributeId)`，复制列表并绑定同一实例对象。空列表和重复合法；
null、空ID、非正属性、未知实例/定义返回独立typed错误。这里不检查业务规则或单位。
声明默认可读；无显式值/默认值保留到实际读取的 `DefaultMissing`，不补零。

`CompileExpandedQualified(instances, data, expansions, queries, rootPlan)` 先验证rootPlan同对象绑定，
再共用原数据绑定、展开列表/查询验证和装图。一次 `CompileSegmentedPrefix`，没有重新展开、
第二张图或第二个程序。资格重复可共槽，用户仍1–256项且拒绝重复键。两段闭包缓存互不预热；
资格unsupported不进入用户闭包，仅用户段停止才产生原用户UnsupportedQueryIndex。

原GraphSha256、SelectionSha256、RuleVersion及旧构造真实签名不变。
RootPlanSha256独立编码有序资格根：域 `native-qualification-roots`、版本
`native-qualification-roots-v1`；Binding的Format/SourceCommit/BuildNumber/OfficialArchiveSha256/
ManifestSha256；SubsetSha256/SourceManifestSha256/InputSha256；根数及逐根ItemId/AttributeId。
文本为Int32 UTF-8字节数再接字节，整数小端，SHA256小写十六进制。身份相等不代替同对象绑定。

## 顺序API

`BeginQualifiedEvaluation()` 创建唯一AttributeState；`BeginQualifiedExplanation()` 创建唯一初始
Replay。Begin只执行原拓扑初始化，实际资格Reads为空，未开始读取任何资格根。不公开可写状态。
两个入口返回不可外构 `EveNativeQualificationSession`，每次调用状态和历史独立。

`HasNextQualificationRoot` 为true时调用 `ReadNextQualificationRoot()`；每次只消费下一根。
实际读取包含原ReadIndex、Key、Slot、Completed/Faulted、Value/ValueBits、Fault、Location。
Source保留原Item、Definition、Unit（含真实0）、ExplicitValue、Origin、BaseSource和目标原序
Modifiers；来源全部从真正实例和当前图推导，不接收外部来源。记录包括首次数值fault，后缀不读。

编译能力 `Capability(ReadIndex, Error, Location)` 独立可见。游标到达unsupported时返回无Slot、
无Value、Fault=None的Unsupported尝试，不加入实际Reads。若此前数值fault，历史状态保持Faulted，
不会到达后面的unsupported。能力信息不是数值故障，也不是业务资格结论。

消费者每读一根即可检查单位并结束；此桥梁自身不检查单位、资源负值、容量或超限。
`CompleteUserEvaluation(releaseUserReads)` 或解释模式的 `CompleteUserExplanation(releaseUserReads)`
只在资格全读成功且release=true时执行原用户循环。否则保原查询准备错误，其余合法及能力停止项
NotEvaluated，CompletedRootIndices为空、FirstFaultIndex=-1、用户解释Reads为空。
用户RequestIndex/RootOrdinal保持原含义，没有资格偏移。同键沿原状态仅计算一次，Replay每槽
只有一对SlotStart/SlotEnd。解释Events/Slots仍是完整初始拓扑预计算，不能冒充实际根读取历史。

Complete不排空后缀、不重编译、不重建state/Replay；封闭只读历史并缓存原结果。
同决定重复Complete返回同一个结果；不同决定、错误模式Complete、终止后ReadNext均明确抛
InvalidOperationException。未读完或消费者拒绝结束标BlockedByConsumer；fault/unsupported保原状态。
结果Evaluation.Qualification保最终Status、Reads和独立Capability；旧无资格结果该字段为null。

便利 `Evaluate()` / `ExplainInitialEvaluation()` 只排空原始资格读取并尝试发布用户读取，
**没有执行业务资格规则**；后继普通Host必须使用session。空资格保持旧单段结果/索引/事件行为。

## 验证范围

Qualification测试覆盖冷准入所有权/同对象、空/重复/重叠、256/257、129链独立缓存与重排/回滚、
资格fault与后unsupported、用户fault/unsupported及准备错误；Begin零读、提前Complete、封闭历史、
重复Complete、交错状态、逐位及fault、Replay事件对和真实来源引用。参考为冻结公开DogmaEvaluator
及已验原无资格入口，不另写算术。原Graph/Explanation及T134测试保留。

此入口不接入Host、JSON/CLI、安装或资源规则。五Pending、完整产品/战斗/注册门控保持。
完整Analyze首故障顺序、同根内数值fault隐藏后续环/超深的完整惰性仍未证明。
合同来源：T900/qualified-root-consumption、qualified-root-cache-boundary、segmented-prefix-contract。
