# 普通效果应用

`EveOrdinaryEffectApplication.Compile(instances, data)` 消费真实 T114 计划和同身份 T113 数据。
Binding 全字段、SubsetSha256、SourceManifestSha256 不同先返回 DATA_BINDING；同身份不同对象可用。
生产资格由通用声明操作、选择器、状态顺序与冻结特殊分支决定，不按样本 TypeId/效果元数据放行。
范围仅为现有普通准入可达的 ship/module/charge/skill；没有新增 implant、drone、context 等入口。

## 应用与输出

按 Instances 原 ordinal、TypeDogma.Effects 原 ordinal 遍历，不排序、去重或从请求重建实例。
TypeId=0 的 pilot 跳过；没有 typeDogma 或空 effects 不生成虚构效果。
coverage 保存实例/效果 ordinal、source/type/group/category、effect ID/name/category/default、
online/overheated、可空 DeclaredState、完整 typeDogma/effect 来源和结果/目标数/错误。
DeclaredState 缺失不伪造 false 声明；门控中读取缺失 active 的结果为 false。

成功Plan不可外构，保原InstancePlan/身份与只读原序Expansions、Coverage、SemanticBindings。
声明仅调用一次EveDeclarativeEffectExpansion；命令式导弹技能原效果位置展开；
资源后置追加可信effect16，角色212公式沿native-pilot-missile-damage。
原对象直接交给
`EveNativeGraphAdmission.CompileExpanded(plan.InstancePlan, data, plan.Expansions, queries)`。
图入口保留自身查询预算和资格规则，应用成功并不承诺任意 roots 可编译。

未知操作/选择器及semantic payload签名由T115原接口判定；保原错误Category/Code/Path/
ModifierIndex/Detail/Source、运算、选择器与目标/边字段顺序。
合法空目标为ResolvedNoTargets并保空边Expansion；未支持空modifier是adapter缺口，不冒充空目标。
命令式技能仅走原可信入口，显式空声明仍RequiresAdapter。
失败效果无部分展开，应用失败无Plan；仍原序收集全部coverage/semantic及各行错误。
绑定后状态仅Validate一次，StateDiagnostics保完整原序引用；状态首错CoverageIndex=null。
原二参Compile没有状态拒绝时Error保留首个效果或后置阶段错误；SkillDiagnostics为空、HullValidation=null。
CompileWithInstallation在绑定通过后一次Validate原Plan的舰体来源，再直接投影原InstancePlan.Diagnostics；
普通舰体拒绝、状态、技能、安装优先于
原序效果及后置资源/角色错误；完整安装、coverage及semantic诊断仍保留。Host失败无图/数值。

## 原技能诊断投影

SkillDiagnostics封闭只读，保原序及Diagnostic原引用；Code=SKILL_REQUIRED，
Message=`{InstanceId} requires {SkillTypeId} level {RequiredLevel}.`。
Details八字段：FieldPath、目标TypeId、InstanceId、ResourceId=skill_level、Used=原actual、
Limit=原required、SkillTypeId、Dependencies=[目标id,skill实例id]；不添AttributeId。
Origin保原Target/Skill、六对中实际AttributeId/LevelAttributeId、RequiredSkill/RequiredLevel及定义、
skill280的SkillLevel/SkillLevelDefinition；Value的64位、Origin与完整Source保持。
不补默认值、重算技能/队列、重复准入或制造trace。首错Skill=5追加，旧0–4保持，
Path=首原diagnostic.Path、CoverageIndex=null；DataBinding失败列表空。
四/五/六/七参真实internal无optional签名保留，委托末尾HullValidation的八参；
四/五/六参技能列表空，七参保原只读列表；旧构造HullValidation=null，八参直存原舰体结果。
T149六Analysis的独立旧Compile仍为EVE_COMPILE_COVERAGE；此有界首错不冒充完整旧首错。

## 原舰体冷检查绑定

HullValidation直接保存EveOrdinaryHullValidation.Validate(originalPlan)的结果与原Plan/模块/规则/来源引用。
Hull=6追加，原0–5不变；普通Rejected首错Code=HULL_RESTRICTION、Path=首原Details.FieldPath，
CoverageIndex=null。仍收集各层完整原序状态、技能、安装/Slots、coverage及semantic，失败Plan=null。
SourceFault保存已检查模块及拒绝前缀、原fault；Code取fault.Code，
Path=`instances[InstanceIndex]/attributes[AttributeId]`，CoverageIndex=null。
来源故障立即停止后续层，状态/技能/coverage/semantic为空，InstallationValidation=null。
DataBinding仍先停止且HullValidation=null；不重复准入、技能计算、展开、图/session或算术。
Host原charge前置保持，T152 source-pair-before的旧首异常不构成全局首错承诺。
两Host入口消费T147十八、T150三映射、T152九完整参考；映射缺dogma的舰体投影只比较同值控制，
其原SDE_RECORD_MISSING完整异常独立保留。结构拒绝不使用StoreCarrier作为生产Plan。

## 冻结优先级

源为 d45e7547 的 EveFitting.cs:447–692/1033 及 T125 已封存 dispatch 来源。

1. skill category16/effect132 为 ExternalSkillState；12/13/11/2663/16/40/42 为 InstallationMarker。
   它们先于状态、类别与声明检查，不以“空声明”猜标记。
2. 冻结在 gate 前校验的特殊分支尚无 adapter，返回 ORDINARY_SPECIAL_CAPABILITY_UNSUPPORTED。
   包括 energy turret、bomb launcher、injector、smartbomb、Vorton、entropic、local sensor、energy、
   EWAR、focused interdiction、interdiction emitter、nullifier、warp stabilizer/disruption、
   disruption、remote sensor、ECM、repairs、command burst。不能用 inactive 隐藏其资格缺口。
3. 冻结直接分支保留：bomb charge 90/863/864 的2971；defender charge32782/103 必须父44102、
   精确 name/category；breacher 4807/101、4808/12174 按 Online 判 Outside/Inactive。
4. 普通 gate：category4要求 Online，5要求 Overheated，1/2要求 Active 且 IsDefault，
   只有冻结精确 ReviewedEffect 允许非default jump portal。category0不受此 gate 过滤。
   JumpPortal group/effect/name/guid/flags/禁止字段/两modifier/显式值及单位签名按冻结原样保留；
   不把 group/type 或仅 effect ID 当通过条件。
5. gate 后的 microjump、entosis、reactive armor、hull energizer、breach control、utility
   尚未实现，选中时明确特殊能力拒绝；冻结本就在 gate 后检查，未选中为 InactiveState。
   精确 FOF/probe/deployed probe 及9/34/101 category1/2保留 OutsideStaticProjection。
6. 非0/1/2/4/5返回 EFFECT_CATEGORY；空 modifier 中660/661/662/668且category16源type为
   3320/3321/3322/3324/3325/3326/25719，按 native-imperative-missile-skills 生成原序伤害边。
   其余空 modifier 返回 IMPERATIVE_EFFECT_ADAPTER_MISSING，包含尚未实现的
   cloaking/propulsion/专精/drone skill adapter；非空声明委托完整声明链。

特殊拒绝是本引擎明确的能力边界，不冒充冻结 helper 的已校验成功或具体错误。
OutsideStaticProjection 只说明此效果不由普通静态声明链生成边，不证明完整配装/战斗/动作资格。
ExternalSkillState 仅分类本效果；不能据此断言整个冻结图没有其他阶段生成的技能边。
InstallationMarker 同样不表示完整冻结图无边：T127 已实测 Rifter 的 online 资源阶段生成
`(module.gun1,16)` 边，offline/reversed 首个来源分别为 gun2/gyro1；本效果 dispatch 不生成这些边。
当前资源后置阶段按 native-online-resource-edges 追加这些真实边；coverage仍保留marker分类。
缺槽/必要资源数据拒绝且不发布Plan；这不授予完整安装或容量资格。

## 当前验证范围

控制均先经 T113 文件/身份/引用准入，再经 T114 实例准入，无手造 Admitted 对象。
覆盖同机制不同 type/source、-1…7操作、五selector、other/structure空上下文、未知操作/domain/func、
marker/skill优先级、online/active/hot/default组合、gate前特殊拒绝、gate后特殊边界、空adapter、
后项失败及诊断原序、上游状态/重复引用拒绝、同身份对象与异Plan不可复用展开。
JumpPortal 正例/签名反例直接对冻结 ReviewedEffect；选中声明对既有独立 EffectOracle。
单效果 oracle 逐字段比边/semantic，并按64位检查实例属性；没有另建数值计算器。

固定 Rifter：68 coverage，声明展开逐项 oracle 对照，可信原对象交给 CompileExpanded。
固定 Caracal：64 coverage，8项已核技能命令式效果在原序位置生成真实边，保原来源及semantic诊断。
当前资源后置阶段已用T127参考比较五个合法Rifter完整共同图与全部根；
Caracal七合法变体完整共同图和全部观察根沿同一入口逐位比较，含技能、资源、后置角色212公式。
改变3324技能292的完整图控制及公式来源/解释另核；原冻结期望和严格比较器反例保持。
其他未支持adapter仍失败无Plan，不能从这些样本推断全部配装等价或完整产品资格。
T114 Effects/ChargeCompatibility/ActivationApplicability/Installation/Resources 五 Pending 均保持。
CPU/PG负载边已有后置机制；资源容量、安装、兼容、战斗、完整技能adapter和正式产品注册未解除。
