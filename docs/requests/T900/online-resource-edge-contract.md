# 在线模块资源边的有界接法

范围：普通静态图缺失的 effect16 后置边，不包括完整安装、资源容量资格、技能 adapter 或战斗。
依据：当前 main 6857be9；冻结 d45e7547 的 EveFitting.cs SHA256
e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16，
模块构造333–356、后置汇总719–735、容量检查853–862；T127消息516/517及有界独立预核。

## 冻结行为

全部普通效果分派后，按输入模块原序处理。每个模块的 typeDogma 效果必须恰有一个
12/high、13/mid、11/low、2663/rig 槽 marker；零个或多个记录 SLOT_UNSUPPORTED 并不生成资源边。
在线模块依次追加 `<module>.cpu-load`（模块50→ship49）和 `<module>.power-load`（模块30→ship15）。
两边 Operation=2、PenaltyEligible=false、EffectId=16、PenaltyGroup=default、Formula=null。
离线不生成；Active/Overheated 不参与此条件。实际模块无需声明 effect16，它是此阶段合成边来源。
源属性仍由已有算术求值，须消费其他效果修改后的值，不能提前求和或拷贝未修改的 SDE 数字。
槽冲突、rig离线和容量检查属于其他资格；生成上述边不代表这些资格已通过。

## 共享接口与影响

现有 EveDeclarativeEffectPlan 普通构造对空 modifierInfo 返回 RequiresAdapter；保留该语义。
由 T130 在该模型增加 internal 专用可信资源展开构造入口，固定这些边的来源与状态，
不可由外部调用者伪造成功计划。保留同一 InstancePlan、数据绑定、effect16原记录及原边对象。
通用声明不获得任意覆盖 State 或伪造 adapter 的入口。

后置步骤由普通应用主路径调用，在其普通展开之后追加资源展开；原 marker coverage 不改成普通声明。
成功 Plan 继续沿同一 CompileExpanded，资源失败不发布部分可执行 Plan。
effect16或必要数据缺失明确拒绝；零/多槽marker的原诊断与不生成边行为须独立保留，
不得从无边推导安装成功。五项 Pending 保持，解释按同一来源记录读取。

T130消费已接受的T127/T128，验收修改后的应用源码与共享模型。T129直接依赖T127和T130：
后者是当前普通应用产物，包含继承的T128职责。T128原提交/接受与失败证据保留；
T130改变其原blob后，不通过强行重accept旧T128来伪造当前性，不重派历史卡。

## 验证

使用 T127 原版公开参考，核 Rifter 原始、离线、重排、合法单模块active/hot的全部图边和次序，
并对全部共同观察根逐64位比较，不能只比较新增资源小集合或删去旧边。
另核 ship49/15、模块50/30和解释的原边引用；同机制不同合法模块不以 TypeId 白名单准入。
控制包含零/多槽marker、无effect16引用但有合法marker、普通声明修改资源源属性、
跨计划拒绝、普通T115 effect16仍RequiresAdapter；控制先真实准入，期望直接来自冻结步骤。
共享模型与生产改动运行 build/dotnet/handoff，保留原失败和全部既有断言。
