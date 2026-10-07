# 普通模块声明状态诊断

`EveOrdinaryStateValidation.Validate(EveFitInstancePlan instances)` 只消费实例计划中的已准入 Data，
返回只读 `IReadOnlyList<EveOrdinaryStateDiagnostic>`。不再次准入、展开、构图或求值，不修改实例。
按模块原序检查请求 Active 或 Overheated 的模块；同一模块先 Active 后 Overheated。
未请求这两个状态的模块不做状态发现，弹药、技能、舰船和角色不参与模块状态诊断。

Active 排除 effect16 后查找 category1/2：有 activation 且多 default 优先报歧义；
恰一非16且 category1/2 的 default 适用；否则只认可既有 `EveOrdinaryJumpPortal.Reviewed`
精确签名例外；剩余 activation 报无唯一 default；没有 activation 时未知类别报未解释；
其他为不适用。多个被动 default 本身不构成歧义。过热独立以 category5 判定，不要求 Active。
“适用”仅表示仍需配装验证，不能推断机制、安装、资源、动作或弹药资格。

三类状态拒绝保持冻结 Code、Message、输入 InstanceId 和 Details=null：
`MODULE_ACTIVE_NOT_APPLICABLE`、`MODULE_ACTIVE_STATE_UNRESOLVED`、`MODULE_OVERHEAT_NOT_APPLICABLE`。
缺 typeDogma 返回单条 `DataMissing`，Code=`SDE_RECORD_MISSING`、Message=`typeDogma:<typeId>`，
不伪造无效果。此数据诊断的 Details=null，来源通过原模块 TypeSource 定位；缺失的 DogmaSource=null。
实例准入允许缺 typeDogma 的空属性语义不能替代请求状态发现的必需记录。
无合法实例计划时不能调用本入口，Online/身份等输入错误仍在实例准入阶段优先拒绝。

诊断 Kind/Reason 是枚举，Module、DeclaredState、TypeSource、DogmaSource 保留原对象引用及全部来源。
ModuleIndex 是零起始输入 items 位置；InstanceIndex 是含角色、舰船、弹药的原实例列表位置。
InstanceId 仅移除准确的一次 `module.` 前缀，例如 `module.module.a` 对应输入 `module.a`。
返回列表底层不可写，后继应用可直接保留整份列表，无须重建诊断或另做数据准入。

## 参考与验收边界

冻结提交 `d45e7547f6daba2a9d94707ac30d85b2e60b59c8`，公开 `EveModuleConfigurations.Describe`
提供状态发现期望；公开 `EveFitting.Analyze` 提供实际错误期望，未修改原版或参考夹具。
T127 十二合法变体应无状态诊断，两真实 gyro1 拒绝逐项比较 Code/Message/id/Details/次序。
独立合成控制经公开数据与实例准入后比较空效果、仅16、被动 default、多 default、非default、
未知类别优先级、仅过热、多拒绝/重排、缺记录、输入优先及 jump portal 精确正反例。
控制舰带明确未支持效果，Analyze 的完整覆盖为 false；只比较状态发现及状态错误，
不将合成控制包装成全图成功。真实完整图及全部根逐64位验收由 T129 承担。

普通主应用已在数据绑定后调用本入口一次，直接保留完整StateDiagnostics原列表；
状态拒绝优先于效果错误且不发布Plan，Host沿ApplicationRejected返回、无图或数值。
五项Pending保持；独立检查及主路径范围分开验收，结果接法见native-ordinary-static-service。
