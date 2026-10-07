# 普通Host消费已验原始常规弹药检查

T146只在T144/T143/T145真实主线验收后施工：消费原CreateWithGroups Host、
EveOrdinaryChargeValidation.Validate及公开组合参考，不复制规则或自算配对期望。
源码与参考接口均已存在；卡的depends表达实际产物消费，不能按草稿提前启动。

## 执行顺序与边界

普通请求一次实例准入成功后立即Validate原Plan一次，再进入原CompileWithInstallation、
CreateWithGroups、CompileExpandedQualified、Consume与CompleteUser。两个Host入口同一Prepare。
实例结构拒绝保持最早，ChargeValidation=null。LimitedComplete继续；Rejected或Unsupported
均停止应用/规划/图/资格/用户求值，保存原charge对象。成功charge在所有后续结果保持原引用。
解释仍直接BeginQualifiedExplanation，不先Evaluate；不重复准入、展开、构图或求值。

T145实测合法实例的坏pair异常先于累加状态及占位诊断，因此charge放在普通应用前。
T114整包结构拒绝仍先于charge；T145末两独立旧入口观察已证明它不等同旧逐module首故障。
不绕过新准入、不宣称完整Analyze首故障，未知特殊pair保持明确Unsupported。
无charge LimitedComplete不代表裸武器完整旧Analyze资格；五Pending与完整安装/动作保持。

## 最小公共结果决定

两个既有Host结果类各增加只读`EveOrdinaryChargeResult? ChargeValidation`，直接保存原对象。
保真实internal 3/4/6参数无optional构造，新末尾charge的7参数构造集中赋值，6参数委托7(null)。
保既有所有方法、属性及枚举0–4；仅末尾追加`ChargeRejected = 5`。
两类State在GraphAdmission解引用前识别非LimitedComplete的charge；更早InstanceRejected优先。
显式两入口走原3参数链，charge与application/qualification仍null；不增加JSON/CLI包装或协议。
Validate结果公开Status而非Succeeded，不新增第二套配对成功布尔或复制失败/来源集合。

生产最窄仅EveOrdinaryStaticService、EveNativeStaticService及EveNativeStaticExplanation三个文件。
不改Admission ChargeValidation/Effects/Qualification/Graph/Dogma/Kernel；共享Kernel API不变。

## 旧控制的局部精确演进

NumericHostBoundary构造/枚举断言改为3/4/6/7与0–5，保原3/4/6真实反射调用及原对象断言，
新增7参数ChargeValidation Same及所有旧签名/显式入口null断言，不用optional替代旧签名。
Missing_qualification_metadata的default9000合成请求只局部去charge，保planning原错误/nulls。
OrdinaryFaultTests的NumericFault控制及OrdinaryBoundaryTests的GraphRejection控制同样仅局部
去无关合成charge，保原用户fault、64位、前缀、索引、未读后缀和图拒绝原用途。
PilotFormulaFault必须保charge与101触发，只在该方法派生数据补type20显式604=30、
604定义unit115及单位115；不改212/公式/标量/伤害字段、公共夹具或冻结期望。
其他实际失败需有界报告，不能通过改断言、生产绕过或公共fixture加白名单凑过。
定向实际七失败的精确局部输入演进见ordinary-charge-host-focused-fix；新增InstallationBoundary
只有MissingDogmaStaysTypedAndPreservesLaterSlots允许去484模块无关charge，其余方法不授权。

## 接线验收

新Host/Static/Ordinary/Charge测试复用T143/T142及T145固定真实输入：两个入口逐项检查
合法/拒绝/unsupported、失败Code/Message/Details/Issues/null、原pair/读取前缀及所有来源身份。
T145十二组合准确区分：两结构例InstanceRejected/no charge；合法同module/gyro状态对照
保持实际请求及应用拒绝；坏pair先charge拒绝；合法占位保原完整安装诊断；双坏pair换序
保group/size不同首异常。完整公开参考不修改，不把仅新Host结果作旧期望。
原no-charge输入必须另核现有自动闭环可否触达，拒绝保真实原因，不强迫裸武器旧入口成功。

核原Plan/Data、pair/module/charge/attempt来源对象Same；成功后application/planning/graph/
qualification失败仍保原charge对象，拒绝无假图或数值。原129链、256用户预算、单session/
state或Replay、所有合法十二全图/全根数值和解释回归实际运行，完整读取/字段/顺序不裁。
交错请求/封闭旧结果及显式入口兼容保持；两结果State不得空解引用。
无需新逐一镜像已有配对规则测试；新增针对跨层顺序/对象传播/兼容的必要断言。

写域仅上述三生产文件、NumericHostBoundary/OrdinaryFault/OrdinaryBoundary三个精确旧测试、
InstallationBoundaryTests的上述唯一方法、
新Host/Static/Ordinary/Charge目录、native-ordinary-static-service规格、
native-ordinary-charge-host规格及requests/T146。不改公共fixture/冻结期望/比较器/原卡。
固定SDK/锁/源/audit，数字前首次Seal及数字后Check；完整180/600/60预约唯一窗口。
五Pending、完整首故障/Analyze/Compile、兼容、战斗、注册、性能和产品门控均保持。
