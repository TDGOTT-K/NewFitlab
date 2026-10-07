# 有限逐pair最终武器与导弹 flight 资格

`CreateWithGroupsAndWeaponFlights(application, chargeValidation)`共用原CreateCore与一次RootAdmission。
成功应用、安装、Scope1/LimitedComplete charge与原实例对象绑定仍是冷规划前置。
旧Create/CreateWithGroups/CreateWithGroupsAndWeapons、原五/六参Plan、六/七参Result及Failure
构造/Deconstruct保持。Scope0/1/2含义不变，Scope3明确包含有限flight；Kind0–8不变，新增MissileFlight。
普通Host默认入口未切换。空选中pair也保真实非null WeaponPlan/FlightPlan和Scope3。

原槽/group/resource前缀之后，按原online且loaded pair输入序追加final根；炮仅13个final根，
导弹8个final根后立即追加charge37/unit11、281/unit101、9/unit113、552/unit1，再下一pair。
WeaponPlan.Pairs、CompletedPair、Installation、final RootCount与封闭Roots保持原对象关系。
FlightPlan.Pairs只含导弹子计划，各保FinalPairPlan、自己的RootOffset/RootCount/四Roots。
同一次原RootPlan v1编码和原图编译，不创建第二应用、图、程序或求值器。

Scope2循环委托同pair ConsumeFinalPair；统一internal EveOrdinaryWeaponPairReader只委托原session
真实ReadNextQualificationRoot，fault/unsupported优先于即时unit。每个阶段独立实际reads列表；
final成功行保持13/8根，flight不会追加污染。Consume不关闭session，原调用者按PermitsUserReads
一次Complete，失败时用户不发布。求值与直接解释消费相同根序和规则。

导弹flight按37→281并IEEE除1000→9→552顺序读根；四次读取及单位检查全部完成后，统一核
speed、lifetime、HP必须为正；552不加正值要求。三正值失败为EVE_MISSILE_FLIGHT / Positive flight speed, lifetime
and HP required.；37零与552错误单位组合先返回EVE_UNIT / 实际charge key。Details/Issues恒null。
failure保实际Attempt/ReadIndex/Capability或原final PairPlan的规则WeaponContext，不伪造读取。

CompletedWeaponChecks只保完整final；CompletedMissileFlights只保完整flight，保同一FinalWeapon、
原CompletedPair/Pair/Installation、四数值与四实际read。flight失败仍保当前完成final、此前完整
flight、全部已完成resources/warnings/diagnostics和实际读取前缀；后字段/后pair不读。
原read及Source.Item/Definition/Unit/ExplicitValue/BaseSource/Modifiers保持来源对象和原序。

NominalPath getter请求输出时才共享FiniteMultiply(speed,lifetime)。typed结果保实际尝试Value及
AttributeFault；非有限为NON_FINITE / Non-finite number. / null / null，不改变已完成flight资格。
没有DPS或reload/crystal输出，不承诺全局首错、完整Weapons、实战射程或普通完整尾部trace。

测试消费T159五份获批原字节，重跑两完整公开入口及80字段/Compile六投影/完整来源，再在求值和
解释session比较有限生产投影、拒绝四字段/null、6450最终37和default552，保持历史身份核验。
本地非样本/含点ID/非词法请求序、offline/unloaded、炮、前后pair拒绝、unit/fault/unsupported、
552先于正值、负零signature、NominalPath溢出和封闭交错只证明本地不变量，不冒充公开trace。
Scope0/1/2旧断言原样执行；数字前后核固定1081原资产集合/SHA，不重捕获或改冻结期望。

依据：T900 ordinary-weapon-flight-qualification、ordinary-weapon-tail-sequencing、
qualification-scalar-arithmetic；直接消费T158固定候选model/plan与T159已接受参考。
相关补读为原FinalWeaponQualification、MissileFlightReference及它们既有fixture/来源/比较器，
原Graph/Qualification与ChargeValidation对象合同。没有新增机制族或条件根桥梁。
具体合成夹具入口为QualificationFixture、WeaponSourceFixture、ChargeStructureFixture、InstanceFixture、
EffectFixture、NumericFixture；完整原资产检查入口为HullCapture，图来源顺序取原Graph/EveNativeQuery。
这些既有文件只读复用，新增控制与断言全部位于MissileFlightQualification目录。
开发检查点不是正式验收；完整build/dotnet/handoff与依赖闭合由主控处理。
五Pending、完整安装/资源/兼容/adapter、性能/跨平台、战斗/注册及产品门控保持。
