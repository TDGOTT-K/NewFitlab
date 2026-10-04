# 普通应用的在线资源后置边

`EveOrdinaryEffectApplication.Compile` 在普通效果原序分类/展开之后调用资源阶段。
消费同一已准入实例计划、同身份数据和原展开列表，不再执行声明或重新构造实例。
每个输入模块按实例原序要求恰一个12/high、13/mid、11/low、2663/rig槽marker；
零/多marker返回 `SLOT_UNSUPPORTED`，保留完整普通coverage，不发布部分Plan。
模块没有typeDogma等同零marker。ship、pilot、charge、skill、mode不进入此阶段。

在线模块依次追加一份可信effect16展开，包含以下两条原序边：

| Id | 源 | 目标 |
|---|---|---|
| `<module>.cpu-load` | module / 50 | ship / 49 |
| `<module>.power-load` | module / 30 | ship / 15 |

两边 Operation=2、PenaltyEligible=false、EffectId=16、PenaltyGroup=default、Formula=null。
只检查Online；Active/Overheated不控制资源边。离线模块仍须合法单marker，但不生成资源边。
模块无需在typeDogma引用16；数据必须提供effect16原记录作为来源。
缺effect16、必需属性定义、无显式值且无声明默认值，分别返回
`ONLINE_RESOURCE_EFFECT_MISSING`、`ONLINE_RESOURCE_ATTRIBUTE_MISSING`、`ONLINE_RESOURCE_VALUE_MISSING`。
错误Path保留原实例ordinal和缺失属性位置；已有普通错误仍优先，coverage不伪造成资源分类。
数据故障不补零、不复制SDE值计算资源总和；所有数值由已有图算术执行。

可信展开只通过internal固定资源入口构造，状态为ResolvedTargets；绑定原InstancePlan、数据身份、
effect16原记录及只读边。通用声明构造不变，空modifierInfo的16仍为RequiresAdapter。
同Plan全部展开交给CompileExpanded，原对象/边/来源保留，跨Plan仍DataBinding拒绝。
其他声明修改模块CPU/PG后，资源边读取实际修改后的源值。解释直接读取同一Query及原边。

## 证据范围

T127未修改公开参考的Rifter Original/Offline/Active/Overheated/Reversed五合法样本：
完整定义与共同实例、67/65/67/68/67条原序边、330/329/331/331/330全部观察根；
每根按入口预算分批，数值逐64位，来源/次序精确比较。显式另查ship49/15和module50/30。
额外真实封存控制在枪模块增加声明30→50，再对完整冻结图/全部根及解释资源源值比较；
保留现有技能折扣，比较修改前后的实际结果，不误把SDE原值当原计算结果。
控制覆盖四种单marker、不同装备、无16引用、online/active/hot、缺数据/默认值、
零/多marker、后项失败无部分Plan、跨Plan及普通16仍RequiresAdapter。

旧Application控制补齐合法槽/资源元数据，原普通声明、状态、selector、semantic、来源断言保留；
合成16单独核全图与资源边，不交普通空声明oracle。
Rifter全模块active/hot的冻结真实状态拒绝已绑定到应用，保完整诊断且无Plan。
Caracal八项已核导弹技能效果由native-imperative-missile-skills支持，后置角色公式沿同图；其他adapter未完成。
Effects/ChargeCompatibility/ActivationApplicability/Installation/Resources五Pending均保持。
该阶段不授予完整安装、槽冲突、rig离线、CPU/PG容量、完整技能、战斗或产品注册资格。
