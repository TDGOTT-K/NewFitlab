# 原生图资格读取桥梁

范围T136：消费已验T134分段编译，复用当前原生图消费者。只交付资格读根规划与顺序读取，
不启用普通Host业务规则，不把读取完成称Installation/Resources通过。T137独立准备校准参考；
后继规则/Host卡消费实际API，不能在这张卡塞入完整规则迁移。

## 冷准入与构图

新增EveNativeQualificationRoot(ItemId, AttributeId)和不可外构AdmittedEveNativeQualificationRootPlan。
EveNativeQualificationRootAdmission.Admit(instances, orderedRoots)取得列表所有权，绑定真正同一
实例对象；允许空列表及重复根，null列表/成员、空ID、非正attribute、未知实例/定义明确typed拒绝。
无显式值且无默认值不补零，保到实际读根时DefaultMissing。根值读取允许真实声明默认，不套用户
AllowDeclaredDefault政策。真实Item/Definition/Unit/ExplicitValue/Origin/BaseSource从实例数据推导，
不能接收外部伪造的来源或规则记录。此准入不检查业务单位、容量或资源规则。

新增CompileExpandedQualified(instances, data, expansions, orderedQueries, rootPlan)，保原四参入口。
先核同实例引用及现有数据绑定，复用原展开/选择/用户列表验证和装图，不重复展开或构图。
Planner调用一次CompileSegmentedPrefix，独立资格槽和原用户rootIndices；仅停止段User才映射
用户unsupported索引。图结构错误仍拒绝；资格unsupported保前缀，不访问用户闭包。
资格根不占用户1–256预算或用户重复政策；256用户加额外资格必须合法，257仍拒绝。
原GraphSha256编码和RuleVersion不变，额外有序根身份独立RootPlanSha256，绑定实例/数据身份。
旧真实构造签名全部保留；不以可选参数替代旧签名，不改Kernel API或原JSON投影。

## 顺序消费

Query新增BeginQualifiedEvaluation和BeginQualifiedExplanation，分别只创建唯一初始状态或唯一
Replay，不读取任何资格根；返回不可外构session，不暴露可写状态。旧无资格Evaluate/Explain不改。
session提供ReadNextQualificationRoot，按原序返回独立typed读取尝试，包含ReadIndex/Key/Slot、
Status/Value/ValueBits/Fault/Location及全部真实来源、原目标modifier来源；业务规则由后继消费。
数值fault终止资格后缀；unsupported只有编译能力信息，不能伪装数值Get或AttributeFault。
实际Reads与能力停止信息分开，未读后缀没有读取记录。资格故障不塞用户FirstFaultIndex。

CompleteUserEvaluation(releaseUserReads)或CompleteUserExplanation(releaseUserReads)仅在业务允许、
资格全部实际读取成功且无fault/unsupported时进入原用户读循环。否则保原用户准备错误，其余
合法/被能力停止项NotEvaluated，成功索引为空、FirstFaultIndex=-1、用户解释Reads=[]。
Complete不自动排空资格后缀、不重新编译/创建state/Replay；同根只沿原程序计算一次。
第一次Complete封闭实际只读历史并缓存结果；同决定重复Complete返回原结果，不重复读取；
不同决定或封闭后继续ReadNext明确拒绝。这只是冷session的游标/终止/结果缓存，不造令牌框架。
根读取结果只标Completed/Faulted/Unsupported/BlockedByConsumer等真实状态，不称业务Passed。
若qualified Query的Evaluate/Explain保便利行为，只能明确为排空读根后发布用户，不执行业务规则；
后继普通Host必须用session。空资格与原单段值/状态/元数据/事件/用户ordinal兼容。

这项顺序API有真实原因：冻结每根数值成功后立即检查单位，全部资源读完才检查负值/超限。
不能在Begin提前读取全部资格根，让后续PG算术fault遮蔽较早CPU单位错误。CPU超限也不能早停。
T136不实现这些单位/规则，只验消费者早停确实不读后缀，并能保留下次规则消费所需的单位/来源。

## 验证与边界

保全部旧Graph/Query/Explanation及T134断言；测试同对象绑定/所有权/空根/重复与重叠、256/257、
129跨段缓存隔离、段内顺序/回滚、资格fault先于后unsupported、用户fault/unsupported和准备错误。
session Begin零读、消费者早停、封闭只读历史/重复Complete、独立状态/Replay；逐64位及fault，
解释用户RequestIndex/RootOrdinal不偏移，同槽单次计算/一次Replay与原来源对象引用真实断言。
冻结公开求值或已验单段为参考，不自写期望算术；完整同根惰性、全Analyze资格仍未证明。
写路径限任务图Graph精确文件、新Qualification目录和独立测试/规格，不改Host/输出/业务规则。
