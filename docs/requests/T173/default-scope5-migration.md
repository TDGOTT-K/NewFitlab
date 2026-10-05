# T173 同一提交内的最窄迁移与真实依赖

本表限定同一T173提交的旧方法迁移；固定来源从launch request恢复，不读上游工作树。
本卡同一worker在accepted或一层candidate固定base修改共同Prepare、下表精确旧方法及本人新测试；主控不先
改旧helper、不用伪pin、不重accept历史、不另造迁移包装卡。变更归本卡submitted delta，
require_closed.consumer_matches按真实归属闭合；主控保持串行主线集成和一次深审。

## 正式接受仍须闭合

T171/T172最终公开API/路径、T172测试helper及实际资源差分已亲审并精确集成；
完整组合验收及正式接受待完成；launch前核accepted或经当前dev检查发布的一层candidate pin。
候选未接受不再向下一层发布，也不能本卡accept；不得消费在途/停止树。
T170泛型投影与T171出口能否无需生产改动承载Scope5须由本卡实际断言证明；不先改默认Host
作所谓预检而破坏基线。旧自然参考/八预检/T168原字节不重捕获；458后段探针不属于T173。
新workflow的固定一层候选开发许可替代旧“正式接受后才launch”顺序；语义和最终接受不放宽。

read含下表12文件、最终T171/T172小spec/API/helper及真实直接材料；
加本卡和本表再次机器核≤320k。超过则主控按真实阅读拆小包，不截文件/隐藏调用。

## 同worker授权的精确方法

下表文件均在metadata.write，但仅列出的body及必要using、指定helper最窄重载可改；
samples/MemberData/InlineData、原Frozen完整对象、全部旧资源和新增三行、原bits/字段/null/
来源/顺序/故障及发布断言全部保留。不能把Source过滤掉、给null绕过、预读或排空根。
路径基准为 tests/NEngine.Integration.Tests/Host/Static/Ordinary/，最后一行例外明确完整相对路径。

| 文件：精确方法 | 唯一必要变化 |
| --- | --- |
| WeaponTails/WeaponTailHostLayout.cs：Plan | 独立prefix+原Tail末追加pilot352/null、ship283/9、ship1271/128；原pair/span/Same不变，末三ordinals独立固定，不从actual Count造期望 |
| WeaponTails/WeaponTailHostOutcome.cs：FinalReference、Group | 默认Scope5；FinalReference成功调用明确Scope5完整Outcome；Group从原完整Analysis资源核原五行加三行，不裁原error/warning/source，tail早失败原5行/prefix不增 |
| WeaponTails/WeaponTailHostTests.cs：Default_host_consumes_complete_tail_on_original_graph_and_publishes_once | 成功全原fields/tails/bits/Sources保持、末三真实read和三资源新增；skip原−3差与空事件保持，拒绝原首错/partial不变 |
| WeaponTails/WeaponTailHostFailureTests.cs：Later_tail_failure_keeps_earlier_tail_current_final_flight_and_original_rule_results | 原tail已读完但新末三未读，候选总数=Reads+3；原5资源、diag/warning、final/flight/tail/reload上下文及用户封锁保持 |
| Numeric/NumericHostReferenceTests.cs：Frozen_common_projection_preserves_bits_fields_order_and_publish_policy | 独立ordered末加三根、默认Scope5；原完整Frozen/Observe保持，原Analysis.Resources完整旧行+三行全部比较，不继续把“尚未移植drone”过滤掉 |
| Numeric/NumericHostRuleTests.cs：Compare | 仅去旧五资源过滤，比较冻结完整resources的全部字段/bits/原序；三个测试方法及全部InlineData、diag/warning/用户发布/解释断言保持 |
| Groups/GroupHostReferenceTests.cs：Host_preserves_frozen_group_projection_and_original_publication | 原三参GroupPlan额外tail参数末加固定三根；其余Group全部原投影/来源/顺序/首错保持 |
| Groups/GroupHostBindingTests.cs：Group_rejection_keeps_all_resources_and_warnings_from_public_reference | 同上；诊断拒绝仍完成合法后缀，原5行+3行=8；原6diag/2warning/blocked用户/所有Source保持 |
| Groups/GroupHostFailureTests.cs：Resource_failures_keep_all_rule_diagnostics_but_never_partial_resources_or_warnings | 原冷候选oldEnd+51再+3；旧早故障Reads不增、空resources/warnings及全部6diag/首错/封锁保持 |
| FinalWeapons/FinalWeaponHostTests.cs：Host_consumes_original_charge_and_preserves_reference_projection_and_publication | 只在迁移后helper调用需要明确新scope时调整调用；原Frozen/source/bits/null/用户结果保持，不改旧Scope2 helper |
| Numeric/NumericFixture.cs：Complete | 新独立missing-only段补不存在的352(null/default+0)、283(unit9/default+0)、1271(unit128/default+0)定义及缺失unit9/128；已存在记录任何值/unit/default不改，旧metadata补齐段不重构 |
| tests/NEngine.Integration.Tests/NativeFitting/WeaponTailQualification/WeaponTailAssertions.cs：Outcome | 原两参入口继续固定assert Scope4；新增三参最窄重载明确expectedScope仅4/5，旧入口传4，默认Host仅传5；完整原字段/bits/对象/来源正文共享，不裁或手造结果 |

WeaponTailHostLayout.Actual当前完整RootPlan+选跳映射可原样保，不授权修改；Tail/Ownership和
Approved_complete_bundle_keeps_its_exact_manifest_and_historical_members只读。Scope2Compatibility、
FinalWeaponAssertions.Plan/Outcome、OutputPipeline原显式Scope4、底层Scope0–4一律不改。
三参Outcome不是任意Scope放行：须Assert expectedScope为4或5、实际精确等于该值；原调用仍4。

NumericFixture注释明确仅synthetic Host fault/graph补齐；FinalWeaponFixture→NumericFixture与
WeaponTailFixture→MissileFlightFixture→FinalWeaponFixture闭包已核，故缺失冷定义可在这里一次
补齐，无需改OrdinaryFaultTests或PilotDamage/NativeGraph机制族。新增+0只用于完全缺失定义，
不填已存在但故意缺default的控制，不覆盖故意错误unit或负值，更不补458/DroneBay。
unit9缺失时使用原WeaponTailFixture的完整`{"_key":9,"name":"m3"}`行，不沿旧生成名称
改原Unit.Name/RawLine；existing unit整行不改。unit128新范围不冒称旧字节相同。
此源码修改是本卡delta，不冒称其派生manifest/subset与旧same-bytes；原Frozen不写回、旧业务
读根/图位值/故障断言照旧。若添加新未读定义影响既有冷来源结构，保存真实失败而不改Frozen。

## 定向开发和最终验收

除新EmptyDroneResources两过滤外，拆为≤120s非空定向：Host.Static.Ordinary.WeaponTails、
NumericHostReferenceTests、NumericHostRuleTests、GroupHostReferenceTests、GroupHostBindingTests、GroupHostFailureTests、
FinalWeaponHostTests，以及原WeaponTailQualification/FinalWeaponQualification（核低层4/2不变）。
NumericFixture改动另跑OrdinaryFaultTests和必要Numeric/Boundary/Budget过滤，不改变那些方法。
Output/普通Files/CLI与显式Output/Files/CLI原完整断言继续执行；不每例run/build/restore。
全部原全套最终build/dotnet/handoff，零警告/失败/skip，原64位/四字段/首错和完整来源标准不降。

## consumes 从机械union收紧到实际闭包

原38 owner/136路径并不自动就是本卡范围。现在仍38 owner但124路径：去除T118/T121/T123
只有未调用的旧Output/Files回归spec/测试（真实输出实现已归T170，Files/CLI已归T171）；
T119仅冷加载FileInputs/FileErrors和FileFixture.Process/Snapshot；T170去掉全Output测试目录；
T171去掉全旧Files/CLI测试目录，本卡仅用原FileFixture，不读旧ordinary测试helpers。
T169只保本卡实际迁移的默认方法及其Layout/Outcome/Ownership，删除OrdinaryFaultTests和
整WeaponTails目录；T167去掉整qualification测试目录与会覆盖T172更新Consumption的Tails目录，
留原Tails models/plan与确实调用的WeaponTailFixture/Assertions。T168只保MixedTailCases/
MixedTailBundle/批准bundle/spec，不要整个Capture/Consumer或未调用MixedTailRuntime。
T155去掉整个Reference目录，留真实三helper。相同owner目录覆盖子路径的重复条目机械去重。

补原union漏掉的实际调用owner：T117/ServiceAssertions.Evaluation、T129/OrdinaryAssertions、
T157/FinalWeaponCases和五完整Frozen json；T141增加GroupQualificationFixture.Frozen与
GroupLocalEvidence，T132增加原invalid-active StateAssertions；T137增加原expected.json。
没有因为全dotnet会跑某卡就声明整卡所有测试，更没有删除直接调用：

- MixedTailCases→WeaponCases→StaticDataFixture→InstanceFixture；WeaponFixture→WeaponSourceAssertions→HullJson。
- 原Final默认→FinalWeaponQualificationTests.Cases/FinalWeaponCases/五Frozen→FinalWeaponAssertions→QualificationFixture→CalibrationCapture.Options。
- Group默认→GroupCases/GroupCapture→GroupProjection→CalibrationCapture.Options；Frozen→expected/controls，GroupBinding→GroupLocalEvidence。
- 合成tail→WeaponTailFixture→MissileFlightFixture→FinalWeaponFixture→NumericFixture→ApplicationFixture/WeaponSourceFixture→ChargeStructureFixture/ChargeControls→EffectFixture/InstanceFixture。
- FileFixture→InstanceFixture.Control/StaticDataFixture；真实Process只启动既有固定SDK Release CLI。

38 owner仍含真正运行的冷准入、原应用/状态/安装、组/资源/武器尾部及条件session机制，不把
共享运行契约缩成几个样本API名。最新同路径按172→171→170→169归属，仅171/172允许一层candidate。
T171未实际生成的普通生产子目录已删除，保留实际Files/CLI接点与spec；T172实际planner/
models、spec、EmptyDroneFixture及资格测试已纳入。所有旧helper作launch固定base，
本卡修改属于本卡delta；不得先改main再仍使用旧accepted对象，也不重accept历史。
