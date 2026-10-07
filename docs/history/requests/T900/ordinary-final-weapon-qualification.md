# 同session最终常规武器伤害与参数资格

主控按T900审定此最窄生产演进。真实依赖为T156已接受的原Scope1配对结果、T157正式接受的
五项完整公开参考，以及qualification-scalar-arithmetic的已验证内部共享算术。
参考未正式接受或共享算术未在当前main验证时，不launch消费者；预探针不能代替期望。
原T143/T146、资格/分段根/session和应用均是已集成基线，不新增虚假顺序依赖。

## 一次规划与消费

追加CreateWithGroupsAndWeapons(application, chargeValidation)，原Create/CreateWithGroups保持。
内部CreateCore只执行一次；先保原应用/安装合法及同实例绑定，再核原charge结果为Scope1、
LimitedComplete且Plan为同一InstancePlan。失败用新增明确planning类别表达，不重跑raw检查。
新WeaponPlan绑定原chargeValidation、原CompletedPair和对应原InstallationModule对象，
以ModuleInstanceIndex及Same匹配，不能按TypeId匹配或从字符串拆input.Id。
只选择Online且装载的原完成pair，保原PairIndex/ModuleIndex/实例索引和请求顺序；
无charge或离线不新增最终根，离线原raw检查仍由T156完成。

旧完整slot/rig/group/resource根为固定前缀，新weapon根附后；只调用一次RootAdmission。
原Plan五参构造保留，委托明确新增构造；新入口即使没有online pair也有真实空WeaponPlan。
Result追加Scope2，名称包含ConventionalWeaponDamageAndParameters，Scope0/1及旧行为保持。
原Consume(plan, session)仅一次，在原资源检查结束后消费新尾部，不先Consume旧scope再Consume新scope。
Host Prepare只将原CreateWithGroups切换为新入口并传已经取得的原charge，T156一次raw调用不改。
两Host入口原Begin/Consume/Complete各一次，沿原qualification字段，不新增Host结果包装或构造。

## 最终根与顺序

每个炮pair新增13根：charge114/113、module64/104、charge116/113、module64/104、
charge117/113、module64/104、charge118/113、module64/104、module51/101、
module54/1、module160/null、module620/1、module158/1。
每个导弹pair新增8根：charge114/113、charge116/113、charge117/113、charge118/113、
module51/101、charge654/1、charge653/10、charge1353/null。
斜杠后为expectedUnit；根身份使用原pair.Module.Id/Charge.Id。
炮四次64必须四次真实ReadNextQualificationRoot，不能只读一次然后制造Attempts；
内部slot自然共用缓存，导弹不读取64。每读先保原fault/unsupported，再即时核单位。

四伤害按114/116/117/118逐项用共享FiniteMultiply；导弹也执行原damage*1的Finite。
此时不检查分量非负；完成四项后才读51并用IeeeDivide(value,1000)，再统一判断cycle<=0或
任一分量<0，失败EVE_WEAPON_VALUE、Message为原InstallationModule.InstanceId(input.Id)。
单位/后根故障可以先于先读分量的负值拒绝，不能边读边负值判断、夹紧或使用raw值替代最终图值。
成功后OrderedSumFinite按四分量原序从正零归约，终点Finite，不能先sum raw再乘一次64。
随后炮完整读取54/160/620/158再统一检查tracking/resolution有限且>0、falloff有限且>=0；
54本窗口只读取/核单位，不新增非负规则。失败精确TURRET_PARAMETERS及T157原Message。
导弹完整读取654/653/1353后才统一检查三项有限且>0，失败精确MISSILE_APPLICATION_PARAMETERS
及T157原Message。本固定三公开失败Details/Issues均null，完整四字段分别比较。

源码资格止冻结EveFitting866–882附近的三规则；883–893只用于辨别后续flight/crystal/reload/DPS。
不消费这些后续根、不输出NominalDps、不把893除法前移，不声称完整Weapons输出或全局首错等价。
T157完整成功的其余字段仍保留在参考中，不能因不消费而删字段/来源或改期望。

此Scope2仅完成各pair的最终伤害/参数子资格，其读取序列不是原完整武器循环的trace。
冻结EveFitting866–895在每个pair内依次完成final、flight、crystal/reload及NominalDps，
随后才处理下一pair。后继完整消费须先审定该逐pair顺序；不能将所有pair的final完成后
统一追加flight/reload并声称保留原故障优先级，也不能由本子资格推断全过程首故障等价。

## 结果、失败与兼容

Result追加只读CompletedWeaponChecks，仅完整pair成功才加入；行含原pair/installation关联、
四分量、cycle、volley及实际炮/导弹参数和全部原read引用，不含DPS。原六参构造委托明确
新构造，Scope0/1的完成weapon列表为空；不增加可外构准入能力或修改Host 3/4/6/7参构造。
WeaponPlan每项保RootOffset/RootCount及原索引，结果列表/来源封闭，交错输入不改变旧结果。

原Failure六参record构造及六元Deconstruct保持，Details原恒null不改；追加Issues=>null，
以及非positional nullable武器上下文，包含原pair、运算枚举、实际操作数read和ArithmeticFault。
旧失败上下文为null；原Kind值0–5保持，追加WeaponValue/WeaponParameters/ConsumerArithmetic。
乘积或总和非有限返回NON_FINITE / Non-finite number.与确定NonFinite上下文，
不能伪造一个Faulted根Attempt；公开故障字段与来源通过独立参考/共享算术证据核验。
实际root故障/unsupported沿原Attempt/Fault/Capability/ReadIndex处理，不改变成功root状态。

新weapon故障保已经完成的全部资源/warnings/旧diagnostics、之前完整weapon行及实际读取前缀。
不能复用原Failed helper清空已完成资源；旧scope及新scope的旧资源部分失败仍保原空资源/warnings。
故障立即停后字段/后pair，关闭同一session并阻止用户发布；没有伪全局FirstFaultIndex或用户读取。
初始state/replay仍会按原拓扑求值允许闭包；未消费后根不代表内核未计算其slot，不裁成假trace。
每个source.Item/Definition/ExplicitValue/BaseSource/Modifiers/slot/valuebits保原对象、位值和顺序。
所有最终值只来自原ReadNextQualificationRoot；不得Data.Attribute、query.Evaluate或state.Get绕session。

## 旧控制精确开放

相对tests/NEngine.Integration.Tests/Host/Static/Ordinary，只开放五文件中的下列方法：

- Numeric/NumericHostReferenceTests.Frozen_common_projection_preserves_bits_fields_order_and_publish_policy。
- Groups/GroupHostAssertions.Plan；保旧两参，允许明确追加三参overload传测试独立期望尾部。
- Groups/GroupHostReferenceTests.Host_preserves_frozen_group_projection_and_original_publication。
- Groups/GroupHostBindingTests.Group_rejection_keeps_all_resources_and_warnings_from_public_reference。
- Groups/GroupHostFailureTests.Resource_failures_keep_all_rule_diagnostics_but_never_partial_resources_or_warnings。

两处固定Scope1的公共GroupQualificationFixture.Compare调用切到新目录内Scope2严格辅助，
公共fixture保持；新辅助逐条保其诊断/资源/warning/位值/来源实质断言，不构造假Scope1结果骗比较。
完整布局必须严格比较旧前缀+独立新尾部及总Count，不能过滤extra或用actual WeaponPlan造期望。
旧完整公开CalibrationCapture/GroupCapture及Frozen比较保持；新read值从同次完整旧Analysis.Attributes
及原控制请求/来源取得，库存不冒充读取顺序。每项新增根核完整字段、位值、modifier绑定及Same。
资源故障测试以独立旧布局终点ship1132定位前缀，不能从新plan.Count减actual新增数；
原三Online炮应新增39根且资源失败一个都未读，原六诊断/空资源与warning/用户封锁保持。
上述以外方法、公共fixture、原expected/控制文件、容差、深度与故障断言不改。

## 实施与验收

生产只原QualificationPlan/Models/Consume三个文件及新Qualification/Weapons/；
可将原Consume改partial并新增同目录EveOrdinaryQualification.Weapons.cs以守400行。
Host唯一规划调用；新FinalWeaponQualification/和Host/Ordinary/FinalWeapons/测试目录；
两资格规格及requests/T158。不写Application/Hull/Charge生产、graph/session/Kernel/API/工作流/冻结。
新消费者只能使用已落内部标量入口，不新增一般公式解释器、来源框架或第二份baseline计算器。

固定五参考在独立消费者和两个Host入口验最终成功投影及三精确公开失败/null，
原T156对象沿原应用、规划、图、session和结果Same；成功来源与原输入/派生身份逐项核。
边界覆盖重复64与同slot、读取/单位/规则先后、原input.Id含点/非词法顺序、离线/无charge/非样本、
后pair完整前缀/后unsupported、原资源warning保留、交错/封闭、原构造/Deconstruct/旧Scope0/1。
未实测公开入口的溢出、最终cycle零/负/下溢及flight/reload首错不能声明已验等价；
其本地边界可用共享primitive/原session不变量测试，但新增公开期望须先实测并另审捕获。
原十二合法完整图/全部根、全部资格参考/预算/129链/故障/解释与1081资产不裁、不跳过断言。
build180/dotnet900/handoff60按WORKFLOW正常排队，完整当前main接受后才报告此有限子资格完成。
五Pending、完整安装/资源/兼容/adapter、性能/跨平台、战斗纵切/正式注册与产品门控保持。
