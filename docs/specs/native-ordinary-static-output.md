# 普通静态计算与初始解释的只读输出

`NEngine.Host.Static.Output.EveOrdinaryStaticOutput.Serialize(EveNativeStaticResult)` 与
`EveOrdinaryStaticExplanationOutput.Serialize(EveNativeStaticExplanationResult)` 返回每次独立拥有的
UTF8 `byte[]`。只消费已经取得的原阶段对象；不准入、构图、求值、读取文件、重算身份或业务规则。
不调用 Flight.NominalPath，不重算 DPS、reload 或求和。

完整字段合同是 [ordinary-static-output-contract](../requests/T900/ordinary-static-output-contract.md)。
字段顺序、nullable、引用化、全部来源及数值三项按该合同；新测试的 OutputSchema 是固定逐字段
断言表，测试从真实阶段对象读取期望，不用生产序列化器生成期望。

## 两个格式

数值顶层顺序为 format/result/chargeValidation/application/qualificationPlanning/qualification，
format=`native-ordinary-static-output-v1`。result 直接嵌入 T118 对真实 Host 结果 Serialize 的
完整原字节；charge/application/冷规划/消费资格四阶段 nullable 显式保留。

解释顶层顺序为 format/result/explanation，format=`native-ordinary-static-explanation-output-v1`。
result 是同一普通数值格式，evaluation 来自原 Explanation?.Evaluation。
explanation 直接使用 T121 的原 events/slots/reads writer 正文或 null，不改变事件、物理 slot、
RelatedSlot、读取索引或来源。稀疏槽只输出实际得到的成员，不因候选库存补值或伪 trace。

旧 T121 用精确七参 Host 构造保 InstanceAdmission/GraphAdmission/Explanation?.Evaluation/
Application/QualificationPlanning/Qualification/ChargeValidation 原引用，避免普通前置拒绝空引用及
消费拒绝误写 Evaluated。旧显式后三普通阶段为 null，原显式 v1 完整字节、字段及转义保持。
旧 v1 不增加普通阶段诊断字段。T118 仅开放最窄 internal 来源/边/身份/错误/semantic helpers。

## 数值、引用及来源

每个新 double 字段 x 按 x/xBits/xClass 连续输出：有限为原 number/16位小写原64位/finite；
非有限为 null number/原位/positiveInfinity、negativeInfinity 或 nan；缺失三项都为 null。
double 数组元素是 value/valueBits/valueClass。整数仍为整数，枚举取原成员名，±0 不改写。
原 result 与 T121 正文不偷偷追加 Class。

InstanceRef 是原 Id；PlanRef 是 inputSha256/binding/subsetSha256/sourceManifestSha256。
PairRef 含 pairIndex/moduleIndex/moduleInstanceIndex/chargeInstanceIndex/module/charge，
PairPlanRef 再含 rootOffset/rootCount。FinalRef/FlightRef/TailRef 使用 PairRef，完整业务行保存
在 completed 集合；QualificationResult.plan 是 rootPlanSha256 后接 PlanRef 四字段。
WeaponPlan.chargeValidation 是 PlanRef 四字段后接 scope。引用不复制造成循环的 Data/Plan/实例。

Record 保 table/id/status 和每一个 sources 的 file(path/bytes/sha256/gitBlob)/line，原序与
重复均保留。不输出 Raw/RawLine、完整 Data、Modifier.Raw、internal RigCount 或 NominalPath。
Definition、Binding、Unit、Modifier、Expansion、SemanticBinding 沿旧格式字段完整保留。
新 Definition.DefaultValue 等新 double 字段同样含 Bits/Class。

资格读取保 readIndex 与 planOrdinal 的不同含义。未选根保在 RootPlan 候选库存，实际 reads 与
解释中缺席；unsupported attempt 不伪造 slot/value，也不补入历史 reads。evaluationQualification
只来自原 Evaluation.Qualification.status/reads/capability，不从业务结果推导。
资源 Remaining/WithinCapacity 直接读取原公开 getter，不改数值或追加业务判断。

## 验证与边界

OutputPipeline 分别运行数值、解释两条真实 T113→T114→charge→application→Scope4 planner→
CompileExpandedQualified→Begin/Consume/一次 Complete，拒绝按原阶段停止。只反射精确七参 Host
容器，不手造 Plan/query/state/业务行，不消费 T169 在途树。

测试覆盖六原枚举状态及冷/消费两个 QualificationRejected、所有新模型字段顺序/null/来源/
Bits/Class、主错误与其它诊断共存、舰体来源故障前缀、技能原等级与来源、partial final/flight/
tail/reload 上下文、资源/warnings、选跳/候选与实际编号、fault/cycle/depth、用户封锁/错误/
故障前后缀、±0/单位0/重复来源、真实 consumer Infinity 及解释 ±Infinity、文化/交错/并发/
独立字节。nan 有投影分支，真实准入与消费者控制未生成 NaN，不声称其冻结差分已验证。

T168 六正式请求及原完整获批 bundle SHA
`f66b3e8d1ad5844e4688b5540a33fc72d93e499d7e01bce031e0f96a23a29786` 保持原字节。
原完整消费者执行所有 Data/Plan/Store/历史身份/完整公开原字节核；新输出核共同 final/flight/
reload/reason/DPS、首错/partial、全来源及64位，不要求新 JSON 外壳等价旧 Analyze 格式。
原显式 Output 测试/helper/冻结参考不改，开发检查与主控组合正式验收按 WORKFLOW 分开。

这不是保存兼容格式、完整配装 valid、冻结递归执行 trace、普通 Files/CLI 接线或完整产品验收。
晶体/特殊 family、完整 lazy/资格/兼容/adapter、五 Pending、性能/跨平台、战斗、正式注册、
T201–T205/T110 及产品门控保持。
