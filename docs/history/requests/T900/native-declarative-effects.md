# T115 单 effect declarative 展开契约请求

## 请求与门控

T115 需要在冷端准入增加单 effect 声明展开能力，消费 T113 已准入静态数据与
T114 已准入实例计划，产出尚未应用的边和 semantic binding。
请求范围不包含整图装配、机制迁移或产品业务政策，不依赖原准备会话裁决。
`native_declarative_instance_contract_review` 在以下实际 API 核对完成前保持关闭，
并要求 T114 已在当前主线 accepted；本请求不将计划接口当作现有公开接口。

## 已知数据契约

T113 的 AdmittedEveStaticData 公开 Binding、SubsetSha256、SourceManifestSha256、
TypeDogma、Effects、TryGetRecord、Enumerate 和 Attribute。
Binding 包含 Format、SourceCommit、BuildNumber、OfficialArchiveSha256、ManifestSha256。
TypeDogma.Record.Id 是 typeId，Attributes 和 Effects 保留有序属性及 (EffectId,IsDefault)。
EveEffectMetadata 包含 Record、Name、CategoryId、Modifiers，Status 保持 Unverified。
EveModifierMetadata 保留 Raw 与 Function、Domain、Operation、ModifiedAttributeId、
ModifyingAttributeId、SkillTypeId、GroupId、EffectId 等字段；首来源及全部来源由记录保留。
上述数据准入身份不表示对应 effect 的规则或 payload 已获执行资格。

T114 的实际类型、成员及控制夹具入口已由主控从e8297e1/主线6044128核对。
必须能取得 source lookup、实例 ID/type/category/group、ship/owner/location/other 关系、
RequiredSkills、独立声明状态和所需显式属性；同时核对数据 binding、输入 SHA 和只读容器。
成员不足时由 T900 建立局部契约修复卡，依赖施工停在该点，不给普通执行者公共契约修改权。

## 需核定的新接口

入口命名为 EveDeclarativeEffectExpansion.Compile；职责及冻结签名见下文：

- 输入：一个已准入实例计划、其同 binding 的已准入静态数据、明确 source ID 和 effect ID。
  source 必须来自该实例计划；effect 与声明来源必须可追溯。外部无效选取在准入边界拒绝，
  内部不重复增加已由类型保证的 null/范围检查。
- 成功：只读单 effect 结果，包含原序 modifier 对应的完整边列表、semantic binding、
  分类状态和输入/静态数据身份。source 及 target lookup 不回写 T113/T114。
- 失败：位置化诊断、冻结错误码与顺序；不暴露部分可应用边。
  最终返回类型及枚举名称由主控核定，不使用字符串模拟状态。
- 状态：声明待 adapter/不支持、已解析但无目标、已解析有目标必须能区分；
  consumer/execution 状态保持与 selector 结果独立，解析成功不自动获得应用资格。
- 边：保留绑定 ID、source/target ID、effect、modifier ordinal、source/target attribute、
  operation、PenaltyEligible、惩罚组及无 Formula 等冻结字段；应用选择留给后继装配任务。

公开冷接口若需要新增文件，应只落在本卡允许的 Admission 目录；Kernel 公开 API 不变。
测试必须通过真实 T113/T114 Compile 入口准入，不能反射构造、增加生产后门或引用旧引擎实现。
若测试需要控制数据，主控核定最小可复用 fixture 入口，随后把实际路径加入阅读包。

## 冻结语义依据

冻结 commit：d45e7547f6daba2a9d94707ac30d85b2e60b59c8。
来源根：oracle/raw/src/src/NEngine.Core/。最小六窗口合计 16180 UTF-8 字节。

| 原路径 | 行窗口 | 字节 | 阅读载体 |
|---|---|---:|---|
| Dogma/DogmaGraph.cs | 1–43 | 2058 | 封存 dogma-graph.txt |
| Dogma/DogmaGraph.cs | 234–261 | 2185 | 封存 dogma-graph.txt |
| Dogma/DogmaDeclarativeModifiers.cs | 1–17 | 908 | 精确 oracle_read |
| Dogma/EveSemanticTargets.cs | 1–76 | 6315 | 精确 oracle_read |
| Dogma/EveSemanticPayloadSignatures.cs | 1–113 | 3737 | 精确 oracle_read |
| Dogma/EveFitting.cs | 678–692 | 977 | 封存 eve-fitting.txt |

摘录目录为 docs/requests/T900/native-declarative-sources/；主控封存两个 txt 和 manifest，
记录原路径、commit、行号与内容身份。执行者无需读取整份 DogmaGraph 或 EveFitting，
也无需读取完整 native-static-builder 两包。整文件计量不授权正文扩读。

摘录独立只读机器核验已通过，精确锚点 9bc89181044f13353e1003d3811f0bd3f7620c1d。
manifest SHA256=19ece90a7d3ff463d2dba46612fb60789112bcddcae0cdcb756eab32971b5122；
schema 为 frozen-reading-windows-v1，旧来源固定 d45e7547f6daba2a9d94707ac30d85b2e60b59c8。
两完整源SHA/独立Git blob/固定对象blob、三个原行段及最终两txt字节均与manifest一致。
只有两txt和manifest，摘录总5714B，源码/数字改写0、扩大窗口0，LF且无CR/BOM或额外EOF空行。
核验模型正文9576/12000B，旧源与摘录纯机器处理；不证明尚未实现的规则或T114消费契约。

operation 缺失为 DOGMA_OPERATION，整数先验证 -1…7 再解析 selector，不先转 sbyte。
其他必需成员缺失或整数范围不合法需按输入位置拒绝；不得沿用未经核定的隐式缺省值。
selector 先解析 domain，再验证五类 function 及 group/skill，最后处理 context；
合法 null context 才能无目标，非空但不存在为 DOGMA_CONTEXT。
目标按 ID ordinal 排序，不以在线状态或训练等级过滤。

payload 只接受精确 (effect,from,target,skill,operation) tuple。
MountedMissiles 必须检查 category 8、同 ship/owner、存在的 ship、RequiredSkills 包含
3319 与指定 skill、显式 281/37、父 module category 7、Location=ship、匹配位置和双向 OtherId。
launcher consumer 要求唯一默认 effect 101；未知 signature 返回
DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED，未支持 consumer 返回 DOGMA_PAYLOAD_CONSUMER_UNSUPPORTED。
空 modifierInfo 不等于合法无目标；需要 adapter/分类，不可据此宣称 declarative 已解析。

semantic binding 的 SourceId、EffectId、ModifierIndex、TargetAttribute、BindingState、
TargetIds、ConsumerState、ExecutionState、RuleVersion 全部属于差分字段。
单 effect 先收集全部 additions，全部成功才发布；后项失败不留下前项应用边，
已经产生的 semantic 诊断与最终故障顺序保持冻结调用链，不改为错误集合比较。

## 主控解除门控前的检查

1. 记录 T114 当前主线 accepted 与公开入口/成员证据，核实 T113/T114 同 binding。
2. 核定输入、只读结果、状态、错误定位及 fixture 入口；需要共享契约修复时先完成局部卡。
3. 将实际公开 API 和最小 fixture 路径回填 T115 与 tasks.json，固定允许产物目录及 build、
   dotnet、handoff 套件，核对路径互斥和不超过 300000 字节的保守 packet。
4. 校验封存 manifest 与上述精确 oracle_read；预算不足先做局部摘录，不提高预算或放宽差分。
5. 通过真实 T113/T114 准入核定完整有序字段的差分方案与故障控制案例，才解除工程门控。

此门控可由正式主控按 T900 自主处理；没有新增产品、兼容或业务取舍时无需客户决策。
单 effect 验收只证明该局部展开契约，后继装配仍须处理应用策略、整图资格及相应差分。

## 已核定消费契约

T114 e8297e1精确集成6044128，主线build-aba6a31c7f88、dotnet-dab07fb88583
492/492零失败/跳过及handoff-c94c3b281947通过，board已接受。
EveFitInstancePlan不可外构，公开Data、Binding、SubsetSha256、SourceManifestSha256、InputSha256、
Definitions、Instances、DeclaredStates、Diagnostics；五后续职责仍Pending。
EveFitInstance公开Id/TypeId/GroupId/CategoryId、OwnerId/ShipId/LocationId/OtherId、Online/Overheated、
Attributes（Value/Origin/Source）、RequiredSkills及TypeSource，容器真正只读。
真实入参通过EveFitInstanceAdmission.Compile(bytes, admittedData)取得，不能猜成员或绕过准入。

冻结冷入口：EveDeclarativeEffectExpansion.Compile(EveFitInstancePlan instances,
AdmittedEveStaticData data, string sourceId, int effectId)返回EveDeclarativeEffectResult。
先比较Binding全部字段、SubsetSha256和SourceManifestSha256，再验证source/effect存在；
不同对象的同一身份数据可用，身份不同明确DataBinding失败。随后才按原ordinal展开声明。
该入口检视指定已存在effect的声明，不决定该effect是否应在source上应用；应用选择留给装配。
不要求额外source→effect安装状态，也不把调用成功提升为effects或运行资格已准入。

结果应有只读Expansion、Error与SemanticBindings。成功Expansion不可外构，公开InputSha256、
Binding、SubsetSha256、SourceManifestSha256、SourceId、EffectId、EffectSource、Edges与State。
State枚举为RequiresAdapter、ResolvedNoTargets、ResolvedTargets；失败单列枚举类别、冻结Code、
Path及ModifierIndex。RequiresAdapter只表示空modifierInfo待adapter分类，不声称应用资格。
错误时Expansion为空且不发布部分边；冻结链中已产生的semantic诊断保留有序只读列表。
SemanticBindings的BindingState/ConsumerState/ExecutionState必须是覆盖冻结字符串的枚举，
其余所有字段和RuleVersion原样保留；不能以一个bool合并consumer与execution状态。
Edges保留Id/SourceId/SourceAttribute/TargetId/TargetAttribute/Operation/PenaltyEligible/EffectId/
PenaltyGroup以及无Formula。Operation保留Int32，不先窄化；未知外部选择与声明故障分开表达。

测试夹具从InstanceFixture.Control/BasicRequest/Bytes和StaticDataFixture公开准入生成，
原32位身份、原文件和来源门槛不放宽。测试专属Store只用封存T113数据，沿独立fixture实现，
不改现有Input测试或共用fixture。图转换只从真正已准入plan复制字段至冻结DogmaGraph用于期望值。
冻结Operation/Bind是internal，允许测试期反射调用这两个冻结方法并展开TargetInvocationException；
禁止反射创建或改写新Admitted/Plan，生产不得反射或引用旧Core。
Resolve直接调用冻结公开EveSemanticTargets.Resolve，按Operation→Resolve→Bind原序生成期望边/诊断，
逐字段及原64位比较，不能手抄期望代码、只比hash、排序诊断或拿旧产物缓存冒充执行。
至少一份固定真实plan的已存在effect与控制图都执行上述比较；所有状态、原ordinal和故障前缀比较。
缺必需成员的新增位置化拒绝用结构控制验证，原冻结EngineException则比精确Code与诊断顺序。
实例计划已保证非空context的引用存在及ship category6；不为制造坏context增生产后门。
空OtherId/structureID及未知domain/function、缺过滤器仍通过真正准入plan和声明控制比较。

## 当前产物和限定证据

T115提交b5e66f0精确集成3435ed3。单份九文件语义评审及独立白名单/回执/范围核验通过，
主线build-73456282fcc4、dotnet-027d05647a56为658/658、零失败/跳过，接受状态以board current为准。
实际类型为EveDeclarativeEffectResult/EveDeclarativeEffectPlan，成员与上述核定契约一致。
全部103个唯一tuple与冻结窗口集合和顺序相同，控制差分真实执行，不扩大白名单。

两份真实plan的实际声明effect集合均不含白名单tuple；其semantic数量精确为0，全部实际边/诊断
仍执行冻结Operation→Resolve→Bind字段比较。非空semantic由103个真实公开准入控制覆盖。
首轮dotnet-061732253e85的657/656/1/0及全部日志/TRX保留在T115-1，
唯一失败为错误添加的真实样本非空假设；生产未因该失败改变，固定复验后658/658通过。
完整oracle manifest为oracle/raw/ORACLE.json和oracle/patched/ORACLE.json；
开工trust失败输出同样保留。该证据只证明单effect展开，不证明应用选择或完整图资格。
