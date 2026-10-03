# 原生初始计算解释 JSON 输出

`EveNativeStaticExplanationOutput.Serialize(EveNativeStaticExplanationResult result)` 位于
`NEngine.Host.Static.Output`，返回独立拥有的 UTF-8 byte[]。入口只投影已取得的对象，
不准入、求值、重放、构图、读写文件或网络，不接服务或请求。

紧凑 JSON 顶层按 format/result/explanation 顺序输出；format 为
`native-static-explanation-output-v1`。result 使用原 InstanceAdmission/GraphAdmission 和
Explanation?.Evaluation 构造 Host 内部原结果，直接嵌入 T118 Serialize 的完整原字节。
实例或图拒绝仍正常输出，explanation=null，原错误优先级、身份与五 Pending 不变。

explanation 按 events/slots/reads 顺序，列表保持原序，空为 []，nullable 显式 null。
events 扁平字段为 kind/slot/modifierId/operation/sourceKind/relatedSlot/nodeIndex/
formulaOperation/group/rank，随后 input/operand/factor/penalty/result 各紧跟 Bits/Class，
最后 fault/key/relatedKey/modifier。Key 为 itemId/attributeId；modifier 保存完整原
selectionIndex/selection/effectSource/edge，原边全部成员含 formula=null。

slots 为 slot/value/valueBits/valueClass/fault/key/itemId/definition/unit/explicitValue/origin/baseSource。
definition 沿 T118 的 record/name/unitId/defaultValue/defaultValueBits/stackable/minAttributeId/
maxAttributeId；unit 为原 record/name 或 null，单位0保留。explicitValue 为
value/valueBits/origin/source。record 为 table/id/status/sources，每来源为 file/line，
file 含 path/bytes/sha256/gitBlob，保留全部重复来源原序，不导出 Raw、RawLine 或 Data。

reads 为 requestIndex/rootOrdinal/slot/key/resultRequestIndex，指向 result.evaluation.results
的原结果。只投影已到达读取，不因预计算而补入故障或 Unsupported 后缀。

事件五项及槽 value 保存 number/Bits/Class。有限值为原 JSON number、小写16位原64位、finite；
非有限尝试为 null number、真实位与 positiveInfinity/negativeInfinity/nan；未取得三项均 null。
有限值、显式值和默认值保留符号零；整数仍为整数，枚举为原成员名。
使用默认 JSON 转义，顺序固定，culture 无影响，无可变 static 或缓存。

测试从真实 T120 Host 入口取得两舰及实例/选择/根重排，用原 ServiceAssertions、
ExplanationAssertions 与独立冻结同图同根核全部原64位和真实 Apply，逐字段核输出。
合法有限 ±Double.MaxValue 同号加法产生真实正/负 Infinity Apply，沿 ServiceAssertions
的 NON_FINITE 冻结路径核 ArithmeticFault/NonFinite，再核原解释字段与输出位模式。
未实际生成 NaN；nan 是投影分支，未声明冻结已验证。原测试/helper/冻结期望未修改。
控制覆盖九种 operation、默认/缺值/未知/单位0/重复来源、source/assignment/排名/bound 故障、
循环/深度/有序缓存、故障遮蔽 Unsupported、预计算未读后缀、空编译根、只读集合、
字节所有权、交错、八个有界并发输出及实际改变小数分隔符和负号的 culture。

这是初始拓扑计算及有序根读取的输出，不是冻结递归 trace、运行历史、保存兼容协议、
CLI/MCP 命令或完整配装/运行资格。现有产品门控不改变。
