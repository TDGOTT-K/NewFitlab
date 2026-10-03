# 普通应用的命令式导弹技能伤害边

范围是冻结普通 dispatch 的空 modifierInfo 分支：effect 660/661/662/668，源 category16，
type 3320/3321/3322/3324/3325/3326/25719。这些条件来自冻结源码，不是配装样本名单。
没有额外 name、GUID、group 或 category0 签名；普通效果类别和状态 gate 仍先执行。
非空声明沿原声明展开路径。其他空声明仍明确 IMPERATIVE_EFFECT_ADAPTER_MISSING。

Classification 一次决定支持能力和目标属性；应用消费该决定，在原效果位置生成可信展开：

| effect | 源属性 | 目标属性 |
|---|---|---|
| 660 | 292 | 114 |
| 661 | 292 | 116 |
| 662 | 292 | 118 |
| 668 | 292 | 117 |

目标为 charID/OwnerRequiredSkillModifier：OwnerId 等于源 OwnerId，RequiredSkills 含源 TypeId。
与声明 selector 复用 internal owner/skill 谓词，按目标 Id ordinal 排序，不过滤类别、位置、
Online 或技能等级，不限于挂载弹药，也不生成 mounted-payload semantic binding。
现准入模型的 OwnerId 恒 pilot，实例构造总包含 pilot；异 owner/缺 owner 上下文不能由公开输入
构造，未绕过准入测试或扩大 API，不宣称已验证多 owner 产品能力。

边 Id=`<source>.<effect>.<target>`，operation=6，PenaltyEligible=false，PenaltyGroup=default，
Formula=null。只引用源292；既有图依赖计算消费其他效果修改后的值，不复制 SDE 数值，
不预计算、不再次乘训练等级。实例/效果/目标原序保留，资源16边仍在普通 dispatch 后追加。

技能专用 internal 构造绑定同一 InstancePlan、数据身份和原 EffectSource，集合只读。
有目标为 ResolvedTargets/AppliedStatic；空目标保留可信空展开及 ResolvedNoTargets/目标数0。
外部普通显式空声明仍 RequiresAdapter，不接受状态覆盖参数。跨计划展开拒绝；失败应用无 Plan，
全部原序 coverage 和 semantic 诊断仍保留。全部展开原对象交同一 CompileExpanded 和解释入口。

## 验证边界

Caracal 七合法变体完整实例/定义来源、全部原序边和全部观察根对未修改冻结公开参考比较。
Original/Offline/Active/Overheated/Reversed/AllActive/AllOverheated 分别保留
111/105/111/112/111/111/116 边、503/501/505/505/503/513/513 根；根值逐64位。
完整图还消费native-pilot-missile-damage定义的角色标量后置公式，不裁去这些真实边。
全部64 coverage 的实例/效果 ordinal、状态输入及来源单独核验，技能8展开与资源后置顺序均保留。
解释核同一 Query、原边对象、原效果来源及数值。

公开准入控制核七种源技能、四映射、ship/module/charge/skill 目标、ordinal 排序、离线目标、
不匹配 requiredSkill、空目标、特殊条件外拒绝、普通状态/category gate、非空声明、跨计划拒绝。
改变292的声明放在伤害效果之后仍由图依赖消费；真实 Caracal 的3324另加声明改变292，训练等级1/3/5
逐一对完整冻结边及全部观察根差分，解释读值核修改后的292，不重复等级缩放。
零等级使用公开准入合成控制，不能将不满足真实先决技能的Caracal冒充合法冻结样本。
既有 Rifter 五合法成功、两真实状态拒绝及严格比较器反例、显式 RequiresAdapter 断言不变。

Effects/ChargeCompatibility/ActivationApplicability/Installation/Resources 五 Pending 保持。
1851专精、1730无人机等其他技能 adapter，完整安装、容量、兼容、动作、战斗和产品注册不在范围内。
