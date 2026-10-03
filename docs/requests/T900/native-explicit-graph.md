# T900：显式选择的原生静态图与查询

状态：T113/T114/T115已在主线接受，T116消费契约按实际接口核定如下。
固定阅读包预算200000B、允许路径及治理验证已核定，工程门控已解除。
派发前仍须以解除后的当前治理证据刷新依赖接受；其他机制/注册门控不变。
授权来自static-workflow-scope；只推进原生实例到新数值求值的有界贯通。

## 目标和限定范围

从真正已准入EveFitInstancePlan、同一数据身份以及调用方明确的有序(sourceId,effectId)
选择构造只读静态图，接受明确的有序属性根，通过现有Dogma编译器/AttributeState求值。
T115只提供尚未应用的完整边，后继入口只装配调用方选出的受支持声明，不推断完整配装应用集合。
空选择可以只查询实例基础值；重复选择、身份失配、RequiresAdapter或单effect失败须明确拒绝。
不默认生成完整roots，不加指标或trace，不把可查询的局部图当作安装、资源、效果或运行资格通过。
兼容、保存、Host发布、校准提交及所有战斗迁移/正式注册门控保持原约束。

## 实现和实际接口门控

新增NativeFitting/Graph冷入口及独立已准入查询类型，具体签名与状态按以下核定契约实现。
复用NEngine.Dogma公开数值图、DogmaProgramCompiler和现有AttributeState，不改Kernel API或算术。
实例定义、显式值/原位、来源、RequiredSkills、声明状态及全部输入/数据身份仍由计划保留。
作用边按选择序、modifier原ordinal、target ordinal顺序装配，赋值冲突/数值故障保持冻结语义。
未知根、缺值、未授权声明默认、能力限制与首发数值故障分开，不补零或改容差。
首发故障前的成功根、原请求索引和之后未求值状态必须保留。

T112旧snapshot的Source/IndexSha256与FitHash不是原生计划的数据身份；不能为复用入口伪造它们。
允许复用数值服务与已有结果语义；需要共享冷端辅助接口时先写最小局部修复，
不直接改T112公开入口或让普通执行者擅改公共契约。

门控核对材料限：T115接受后的实际API/规格；T114计划和输入规格；T113数据模型；
src/NEngine.Dogma/DogmaModel.cs、DogmaProgramCompiler.cs、GraphValidation.cs与RootClosure.cs；
T112准入/求值桥梁及既有编译规格。
冻结数值语义复用已接受基础，不扩读整个EveFitting或其他机制helper。
编排新卡前列精确路径、正文/机器材料与预算，普通任务仍只读其固定包。
查询先用空根验证整个图，再筛合法读值根；未查结构错误不能由未知或缺值查询隐藏。
128层限制保留有序根缓存规则；循环/深度Unsupported不得伪装成冻结数值故障。

## 有界差分与交付

通过真正的T113/T114入口构造固定真实plan与控制plan，冻结期望从同一plan投影，
用冻结Operation→Resolve→Bind生成选择边，再用冻结DogmaEvaluator对同一显式根求值。
对比完整有序图字段、元数据/身份、值的64位及故障类别/顺序，而非旧快照缓存或只比hash。
至少覆盖空选择、单/多选择、相同输入重排、只读所有权、±0、成功后失败、未求值后缀和能力拒绝。
真实样本只选确实有声明且T115已证明的effect；其他adapter/公式/完整自动应用保留后继小卡。

允许新目录NativeFitting/Graph及专属Graph测试、规格和请求；不修改冻结源、旧测试、
Kernel、构建/分析器或差分豁免。build/dotnet/handoff真实零警告/失败/跳过，
精确worker/main映射与当前主线证据后accept。

## 已核定消费契约

T115实际提交b5e66f0精确集成3435ed3，主线build-73456282fcc4、dotnet-027d05647a56
658/658和handoff-d7cee05ddf50通过并已正规accept。实际Compile返回
EveDeclarativeEffectResult，其Expansion是不可外构EveDeclarativeEffectPlan；
State/Edges/EffectSource及SemanticBindings与已接受规格一致，不能再猜成员。
T113/T114全部数据身份及实例/属性/来源通过已接受入口取得，不加共享契约后门。

冻结新入口签名：

```csharp
EveNativeGraphAdmission.Compile(
    EveFitInstancePlan instances,
    AdmittedEveStaticData data,
    IReadOnlyList<EveNativeEffectSelection> orderedSelections,
    IReadOnlyList<StaticAttributeQuery> orderedQueries)
```

EveNativeEffectSelection为不可变(SourceId,EffectId)记录；StaticAttributeQuery复用T112实际类型，
只复用ItemId/AttributeId/AllowDeclaredDefault与Key，不调用StaticSnapshotAdmission或伪造snapshot。
入口返回EveNativeGraphAdmissionResult，公开Query、Error、只读SemanticBindings及Succeeded。
成功Query为不可外构AdmittedEveNativeQuery；失败Query为空且不发布部分图/编译程序。
SemanticBindings保留此前选择及失败选择已产生的原序诊断，不能排序、去重或吞掉。

首先比较Binding全部字段、SubsetSha256和SourceManifestSha256，不以对象引用相同代替身份；
然后验证/复制选择，再验证/复制查询，最后按选择原序执行T115。外部列表或成员为null、
空SourceId/ItemId、非正EffectId/AttributeId及重复键属于明确位置化输入失败。
选择最多256个，允许0；查询1～256个，同一(ItemId,AttributeId)不因默认授权不同而成为两个根。
未知source/effect由T115返回，未知item/attribute作为查询状态，不能与非法输入混为一类。

EveNativeGraphFailure枚举分DataBinding、Selections、Queries、Budget、Effect、RequiresAdapter、Graph。
Error保存Category、Path、可空SelectionIndex、原EveDeclarativeEffectError及GraphError/Location。
RequiresAdapter是独立拒绝，合法ResolvedNoTargets可装配为空边；不跳过任何失败选择。
全图沿现有2048实例/50000边上限，选择造成超过50000边时Budget拒绝并定位到该选择，
不能为凑局部可用图删边。T115全部边字段、原选择/ordinal/target顺序及effect来源均保留。

成功Query公开InstancePlan、Selections、Queries、Expansions、SemanticBindings、InputSha256、
Binding、SubsetSha256、SourceManifestSha256、RuleVersion、SelectionSha256、GraphSha256。
InstancePlan保留完整定义、实例值原64位/Origin/来源、关系、技能及独立DeclaredStates；
Expansions是完整原序只读列表。不对外发布可修改的AttributeGraph或AttributeState。
Evaluate()每次以该查询自身编译程序创建新的AttributeState，结果确定且不改输入或共享状态。
不新增编辑/CreateState写接口；读值验证不需要用户选择编辑或提交政策。

## 图身份和查询语义

RuleVersion为native-explicit-graph-v1，两个SHA为新原生冷身份，不声称是冻结Wire.GraphHash。
以明确域标签、长度前缀UTF-8字符串、Int32计数/ID和小端原64位double作确定编码；
可空成员用0/1存在位，布尔用0/1，不用当前区域文本格式或一般double文本序列化。
SelectionSha256编码版本及有序(SourceId,EffectId)列表。
GraphSha256编码版本、完整Binding、SubsetSha256、SourceManifestSha256、InputSha256、
SelectionSha256及完整数值图：原序definitions(id/default/stackable/min/max)、
原序instances(id与原序attributeId/value)、原选择序所有边的完整字段（包括EffectId及无Formula）。
来源原文和元数据由这些输入/数据身份及InstancePlan绑定，不重复伪造旧IndexSha256/FitHash。
规格封存最终编码细节；跨重复准入/重排/改变值的测试需验证身份绑定及double符号位。
查询顺序在只读Queries保留；改根不改GraphSha256，不将图身份冒充整个请求身份。

先用空根调用DogmaProgramCompiler校验整个图，然后逐个准备查询资格。
显式值或被选定边修改的属性有读值资格；除此之外，声明默认值只在AllowDeclaredDefault时允许。
原生图没有snapshot基线根。不存在item/definition、未授权默认与缺值分别保留
StaticQueryStatus.UnknownItem/UnknownAttribute/DefaultNotAllowed/MissingValue。
即使全部根预筛不可读，全图结构错误仍须Graph拒绝；合法未查循环/数值缺失不使其他根失败。

合法根以原请求顺序增量编译，复用真实成功依赖缓存及128层规则；不能按MaxDepth或根排序拒绝。
UnsupportedCycle/UnsupportedQueryDepth保留原请求位置，停止编译后续合法根，先前根仍可求值。
首个数值fault在原请求索引返回；此前成功根保留，之后合法根为NotEvaluated。
未知/未授权/缺值等预筛状态仍保留；早于Unsupported的数值fault可将其后缀改为NotEvaluated。
AttributeFault.DefaultMissing映射MissingValue，其余实际fault映射ArithmeticFault；
两类Unsupported不能映射成冻结故障。惰性故障隐藏环/超深仍是已记录能力缺口，不改编译器。

EveNativeQueryEvaluation公开只读Results、CompletedRootIndices、FirstFaultIndex及UnsupportedQueryIndex。
每份EveNativeQueryValue保存RequestIndex、Query、StaticQueryStatus、可空Value/原ValueBits、
AttributeFault、Location、原EveAttributeMetadata/实例、Origin及该根的完整目标边来源。
成功0/-0不能与缺值混淆；没有可用值时不以ValueBits=0宣称成功。
该结果不含执行trace，不提升五Pending、完整效果/安装/资源或运行资格。

## 固定阅读与实现验证

T116只消费T115实际入口/结果/规格；无需通读其selector实现或重复架构请求。
测试可复用已接受EffectFixture的真实公开准入/独立Store，不改原文件；期望边仍独立执行
冻结Operation→Resolve→Bind，禁止从新Expansion抄边作唯一期望，再由冻结DogmaEvaluator求值。
冻结数值窗口为DogmaGraph/DogmaGraphCopy，声明窗口为已核准Operation/Resolve，不扩读EveFitting。
生产仍只调用新T113/T114/T115及数值编译器，不反射、调用旧Core或读取oracle计算。
固定包不包含本卡新生成目录；自己的产物可正常读写，不把新代码增长塞进初始必读预算。
固定包≤200000B，构图与查询在一会话完成；越界公共点写T116最小请求，不直接修改旧API。

独立定向契约审查正文79015B有限通过，实际API/查询前缀/所有权足以在允许新目录实现，
未发现启动前契约阻塞；不把可实现性核查当作新身份编码、数值差分或产品验收。
实际执行为T116-1/epoch1，基线b0f86d5；正式返回、评审和接受状态以board为准。

正式产物fff007f2精确集成cf083cf；十文件完整语义评审已完成，范围与原树固定证据current。
冻结对照独立执行Operation→Resolve→Bind及DogmaEvaluator，逐字段、有序诊断、原64位、
独立原生SHA编码与故障前缀均有实际断言。控制6110及失败9000使用同一冻结链。
原树696/696不替代主线复验；接受以当前主线build/dotnet/handoff证据及board为准。
build行长失败、三项错误诊断假设和撤销784最小复现保留原树，不计额外覆盖。
独立消费契约可实现性审查不冒称候选完整审查；候选审查由主控完成。
独立候选核验已确认回执/base/epoch、十文件完整历史范围和模式、三个current原树证据、
TRX的10+599+87=696真实通过、保留失败以及6110/9000完整冻结断言；
该核验限回执和关键测试，不替代主控生产语义审查与当前主线验收。

## 明确的诊断控制

effect1024的OwnerRequiredSkillModifier是冻结直接selector，不能因舰型/效果名称含导弹
而断言其产生mounted semantic binding。实际Caracal所选1024/5131的诊断列表精确为空，
仍逐字段比较冻结图/边、同一有序根的值位及重排；这不删除或放宽差分。
非空控制固定为T115已核tuple(effect6110,from547,target37,skill3319,operation6)，
domain=shipID、func=LocationRequiredSkillModifier，source ship的547明确赋值5，
由真实公开Control准入及独立冻结Store生成；至少查询charge.gun2/37，证明绑定参与数值图。
随后选择9000未知signature，需保留成功选择及失败选择的完整原序诊断并拒绝发布部分图。
诊断按所有字段及有序TargetIds比较，不能用跨调用只读容器的引用相等代替语义相等。
这些控制不扩数据资产、白名单、生产规则或旧源码读取窗口；旧失败日志/TRX留执行树供审查。
