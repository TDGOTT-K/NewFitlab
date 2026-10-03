# 完整 Caracal 图的共享缺口

最小复现：固定SDK/锁执行
`./ne.ps1 test FullyQualifiedName~AllLegalCaracalGraphsAndEveryObservedRootMatchFrozenReference`。
首真实定向完整日志 `.tools/T131-targeted-recovery.log`，TRX 留同名目录。
41项实际执行：30通过、11失败、0跳过。十项严格完整图比较发现后置边缺失，
另一个源292控制因3321等级0不满足3324技能先决而在实例准入时SKILL_REQUIRED；不能混为缺边。

首失败的Original冻结111边、原生91边；前91个Id原序相同，后缺20条，例如
`module.launcher1.pilot-missile-damage.114`。原四种技能边已在原dispatch位置生成，资源后置边亦存在。
严格比较器、原期望和全部根请求保留，不删边、不筛根凑成功。

冻结来源 d45e7547f6daba2a9d94707ac30d85b2e60b59c8，EveFitting.cs:740–749；完整源SHA256
e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16。实际分支在资源后：

- 模块原序、Online、有OtherId、group不为481/589/4807、effects含101。
- 每模块按114/116/117/118生成4边，Id为`<module>.pilot-missile-damage.<attribute>`。
- SourceId/TargetId都是charge，SourceAttribute=212、TargetAttribute为上述属性，
  operation4、PenaltyEligible=false、EffectId763。
- Formula为reference，ItemId=pilot、AttributeId=212、RequirePositive=true。

这不是660/661/662/668空声明技能分支。原模型Formula恒null、原生图只投影普通source边，
原严格比较器拒绝非null公式。不能把source偷偷改为pilot以跳过原字段/正值要求。

当前接法按主控586/592/595/596及主线pilot-missile-damage-contract：可信后置固定正值Slot公式，
保原source212字段、图身份/解释/严格公式比较，同源普通763和后置763以内部可信阶段区分。
EffectSource取真实触发101原记录；固定T113数据无763，而冻结本段不读取763记录。
没有伪造763来源、改manifest、改冻结期望或取消同阶段重复拒绝；详细规格见native-pilot-missile-damage。
追加合同首失败56项44过12失败保.tools/T131-targeted-pilot.log：十一项因触发来源合同误设763，
另一个源292控制仍为SKILL_REQUIRED。不能追认其通过或把全部失败归为同一缺口。
本人控制源选择/先决等级错误的194项191过3失败保.tools/T131-targeted-final.log；
实际3324等级1/3/5及synthetic零等级的修正定向195/195留.tools/T131-targeted-corrected。
