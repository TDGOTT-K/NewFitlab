# 原生实例显式图与有序查询

`EveNativeGraphAdmission.Compile(instances, data, orderedSelections, orderedQueries)` 只消费真正
T114 实例计划、同身份 T113 数据、明确的有序 `(SourceId, EffectId)` 和 T112 `StaticAttributeQuery`。
生产不使用旧 Core、snapshot、反射或 oracle，不伪造 IndexSha256/FitHash。

## 输入与装配

先检查 Binding 全部字段、SubsetSha256、SourceManifestSha256，再验证并取得选择列表所有权，
然后验证并取得查询列表所有权，最后逐选择调用已接受 T115。
选择支持 0～256 项，根支持 1～256 项；null 集合/成员、空白 ID、非正数字 ID、重复键拒绝。
同一根不因 AllowDeclaredDefault 不同而成为两个根。超数量为 Budget，其他列表错误带原索引。
未知 source/effect 保留原 T115 错误。RequiresAdapter 独立拒绝，ResolvedNoTargets 保留空展开。
SemanticBindings 保留此前选择及失败选择的原序诊断；失败不发布部分图或编译程序。
边数超过 50000 拒绝并标识造成超预算的选择，不截断。实例 2048 上限由现有编译器检查。

图定义与实例属性按计划原序投影，边按选择、modifier ordinal、target ordinal 原序装配。
完整原始计划、展开、effect 来源、元数据及数据身份保留；数值执行顺序由现有编译器决定。
先以空根校验全图，结构错误不能由未知根或缺值根隐藏。

## 查询与只读结果

显式值及选择边修改的属性具有查询资格。其他属性有声明默认时，必须 AllowDeclaredDefault，
否则 DefaultNotAllowed；无默认则 MissingValue。未知 item/definition 分别为 UnknownItem/UnknownAttribute。
没有 snapshot 基线根，不补零，不把 ±0 与缺值混淆。
合法根按原请求顺序一次前缀编译，保留真实依赖缓存及 128 层限制。
遇到 UnsupportedCycle/UnsupportedQueryDepth 停止编译后续合法根，先前根仍可计算，预筛状态保留。
这些是能力限制，Fault 为 None，不冒充冻结算术故障；Location 保留编译器依赖位置。

成功 Query 不可外构，不发布可写图或状态，Evaluate 每次创建独立 AttributeState。
结果包含原请求序号、查询、状态、可空 Value/ValueBits、Fault/Location、原定义/实例、Origin 和
该目标全部原序边来源（选择序号、选择、effect 原记录及完整边）。结果列表只读。
首发数值故障保留原索引及成功前缀，后续合法根（包括更晚 Unsupported）为 NotEvaluated。
DefaultMissing 映射 MissingValue，其余算术故障映射 ArithmeticFault；预筛不可读状态不改写。
UnsupportedQueryIndex 仍记录原能力停止位置，即使它被较早数值故障遮蔽。

## 确定身份编码

RuleVersion=`native-explicit-graph-v1`；SHA256 为小写十六进制，属于原生冷身份。
字符串为 Int32 UTF-8 字节长度后接原 UTF-8；Int32/Int64 均小端，double 为 Int64 原64位。
布尔及可空数的存在位为单字节 0/1；可空数存在时紧随原64位或 Int32。列表先写 Int32 数量。

SelectionSha256：字符串域 `native-selection`、版本、有序选择数及每项 SourceId/EffectId。
GraphSha256：域 `native-graph`、版本；Binding 的 Format/SourceCommit/BuildNumber/
OfficialArchiveSha256/ManifestSha256；SubsetSha256/SourceManifestSha256/InputSha256/SelectionSha256；
原序定义 `(Id, DefaultValue?, Stackable, LowerBound?, UpperBound?)`；原序实例 `(Id, 属性数,
原序 AttributeId/ValueBits)`；原序边 `(Id, SourceId, SourceAttribute, TargetId, TargetAttribute,
Int32 Operation, PenaltyEligible, EffectId, PenaltyGroup, Formula存在位0)`。
图哈希不包含 roots，根顺序单独保留。来源和完整元数据由原计划及其输入/数据身份绑定。

## 有界验证和范围

四个固定 Rifter/Caracal 真实计划经过 T113/T114 公开准入，与同计划独立投影的冻结数值图对照。
选取 Rifter gyro 声明89/92、Caracal 船体声明1024/5131，执行冻结 Operation→Resolve→Bind 生成边，
再由冻结 DogmaEvaluator 求同一有序根；比较全部有序边、实例/定义/来源、semantic诊断及64位数值。
独立编码器对冻结图检验原生身份；空/单/多选择、选择/根/实例重排也有对照。
控制夹具沿同31原文件布局与公开准入，覆盖符号零、默认/缺值、故障前缀、赋值冲突、
循环与深度缓存、列表边界、身份失配、adapter拒绝、全图重复边结构错误与边预算。
非空 mounted 诊断控制使用已核定6110/547→37/3319/6的shipID/LocationRequiredSkillModifier，
对charge根执行数值差分；成功选择后未知9000签名的完整有序诊断和错误也对照冻结链。

该接口不推断完整效果集合，不提供编辑、默认根、指标、trace、Host、保存或运行资格。
五项 Pending 保持原语义；已知惰性数值故障隐藏循环/深度的编译器能力缺口未在本接口修正。

## 共享展开消费与前缀编译

CompileExpanded(instances, data, orderedExpansions, orderedQueries)消费同一实例计划的真正
EveDeclarativeEffectPlan；它不可外构，携带原SemanticBindings和只读边。跨计划对象明确DataBinding
拒绝，即使输入hash相同；外部列表取得所有权，重复选择、adapter、预算和全图错误保持原语义。
成功Query.Expansions保留原对象引用，不重新执行Operation/Resolve/Bind。
显式Compile仍可独立使用，二者共享验证、装图及查询路径。自动分类消费者应使用CompileExpanded。
两个入口的有序根规划统一调用DogmaProgramCompiler.CompilePrefix，一次验证全图、顺序缓存
依赖、回滚失败根新增依赖并构造成功前缀一次。原序号、资格预筛、故障遮蔽和Unsupported位置不变。
