# 旧合成控制的技能前置冲突

批准的focused1实际exit1：356项，343通过、13失败、0跳过。新增38项全部Passed，
原十二合法全图/全根全部Passed，SkillReference/SkillHostReference原完整参考无失败。
原日志和三个TRX保留于.tools/T151-focused1.log与.tools/T151-focused1/；
check_trx --filtered明确拒绝该失败集合，拒绝日志.tools/T151-focused1-check.log。
数字后1081Check不变；没有继续完整verify，不将定向失败包装为通过。

## 最小复现

已实际运行的完整定向命令见reproduction.md。
最小受影响用例为OrdinaryBoundaryTests.UnsupportedAdapterKeepsItsOriginalCategoryAndPosition：
原ApplicationFixture.Files(modifiers: [])与原Request()，只移除chargeTypeId，
保留type20对3319/3320/3321等级1要求，但请求省略Skills。
原断言期望Capability，实际Category=Skill，在原文件第106行失败。
新前置正当地挡住请求，旧用例因此没有到达它要测的adapter拒绝。
本卡State_skill_installation_and_semantic_failures_are_all_retained已独立实际核
相同合成模块技能不足、原公开SKILL_REQUIRED整字段以及状态/安装/semantic同时保留。

## 有界受影响集合

| 原文件（Host/Static/Ordinary/下） | 原方法 | 失败数 |
|---|---|---|
| OrdinaryBoundaryTests.cs | UnsupportedAdapterKeepsItsOriginalCategoryAndPosition | 1 |
| OrdinaryBoundaryTests.cs | GraphRejectionRetainsSuccessfulApplication | 4 |
| OrdinaryBoundaryTests.cs | FullGraphFaultCannotBeHiddenByUnknownRoot | 1 |
| OrdinaryFaultTests.cs | NumericFaultsKeepExactPositionSuccessfulPrefixAndUncomputedSuffix | 3 |
| OrdinaryFaultTests.cs | PilotFormulaFaultUsesTheSameExplanationAndOriginalTrigger | 2 |
| Numeric/NumericHostBoundaryTests.cs | Missing_qualification_metadata_rejects_before_invalid_queries_without_partial_results | 1 |
| Installation/InstallationBoundaryTests.cs | StateThenInstallationPrecedesEffectsWithoutDroppingAnyDiagnostic | 1（false） |

共同直接来源为EffectFixture.Control的type20/30原技能对，省略Skills即原untrained。
PilotDamageFixture.Request沿原EffectFixture.Request，两个module及charge均有上述要求。
初始只授权InstallationBoundaryTests中旧构造方法演进；七方法输入补足由主控987正式授权，
依据当前main d686e12513cb7ced27c1543a9b082da55fe794f4的
docs/requests/T900/skill-synthetic-control-input.md、docs/tasks/T151.md及机器图。
执行者只读这些当前main材料，原工作树卡/图及20字段launch身份不修改。

## 获准的最小工程方案

仅在以上七原方法的本地request中明确填写3319、3320、3321等级1，
放在原EffectFixture或Host准入前，保输入技能顺序为3319/3320/3321。
这与原可达技能首次发现顺序一致，满足已有声明；合成数据中三个技能无效果声明，
不改原模块/charge属性、故障公式、槽/状态、用户根、容差或任何原反射/逐位/来源断言。
全部旧期望不变，不修改公共fixture，不绕过生产技能检查。
技能280由0变1，Origin由omitted_skill_policy_untrained变pilot_skill_level，请求hash有意改变；
不称整图、技能来源或请求字节全部不变。
保留focused1；修复后须获数字窗口，同356用例集合重验，最多两轮有因修复，
定向通过再完整180/600/60；未运行的草稿不宣称验收完成。
