# 普通常规武器换弹的静态前提

`EveOrdinaryWeaponReloadPreconditions.Classify(EveOrdinaryWeaponPairPlan)`只分类已准入的原PairPlan。
返回sealed、internal构造的`EveOrdinaryWeaponReloadPrecondition`，只读PairPlan及直接转发的
Pair、CompletedPair、Installation均保原对象。分类不重复准入/配对/绑定，不复制实例属性。

按原module group顺序：53返回OutsideScope；ConventionalTurret且group不在55/74/1986返回
TurretChargeConsumptionUnverified；否则检查原module.Attributes显式38及charge.Attributes显式161，
缺任一个返回ExplicitVolumeRequired，两者存在返回RequiresSelector。非白名单炮原因优先于缺键。
Reason仅由Kind映射，分别为`TURRET_CHARGE_CONSUMPTION_UNVERIFIED`、`EXPLICIT_VOLUME_REQUIRED`；
RequiresSelector与OutsideScope为null。晶体没有伪造已运行的投影或INSTALLED_CRYSTAL原因。

实例显式键包括原typeDogma及Builder补入的types.capacity/volume，保原来源优先级/冲突拒绝。
定义default及modifier不补显式键，±0仍算存在。此处不检查容量/体积正值、单位、56/1795定义
或任何raw数值，不产生根、span、实际read、Failure或独立Plan，不求DPS。

RequiresSelector仅表示后继需要实际读最终56，不表示56==1、换弹成功或完整能力。
冷分类可预先保存，但不是全配装冷拒绝。后继只能在本pair原final/flight完成位置消费，
不能让后pair静态不支持抢在前pair数值故障之前。本模块未接条件backend或Host，原Scope0/1/2/3
保持；最终56分支及完整逐pair final→flight→crystal/reload→DPS由后继接线与验收。

默认10/6995/8037及原charge特殊family仍在原消费者拒绝，未为测试改写它们的default。
1986/default34与53/default34控制只证明局部分类，不宣称熵能或公开晶体能力。

## 验证与来源边界

独立WeaponReloadPreconditions测试通过FinalWeaponFixture/EffectFixture和真实应用规划构造PairPlan，
核55/74、局部1986、导弹、缺键、非白名单优先级、晶体范围、types/typeDogma来源Same、default/
modifier非显式、冲突拒绝、±0/错误单位/缺56和1795定义、raw值无关、点ID非词法请求序与只读产物。
不构造session/Query，不读取任何根；分类保原根计划及配对来源。

公开样本复用T155 WeaponCases/WeaponFixture/WeaponSourceAssertions，先真实T113/T114准入及
Scope1检查，再比较冻结EveFitting Analyze与Compile两入口。原Rifter/Caracal及移除目标types.capacity
且无dogma38的派生控制核Reason/Reload=null；成功样本的Reload属于原公开观察，不扩大Kind语义。
派生控制只编辑内存中的新fixture记录，原输入、冻结来源及期望不改写。

直接依据为ordinary-weapon-tail-sequencing、原EveFitting.cs 866–894、EveCrystals及EveWeaponBaseline；
补读原ChargeStructureFixture/Tests、ApplicationFixture、NumericFixture、StaticDataFixture、
WeaponCapture、FinalWeaponQualificationTests、ReloadObservation/ReloadCases、ReloadNumericFixture及
EveNativeQualificationRootPlan，仅核现有构造/记录/冻结入口，不修改这些材料。

开发构建与定向测试仅为候选检查点，完整build/dotnet/handoff由主控组合验收。
晶体/特殊family、完整Host、兼容/adapter、五Pending、性能/跨平台、战斗/注册和产品门控保持。
