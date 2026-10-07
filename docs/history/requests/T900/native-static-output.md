# T900：原生静态结果的只读输出投影

状态：T117已精确集成并在当前main固定build/dotnet/handoff后接受；输出契约已按实际对象核定。
本请求批准T118有界冷端实现，供后继CLI/MCP/UI复用，不发布网络协议或持久文件兼容承诺。
允许Host/Static/Output/、对应集成测试Output/、输出规格与T118专属requests；治理由主控维护。
不改T113～T117、Kernel、规则、冻结参考、原测试helper或现有CLI/MCP入口。
主控实际model核定及独立只读范围/API审查通过；unit从InstancePlan.Data.Units取得，
default/实例数值Bits由DoubleToInt64Bits直接投影。无生产接口缺口，不需改项目引用。
GraphRejected保留已经取得的semantic诊断，InstanceRejected的未到达诊断为null。
独立审查仅涉及契约/范围/实际成员，不代替产物语义评审、冻结差分或主线验收。

## 接口与格式

新增NEngine.Host.Static.Output.EveNativeStaticOutput.Serialize(EveNativeStaticResult result)，返回UTF-8 byte[]。
它只投影已取得的结果，不接服务/输入或调用Evaluate，不读取文件，不查询旧DLL，不缓存可变全局状态。
每次返回独立输出字节；借助显式writer或简单冷DTO实现，不反射遍历整份Data及重复巨大Raw记录。
默认System.Text.Json转义、紧凑JSON、固定属性顺序、camelCase属性名；枚举为现有成员原名字符串。
不需要反序列化API。数字用原double；同时每个double字段带对应Bits，16位小写十六进制原位，
缺失数字和Bits均显式null。整数保持整数类型；不把long位模式放入JSON浮点数。
这是只读结果格式v1，不是配装保存格式、内部检查点或执行trace。

顶层固定字段：format="native-static-output-v1"、state、instanceError、graphError、instancePlan、
queryPlan、semanticBindings、evaluation。未到达的阶段为null，不伪造未取得的输入/图身份。
Evaluated不是所有根成功，输出不新增success/valid/complete推测来替代底层状态。

## 字段映射

- instanceError：原Category/Path/Detail/Source；graphError：原Category/Path/SelectionIndex/
  GraphError/Location/EffectError；嵌套EffectError保留Category/Code/Path/ModifierIndex/Detail/Source。
- instancePlan：原InputSha256/Binding/SubsetSha256/SourceManifestSha256及Id/Name/Notes/FolderId/Tags；
  pending对象含Effects/ChargeCompatibility/ActivationApplicability/Installation/Resources原枚举。
  DeclaredStates、Diagnostics逐成员原序；Instances逐原序，保留Id/TypeId/GroupId/CategoryId/
  OwnerId/ShipId/LocationId/OtherId/Online/Overheated/TypeSource。
  每实例RequiredSkills投影为[{skillTypeId,level}]，Attributes为[{attributeId,value,valueBits,origin,source}]；
  这两种整数键映射按键升序输出，语义有序列表均不排序。无需导出所有Data/Definitions。
- queryPlan：原RuleVersion/InputSha256/Binding/SubsetSha256/SourceManifestSha256/
  SelectionSha256/GraphSha256、Selections、Queries、Expansions；不重复InstancePlan。
  每选择保留SourceId/EffectId；每根保留ItemId/AttributeId/AllowDeclaredDefault，不导出计算属性Key。
  每展开保留原身份四项InputSha256/Binding/SubsetSha256/SourceManifestSha256、SourceId/EffectId/
  State/EffectSource/Edges。边保留所有原成员，包括Formula=null，不转成实际执行记录。
- semanticBindings：GraphAdmission原列表，阶段未到达时null；完整成员及TargetIds原序，
  不把BoundPayload或静态consumer声明写成运行资格已通过。
- evaluation：Results、CompletedRootIndices、FirstFaultIndex、UnsupportedQueryIndex原值及原序。
  每结果保留RequestIndex/Query/Status/Value/ValueBits/Fault/Location/Origin/Modifiers；
  itemId为实际Item.Id或null，引用instancePlan.instances，不再次复制整实例。
  definition为实际Definition或null，保留Record/Name/UnitId/DefaultValue/DefaultValueBits/
  Stackable/MinAttributeId/MaxAttributeId；unit为Plan.Data.Units对应真实单位的Record/Name或null。
  Modifiers完整保留SelectionIndex/Selection/EffectSource/Edge，不排序、不丢未贡献边。
- Source/Record/TypeSource/EffectSource一律用记录引用：Table/Id/Status/Sources。
  每来源含File的Path/Bytes/Sha256/GitBlob及Line，全部重复来源原序；不包含Raw/RawLine。
  文件身份加原行定位已能查回固定来源，不能只留第一条、只留ID或伪造来源。

所有列出的nullable成员显式null；空列表为[]；无值不补零；不对fault/Unsupported或diagnostics再推断。
输出数值与身份只拷贝实际字段；不能重新计算规则、图hash、原输入hash或改变五Pending。
按需分小文件，单个源码文件仍受400行/120字符限制，不能用复杂通用序列化框架替代有界投影。

## 验收与边界

用真正服务字节入口产生Rifter和Caracal结果；解析输出逐字段对照服务对象，
数字输出逐64位对照独立冻结Operation→Resolve→Bind/Evaluator，不从输出抄期望。
可只读复用ServiceAssertions.Check，它已独立核NON_FINITE；不得修改旧Graph helper的错误码。
覆盖输入拒绝优先、选择/adapter/graph拒绝、semantic成功及后来拒绝、两真实请求和重排；
未知item/attribute、默认未授权/缺值、±0/defaultBits、数值故障前缀/后缀、Unsupported、无目标展开；
所有身份、来源多条、单位、五Pending及诊断均实际断言。控制来源无需巨量原文快照。
同结果重复序列化在不同culture下字节相同；不同结果交错/有界并发无污染；修改返回byte[]不影响原结果。
保持已有基线测试，固定raw+patched封存后build→dotnet→handoff，零警告/失败/跳过；
验收前主控核NuGet原生缓存真实时间，最多两轮有因修复后停止上报。固定suite定义和预算不改。
主控完整单包评审、精确集成和当前源码证据后accept；CLI文件加载及真实进程另卡。

## 正式产物与评审

worker50a59b807b2d965525916ab3da487ec4da6ae0a0精确集成main
cc33f3dc7ea4611948139fbd63d5988faba13e3a；七文件完整主控语义评审及scope通过。
显式冷DTO仅投影已有结果，nullable/错误/五Pending/semantic诊断保持；只有整数键映射排序。
所有double及默认值有原64位Bits，单位取真实记录，完整来源按原序，不输出Raw或执行trace。
34新增测试逐字段/固定属性顺序/原64位检验，复用独立Store和冻结同图同有序根断言；
两真实请求及重排、拒绝优先、部分/fault/Unsupported前后缀、多来源和文化/所有权均已审查。
原失败六例及有因修复证据留原树，两请求保存实际来源/空根Budget/固定文化环境最小复现。
原树build102586、dotnetc8f7的10+667+87=764/764、handoff0394均current；
原树通过不替代main固定build→dotnet→handoff与正规accept，接受状态以board为准。
