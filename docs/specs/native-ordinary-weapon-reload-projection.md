# 普通常规武器换弹局部数值投影

`EveOrdinaryWeaponReload.Project(EveOrdinaryWeaponReloadInputs)`只消费封闭Inputs。
internal构造保存原`EveOrdinaryCompletedWeaponCheck`和capacity38、chargeVolume161、reload1795
三个成功且已核单位的实际read引用；列表封闭，原Final/PairPlan/Pair/Installation和来源保持Same。
调用者负责原root/fault/unsupported/unit资格及是否选择换弹分支；本模块不重复这些检查，
不读取根、求值、构图、选择raw分支或关闭session。

1795最终毫秒值由共享`AttributeScalarArithmetic.IeeeDivide(value,1000)`转秒；volley与cycle
来自原Final。按原MagazineCharges先核容量和体积有限、正值且<=1e9，再转decimal体积，
拒绝转换为零；binary capacity/volume>100001提前拒绝；随后decimal容量除divisor并Floor，
拒绝count不在1..100000。不得用double Floor代替，也不交换精度/比例/计数拒绝顺序。

之后核原ColdSustainedDps的reload非负且有限、damage非负且有限、cycle正值且有限。
共享Multiply/Add/IeeeDivide按`damage*count/(count*cycle+reload)`原顺序计算，只在最终结果
调用Finite；中间分母溢出但终点为零仍成功，中间分子/分母均溢出的NaN确定失败。
无夹紧、默认值或try/catch。原预期异常转为typed Failure，Code/Message/Details/Issues保持，
Details与Issues均null；算术失败另保实际AttemptedValue和NonFinite，不伪造根Faulted。

成功Projection保原八字段：MagazineCubicMeters、ChargeCubicMeters、MagazineCharges、
ReloadSeconds、ColdSustainedDps、AttributeKeys、Scope、RuleVersion。keys原序为module/38、
charge/161、module/1795、module/56、module/51；后两key是原投影声明，未伪造额外read。
Scope为`one_consumed_charge_per_activation_full_magazines_unlimited_reserve_no_target_application`，
RuleVersion为`eve-static-reload-v1`。Result成功有Projection且无Failure，失败无Projection；
两者均保Inputs及全部原对象引用。本入口不计算或输出NominalDps；它仍属于未来逐pair尾部
完成后的明确最终输出点，不能因局部reload成功而前移。

## 局部验证与来源

WeaponReloadProjection测试直接调用预封存raw Core的EveReload.Project及
ReloadSystem.ColdSustainedDps，不从新实现生成期望；核加载Core的SHA256为
`6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f`。
所有成功double比较原64位，比较全八字段/keys顺序；预期拒绝比较原四字段及null。
固定案例覆盖decimal三发、正常/最小/最大容量、体积上下界、decimal精度、binary比例
早拒绝、decimal floor后拒绝、负reload、多重拒绝顺序、溢出/下溢/终点NonFinite与正负零。

局部fixture复用FinalWeaponFixture/EffectFixture的明确合成数据，经真实准入、普通最终资格
产生原Final；三尾部read来自同一实例计划上的独立local root query，核真实slot/value/unit、
Item/Definition/ExplicitValue/Origin/BaseSource。求值和Replay两模式、炮/导弹身份均核Same、
只读列表和后续session推进不改变三项快照。标量边界控制明确用反射构造数值替代的Final，
保真实pair/read来源，但不声称普通producer能产生其负值/非有限或特殊零字段。

这是独立局部规则差分，不是同session条件尾部、T160九参考、全局首错或Host成功证明。
原完整图/全根/129链及旧参考断言保持。条件根桥梁、完整普通换弹接线、晶体/特殊family、
运行时补给/reload、总配装DPS、五Pending、完整资格/兼容/adapter、性能/跨平台、
战斗/正式注册与产品门控仍未由此模块解除。
