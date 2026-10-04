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

成功 Plan 不可外构，持有原 InstancePlan、身份、只读原序 Expansions、Coverage、SemanticBindings。
每个选中的声明只调用一次 EveDeclarativeEffectExpansion；已核命令式导弹技能在原效果位置展开，
后置资源阶段追加可信effect16展开，再按native-pilot-missile-damage绑定固定角色212公式。
全部原对象直接交给
`EveNativeGraphAdmission.CompileExpanded(plan.InstancePlan, data, plan.Expansions, queries)`。
图入口保留自身查询预算和资格规则，应用成功并不承诺任意 roots 可编译。

未知操作/选择器及 semantic payload 签名由 T115 原接口判定；保留原错误 Category/Code/Path/
ModifierIndex/Detail/Source，不重写运算或第二套 selector。目标及边字段顺序完全保留。
合法空目标返回 ResolvedNoTargets 并保留空边 Expansion；未支持的空 modifier 是缺失 adapter，
绝不当空目标。已核命令式技能由专用可信入口展开，不改变普通显式空声明 RequiresAdapter。
失败 effect 不发布部分展开；全应用失败不发布任何 Plan，但继续原序分类后续效果、保存 coverage
及此前/失败 effect 已产生的 semantic 诊断；各失败行保留自身错误。数据绑定后检查一次模块声明状态，
StateDiagnostics直接保留全部原序列表；其拒绝优先于效果错误且CoverageIndex=null。
没有状态拒绝时Error保留首个效果或后置阶段错误。Host普通入口消费同一结果，失败无图/数值。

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
