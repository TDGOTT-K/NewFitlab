# T900：初始计算解释的只读JSON投影

状态：T120的e51fd18完整单包与独立语义审查、精确集成2373b409及main实际accept均通过。
T121的4997743十文件完整及独立语义/回执审查、scope、精确集成0192333与mainaccept通过。
main数字02d7f52为958/958、157.071秒，build8fe1e95为14.723秒；首失败/原树完整保留。
实际成员/权限/非有限冻结接法的独立只读预核通过，无需修改现有生产接口或旧helper。
授权来自static-workflow-scope的同快照解释与CLI/MCP复用，不解除机制或产品门控。

## 接口与范围

新增NEngine.Host.Static.Output.EveNativeStaticExplanationOutput.Serialize(
EveNativeStaticExplanationResult result)，只投影已取得结果并返回独立UTF-8 byte[]。
允许Host/Static/Explanation/Output/、对应集成测试目录、新规格和T121专属requests。
不改T120生产、T118输出、T119文件/CLI、Admission、Kernel/API、旧helper、冻结、项目/包。
不接服务/request、Evaluate/Replay、构图/编译、文件/网络或保存，不由数值反推公式。

## 固定格式及原数值

顶层format="native-static-explanation-output-v1"、result、explanation，按此序输出。
result直接复用T118 Serialize：Host内部用原InstanceAdmission/GraphAdmission及
Explanation?.Evaluation构造EveNativeStaticResult，复用既有internal构造，不调用求值。
嵌入T118完整JSON对象，必须与同一原对象T118独立输出逐字段/字节语义一致；
可用Utf8JsonWriter.WriteRawValue保留原字节，不修改T118 DTO或另写它的投影逻辑。
InstanceRejected/GraphRejected仍正常序列化，explanation=null；原状态/错误/五Pending
仍在result，不能推断valid/success/complete，也不能把拒绝对象当输出入口错误。

explanation字段顺序为events、slots、reads，各列表严格原序，空为[]，nullable显式null。
事件保存全部原ReplayEvent字段、原Key、可空RelatedKey与完整原Modifier来源。
Key仅itemId/attributeId；modifier按T118语义完整selectionIndex/selection/effectSource/edge，
不能从静态边生成未执行事件。槽保存全部原ReplaySlot、Key、itemId、definition、unit、
explicitValue（value/origin/source）、origin、baseSource；定义/单位/记录沿原对象，含单位0。
读取保存RequestIndex/RootOrdinal/Slot/Key及原Result.RequestIndex引用；完整结果位于result.evaluation，
不重新推断或计算读取规则，故障/Unsupported后的根不能凭槽预计算而成为读取。
events采用扁平字段：kind/slot/modifierId/operation/sourceKind/relatedSlot/nodeIndex/
formulaOperation/group/rank，随后input/operand/factor/penalty/result（每项紧跟Bits/Class），
最后fault/key/relatedKey/modifier；slots采用slot/value/valueBits/valueClass/fault/key/itemId/
definition/unit/explicitValue/origin/baseSource。reads为requestIndex/rootOrdinal/slot/key/resultRequestIndex。
这里的事件是初始拓扑求值，读取是有序根访问，不能命名为冻结递归trace或运行历史。

记录仅table/id/status/sources；每来源file含path/bytes/sha256/gitBlob及原line，
全部重复来源保留原序，不导出Raw/RawLine或完整Data/重复实例数组。
定义保留record/name/unitId/defaultValue/defaultValueBits/stackable/minAttributeId/maxAttributeId，
单位保留原record/name或null；来源缺失不能关联默认记录。

事件的Input/Operand/Factor/Penalty/Result和槽Value均投影原double的三项：
字段本身为有限原JSON number或null，<字段>Bits为16字符小写原64位或null，
<字段>Class为finite/positiveInfinity/negativeInfinity/nan或null。
未取得值三项全null；实际非有限尝试只将JSON number设null，保留真实Bits与Class，
不能使用JSON裸Infinity/NaN、字符串冒充number、补零、夹紧或丢失已发生故障的尝试值。
有限±0须保留原位；整数保持整数，枚举按原成员名；默认转义、紧凑JSON、固定属性顺序。
重复调用独立字节所有权、culture不改变输出，不使用可变static/cache。

## 验收与启动条件

从真实T120入口取得Rifter/Caracal及实例/选择/根重排结果，逐字段核完整JSON。
复用既有冻结图/helper核同图原64位、有序状态与实际Apply步骤；不重建或改冻结期望。
拒绝优先级、source/assignment/排名/bound故障、默认/缺值/单位0/来源、循环/深度、
fault遮蔽Unsupported、预计算未读取后缀、空编译集合、全部operation与实际非有限尝试覆盖。
实际非有限通过合法准入数据触发原Replay取得；不能外构伪造解释结果替代真实生产路径。
具体正/负非有限用有限±Double.MaxValue的同号加法溢出取得真实Apply；JSON的number=null，
Bits为真实Infinity原位、Class按符号，Evaluation仍是实际ArithmeticFault/NonFinite。
该用例沿ServiceAssertions.Check的独立冻结路径核真实NON_FINITE，不能直接套
ExplanationAssertions.Check的NativeGraphOracle旧ATTRIBUTE_NONFINITE映射；不修改旧helper。
T121自己的断言再核全部原解释字段和故障尝试。Reads的引用须是原Evaluation同一个Result对象，
不能只比较索引或用预计算槽代替实际读取。
±MaxValue的实际Apply有Modifier但RelatedSlot不存在，因此RelatedKey及JSON relatedKey为null；
控制须精确核这两个null，不能从Modifier反推相关槽。两新增错误非空假设的首轮失败保留，
实际suite退出后仅修本人控制，原NON_FINITE/原Bits/Class/全字段不动，按两轮固定上限继续。
全部实际事件字段、空值、Modifier/RelatedKey、槽来源与读取引用精确核对，不只看最终值。
只读结果/字节所有权、交错/有界并发及改变小数分隔符/负号的culture控制实际断言。
保留原全部断言/逐位检查；普通路径及T118 JSON输出的原断言不得修改。
任务packet必须实测有界，固定build→dotnet→handoff原180/180/60秒，两轮有因上限。
主控完整单包评审、精确串行集成、当前main必要验证后accept；本请求本身不是产物验收。
