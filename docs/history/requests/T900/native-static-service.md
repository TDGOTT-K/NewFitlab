# T900：原生静态只读服务入口

状态：T116已在主线接受，实际服务契约及固定阅读包核定；T117工程门控已解除。
授权来自static-workflow-scope的Host/同快照结果贯通，不改变兼容、保存或部署政策。

## 目标与边界

在Host冷端增加可供客户端复用的只读服务：固定已准入数据、普通原生配装输入、
调用方明确效果选择和明确属性查询，依次调用新实例准入、显式图准入及求值。
每次请求独立，无写入配装、编辑提交、运行注册或发布副作用；数据引用可共享，求值状态不共享。
同一服务结果日后供CLI/MCP/UI消费，不为客户端另写规则或用旧DLL计算产品结果。
本请求不提前实现新的外部文件格式、网络服务器或UI。

## 实际接口门控

Host项目已引用Admission，无需新项目或依赖方向。候选允许路径为
src/NEngine.Host/Static/、对应Host/Static测试、独立规格及任务requests。
不改变现有EngineSession、战斗、Kernel、数值编译器、构建或冻结资产。
T116实际Query/Evaluate/故障成员及当前验收已核定，服务签名见下文。
普通执行者不修改T113～T116公共契约；不足先提局部请求由T900处理。
native_static_service_contract_review已解除；其他门控不变。
正文预算200000B；Graph测试裁到实际两个helper，源及预算在派发前重新计量，不提高预算。

## 结果与验证要求

输入准入失败、选择/构图失败、查询部分可用、数值故障和Unsupported必须分开；
保留原位置、顺序、成功前缀、来源与全部输入/数据/图身份，不用一个success布尔吞掉局部状态。
五Pending与后续完整配装资格继续显式存在，不以能读到值宣称安装、效果或运行已准入。
服务只包装实际底层结果；不重排根、默认补选效果、补零、重算另一套hash或抄旧trace。
同请求重复调用、不同请求交错以及合法输入重排须证明状态独立及原64位稳定。
端到端真实plan与控制plan须与相同独立冻结图/选择/根对照，不把底层测试数当作服务可用证明。

派发前固定小阅读包、准确接口、允许路径、固定build/dotnet/handoff及唯一验收目标。
完整CLI/MCP、产品保存/兼容、自动完整效果选择和实际执行trace仍各需后继有界任务及原门控。

## 已核定服务契约

T116 worker fff007f2精确集成cf083cf，当前主线build-b6874c03f5d5、
dotnet-eabdce967dc6的696/696、handoff-074f6640c71a均通过并已正规accept。
实际EveFitInstanceAdmission.Compile(ReadOnlyMemory<byte>,AdmittedEveStaticData)返回
EveFitInstanceResult；EveNativeGraphAdmission.Compile返回EveNativeGraphAdmissionResult，
Query.Evaluate()返回EveNativeQueryEvaluation；所有字段及只读接法以固定源码包为准。

新增namespace NEngine.Host.Static的sealed EveNativeStaticService，以真正AdmittedEveStaticData
构造并公开只读Data引用，数据在服务生命期固定。冷端入口：

```csharp
EveNativeStaticResult Evaluate(
    ReadOnlyMemory<byte> requestJson,
    IReadOnlyList<EveNativeEffectSelection> orderedSelections,
    IReadOnlyList<StaticAttributeQuery> orderedQueries)
```

每次只调用T114输入准入；成功再用同一个Data调用T116；图准入成功才Evaluate。
输入错误优先，不能让无效选择/查询掩盖原输入错误；不增加捕获所有异常/默认返回的分支。
EveNativeStaticResult不可外构，保存非空InstanceAdmission、可空GraphAdmission和可空Evaluation。
State枚举为InstanceRejected/GraphRejected/Evaluated：输入拒绝时后两者空；图拒绝时Evaluation空；
Evaluated只表示已经得到求值结果，包含其原样部分状态/fault/Unsupported，不能称全部根成功。
不能再用一个success布尔遮蔽求值状态；不必另造重复的元数据/身份/错误DTO。
保留原结果对象、Plan/Query及所有只读来源；五Pending从Plan访问，不提升资格。
结果不能由服务后续请求改写，无全局当前配装、缓存可变状态或跨请求复用AttributeState。

测试通过真正公开准入执行服务字节入口，逐字段与独立底层调用及冻结图/数值比较。
NativeGraphOracle仅为已有独立旧链helper：以服务实际Plan和独立Store组装期望，
不能用服务Expansion抄边或直接由服务数值产生期望。完整图拒绝不能冒称冻结算术失败。
固定数据的身份失配用原request的buildNumber与Data不符测试T114 Identity；
本接口不接收外部Plan，不为制造T116 DataBinding场景新增产品入口。
非空mounted诊断仍用已核6110/547→37/3319/6、ship547=5与charge.gun2/37；
1024/5131真实Caracal诊断精确为空，不因名字额外推断签名。全部错误顺序和字段仍严格比较。
并发只做固定有界请求（例如八个请求），不扩大性能/全产品承诺或测试预算。

## 正式产物与评审

worker269aff3精确集成bdc2cf9；七文件完整主控评审通过，原树三个最终固定证据current。
入口与封闭结果类型准确组合实际T114/T116，只读Data原引用、错误优先和每请求状态独立。
34新增用例覆盖两真实请求及控制、原位元数据/身份、只读所有权、交错和八请求并发。
独立Store/冻结Assemble构图后逐字段、semantic、独立SHA和同根Evaluator原64位/故障比较。
非有限边界按native-service-nonfinite-diff审定，仅在本人helper准确比较冻结NON_FINITE；
原Graph helper既有覆盖边界未改，所有原失败及机械恢复证据留T117树。
worker730/730不替代当前主线build/dotnet/handoff；正式接受与回执核验以board为准。
独立核验确认七文件完整历史/模式、base/owner/epoch、三current证据及TRX10+633+87=730，
其中34项服务测试实际通过，原失败完整保留；6110、NON_FINITE和并发关键断言已核。
核验限回执/范围/关键断言，不替代主控七文件完整语义审查与当前主线验收。
