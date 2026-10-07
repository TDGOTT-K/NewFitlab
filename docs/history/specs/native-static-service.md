# 原生静态只读 Host 服务

`NEngine.Host.Static.EveNativeStaticService` 以真正 `AdmittedEveStaticData` 构造，
公开只读 `Data` 原引用；服务生命期固定使用该数据，不重新封存或缓存当前配装。

`Evaluate(ReadOnlyMemory<byte>, IReadOnlyList<EveNativeEffectSelection>,
IReadOnlyList<StaticAttributeQuery>)` 接收原输入字节、明确有序效果选择与明确有序根。
依次调用 T114 实例准入、T116 图准入和查询求值，不补选择、默认根或数值，不重排输入。
每次请求独立编译；每次求值使用底层新建的 AttributeState，服务没有可变请求状态。

结果 `EveNativeStaticResult` 不可外构，直接保留底层对象，不另建元数据或身份 DTO。
`InstanceAdmission` 总是存在；`GraphAdmission` 与 `Evaluation` 可空。

| State | InstanceAdmission | GraphAdmission | Evaluation |
|---|---|---|---|
| InstanceRejected | 原输入错误 | null | null |
| GraphRejected | 原实例计划 | 原选择、查询或构图错误与诊断 | null |
| Evaluated | 原实例计划 | 原查询计划 | 原求值结果 |

输入错误优先，非法选择或根不能掩盖输入错误。图拒绝不发布部分查询计划。
Evaluated 只表示已取得求值对象；未知根、默认未授权、缺值、Unsupported、
成功前缀、数值 fault 和未求值后缀均保留底层原状态、原索引及顺序。
double 不经转换或序列化，ValueBits 保留原 64 位（含 ±0），缺值仍是 null。

输入、数据、选择和图的身份从原 Plan/Query 访问；属性名称、单位、Origin、
记录及全部来源、边选择序号、效果来源与 semantic binding 均保留。
五个 Pending 从 InstanceAdmission.Plan 访问；局部可查询不代表完整配装、
安装、资源、弹药兼容、效果应用或运行资格成立。

服务不依赖旧 DLL、snapshot、Git 或文件写入，不提供服务器、CLI/MCP、编辑、
保存、发布注册或校准提交。测试独立封存数据和冻结 Operation→Resolve→Bind 图
只用于验收，生产规则仍由已接受的 T114～T116 实现。

普通配装通过同namespace的 `EvaluateOrdinary(requestJson, orderedQueries)` 扩展入口自动应用效果，
复用本结果并保留Application原对象。应用拒绝为追加的ApplicationRejected=3，图与数值均null；
InstanceRejected=0、GraphRejected=1、Evaluated=2保持。显式Evaluate不执行普通应用，Application=null。
单次准入/应用/可信展开消费及全部状态诊断见 [普通入口](native-ordinary-static-service.md)。
