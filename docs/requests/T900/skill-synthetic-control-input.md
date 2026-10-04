# 合成控制的最窄技能输入前提

T151首次定向真实356项中343通过、13失败、0跳过；38新增及十二合法图/全根均通过。
原失败、TRX与check拒绝留在T151原树，不追认、不改期望。当前生产前置正确拒绝省略技能的
合成请求；以下旧方法的目的在检查adapter、图、数值故障、资格metadata或状态/安装优先级。

## 授权范围

仅在以下七方法各自本地request构造后、首次准入或序列化前，显式填写
skills={3319:1,3320:1,3321:1}，按3319→3320→3321顺序；不新增公共helper。
路径基目录为tests/NEngine.Integration.Tests/Host/Static/Ordinary/。

| 文件 | 唯一授权方法 |
|---|---|
| OrdinaryBoundaryTests.cs | UnsupportedAdapterKeepsItsOriginalCategoryAndPosition |
| OrdinaryBoundaryTests.cs | GraphRejectionRetainsSuccessfulApplication |
| OrdinaryBoundaryTests.cs | FullGraphFaultCannotBeHiddenByUnknownRoot |
| OrdinaryFaultTests.cs | NumericFaultsKeepExactPositionSuccessfulPrefixAndUncomputedSuffix |
| OrdinaryFaultTests.cs | PilotFormulaFaultUsesTheSameExplanationAndOriginalTrigger |
| Numeric/NumericHostBoundaryTests.cs | Missing_qualification_metadata_rejects_before_invalid_queries_without_partial_results |
| Installation/InstallationBoundaryTests.cs | StateThenInstallationPrecedesEffectsWithoutDroppingAnyDiagnostic |

Installation方法两个理论分支共用同一本地输入，均填上述技能。初始已授权的真实构造方法
演进仍保持；除此以外不开放旧文件其他方法。全部原断言、根、顺序、数据、公共fixture、
故障公式、负零64位、成功前缀/未计算后缀、来源、反射及冻结期望不改；生产不给绕过。

## 直接依据与影响

原EffectFixture.Control的type20/type30声明182/277、183/278、184/279对应三技能等级1；
ApplicationFixture与PilotDamageFixture均沿此链。EveFitInstanceBuilder原RequiredSkills
队列已创建三技能节点；上述输入顺序与原发现顺序相同，不新增节点、不移动模块/charge索引。
三个技能没有typeDogma，原应用跳过无dogma实例，不新增效果、先决或adapter。
主控与一次独立6.1 Sol已核最短链和七方法；仅此局部工程前提，无产品取舍。

技能280有意从0变为1、Origin从omitted_skill_policy_untrained变为pilot_skill_level，
请求hash也改变；不能称全部技能来源或整图字节不变。七方法不冻结该字段，原模块/charge
来源与原测试目标保持。新增不足技能拒绝与完整来源由新Skills和原公开参考实际验收。

## 回执与验证

主控同步当前main卡/机器写域；执行者只读当前决定，不改本地卡/图或旧launch身份、20字段。
原focused1保留；修复后同356用例身份定向focused2、原check_trx及后1081Check，获主控数字
窗口后才执行。通过后再完整build180/dotnet600/handoff60；最多两轮有因修复，不重复到幸运通过。
当前main必要验证与accept独立完成，局部授权不等于修复已通过；所有产品/兼容/迁移门控保持。
