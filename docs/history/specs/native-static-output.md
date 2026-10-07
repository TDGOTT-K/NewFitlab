# 原生静态结果的只读 JSON 输出

`NEngine.Host.Static.Output.EveNativeStaticOutput.Serialize(EveNativeStaticResult)`
返回每次独立拥有的 UTF-8 `byte[]`。它只投影已取得的服务对象，不调用 Evaluate，
不读取文件、不重算身份或规则，不保存可变请求状态，不依赖旧 DLL。

格式为 `native-static-output-v1`，紧凑 JSON，System.Text.Json 默认转义。
所有属性以显式冷 DTO 的声明顺序输出；枚举使用原成员名，属性名为 camelCase。
double 同时输出原数值及 `<字段名>Bits`，后者是原 64 位的 16 字符小写十六进制。
缺失数值及 Bits 均为 null；整数保持整数，空列表为 []。只有属性和必需技能的整数键映射升序，
其余列表保留原对象顺序。nullable 成员显式保留 null。

顶层顺序为 format、state、instanceError、graphError、instancePlan、queryPlan、
semanticBindings、evaluation。InstanceRejected 的图阶段字段为 null；GraphRejected 保留
实际实例计划及已经产生的 semanticBindings，但 queryPlan/evaluation 为 null。
Evaluated 保留每根实际状态，不增加 success/valid/complete 推断。

- instanceError：category/path/detail/source。graphError：category/path/selectionIndex/
  graphError/location/effectError。effectError：category/code/path/modifierIndex/detail/source。
- instancePlan：inputSha256/binding/subsetSha256/sourceManifestSha256、id/name/notes/folderId/tags、
  pending、declaredStates、diagnostics、instances。pending 保留 Effects、ChargeCompatibility、
  ActivationApplicability、Installation、Resources 五个原枚举。声明状态及诊断逐成员保留。
  实例保留全部身份、关系、Online/Overheated、typeSource，requiredSkills 为 skillTypeId/level 数组，
  attributes 为 attributeId/value/valueBits/origin/source 数组；不导出完整 Data 或 Definitions。
- queryPlan：ruleVersion、四项数据/输入身份、selectionSha256/graphSha256、selections、queries、expansions。
  binding 保留 format/sourceCommit/buildNumber/officialArchiveSha256/manifestSha256。
  选择为 sourceId/effectId，查询为 itemId/attributeId/allowDeclaredDefault，不输出计算属性 Key。
  展开保留四项身份、sourceId/effectId/state/effectSource/edges，边保留全部原成员及 formula=null。
- semanticBindings：sourceId/effectId/modifierIndex/targetAttribute/bindingState/targetIds/
  consumerState/executionState/ruleVersion。静态绑定成功不表示运行资格已验证。
- evaluation：results/completedRootIndices/firstFaultIndex/unsupportedQueryIndex。
  结果为 requestIndex/query/status/value/valueBits/fault/location/origin/itemId/definition/unit/modifiers。
  itemId 引用实际实例或为 null；definition 保留 record/name/unitId/defaultValue/defaultValueBits/
  stackable/minAttributeId/maxAttributeId。unit 从实例计划的真实 Data.Units 取 record/name 或为 null。
  modifiers 保留 selectionIndex/selection/effectSource/edge，包含未贡献边，不排序。
- 所有记录引用为 table/id/status/sources。sources 保留每一条 file/line，file 为
  path/bytes/sha256/gitBlob；保留重复来源原序，不输出 Raw 或 RawLine。

集成测试通过真正字节请求产生 Rifter/Caracal 服务结果，逐字段对照实际对象；
ServiceAssertions.Check 对独立冻结 Operation→Resolve→Bind 同图同有序根检验数值、位模式和故障。
拒绝优先级、部分状态、默认/缺值、符号零、数值故障前后缀、Unsupported、空展开、semantic 诊断、
身份/单位/全部来源/五 Pending、列表重排及不同 culture、交错、有界并发与字节所有权均为断言范围。
固定运行环境开启 globalization-invariant，culture 测试使用可写 InvariantCulture 克隆，
实际改变四种小数分隔符及负号，不依赖该环境不可创建的命名 locale。

这是冷输出投影，不是配装保存兼容格式、实际执行 trace、CLI/MCP 命令或完整静态产品验收。
