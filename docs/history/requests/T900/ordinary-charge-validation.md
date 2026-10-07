# 普通常规武器的原始弹药配对消费者

T142已正式接受，公开参考证明配对来源是原始SDE，不是最终图根；当前main1602/1602。
一次独立只读契约审查及主控匹配签名核查确定下述有限合同；不依赖原准备会话。
T143与T140 Host及T141 group路径/API独立，准备和实现可并行，完整数字窗口错峰。

## 接口、状态与来源

EveOrdinaryChargeValidation.Validate(EveFitInstancePlan)仅消费原Plan.Data、原实例/OtherId。
不另传可错绑定data，不重新准入、应用/展开、构图/求值，不用旧引擎生产API或手造Plan。
按Instances原模块顺序处理已装载pair，含离线；未装charge模块不读取配对属性。
结果保原Plan、有限Scope=RawConventionalWeaponChargePair，状态枚举LimitedComplete/
Rejected/Unsupported；只有全部装载pair分类并完成本有限检查才LimitedComplete。
未知后项使整个scope Unsupported，可保之前CompletedPairs/读取前缀但不能伪造全scope成功。
CompletedPairs保原module/charge、family、原模块/实例索引、真实类型/typeDogma来源。
Attempts为本消费者实际调用Data.Attribute的原序，含首个失败尝试；ValidatedInputs只含
单位/非负检查成功的输入，旧inputs.Add在这些检查后。不读失败后的属性/128/模块。
每次尝试保原pair索引/实例、attributeId、expectedUnit、真实EveAttributeValue/定义及来源；
无值保null。结果集合封闭只读且Source为原对象，不靠全部T142 PairSources冒充执行trace。
失败附typed类别、Code/Message/Details/Issues、pair/attribute定位及真实来源。
本卡所有已测配对失败Details/Issues为null；数据缺失按真实旧链的Details，不统一抹为null。

## 有限机制分类

先按旧EveFitting装载路由优先级识别特殊pair并Unsupported，绝不实现或调用helper正文：

| 屏障顺序 | 原匹配条件 |
|---|---|
| defender | module group512或charge group88 |
| disruption | 模块effects含6422/6423/6424 |
| sensor/local sensor | effects含6427/2670 |
| tracking scripts | effects含4559/6135/6557/6428 |
| flex scripts | module group1699/1700 |
| 后续group原序 | 4807、862、76、1156/1199/1697/1698、899、1770、481、589、483 |

再保baseline的charge group4808屏障。只将唯一default34归ConventionalTurret，唯一
default101归Missile；10/6995/8037、缺失/多default或其他为明确Unsupported。
不额外限定default effectCategory（旧baseline没有），不按样本TypeId放行，不从普通dispatch
OutsideStaticProjection推断配对合法。特殊屏障仅定义当前能力范围，不冒充旧helper已验。
不把旧helper具体错误猜成新消费者结果；能力码用ORDINARY_CHARGE_CAPABILITY_UNSUPPORTED。
类别7/8、实例关联/有限值已由T113/T114保证，不重复结构准入或新增无关检查。

## 原始读取与错误

先由原typeDogma显式集合识别604/605/606/609/610，固定序逐个Data.Attribute(type,id)，
默认allowDeclaredDefault=false。没有显式字段不读，也不用定义默认值；读完全部已存在字段
才Contains(charge.GroupId)。即使604已经匹配，后续605单位/负值仍必须真实失败。
每次先核115单位，再非负。常规炮之后module128→charge128，各自117单位→非负，直接
double数值相等；导弹不读128。±0、小数不取整、不夹紧、不放宽比较。
不匹配为EVE_CHARGE_INCOMPATIBLE/Charge group is not admitted by the module.；尺寸为
EVE_CHARGE_SIZE/Charge size does not match the weapon.；单位为EVE_UNIT/
attribute {attr} expected SDE unit {unit}.；负值为EVE_VALUE/attribute {attr} must be nonnegative.
Data.Attribute不可用按冻结Sde263–299及实际参考核Code/Message/Details：缺显式值
SDE_ATTRIBUTE_MISSING，缺定义SDE_RECORD_MISSING；不补零、默认或伪造raw值。
周期51/伤害64等后续裸数据不在本scope，cpu-alone本scope成功，不把整个Analyze错误
错误地归到配对。更晚未知/缺失也不撤改已经真实发生的前缀或提升全配装资格。

## 验证与后继

复用T142原Rifter/Caracal、交叉、offline、size、unit/negative/missing、605正例及
pair-before-cpu；cpu-alone有限成功，原610控制仍真实T113拒绝/no Plan不进Validate。
保原31文件、四期望JSON、旧比较器、完整公开返回与来源；按控制键程序化解析大JSON。
新增少量真实公开入口控制先跑再固定：604已匹配但605坏单位、group坏值先于size、
module128错先于charge128、第二module失败保第一pair及真实前缀。新增control/来源/数值
保64位，不由自写期望公式推导。Attempts次序是新消费者实际调用历史，公开PairSources
只证明原始来源，不冒称旧动态执行流；顺序依据旧源码并用组合首故障控制验证。
另测无charge、未知/双default、各特殊屏障、新同family装备结构控制、只读/原对象身份，
屏障无raw属性读取、后未知不发布LimitedComplete，五Pending始终不变。
结构能力拒绝不能冒称旧Analyze也拒绝；无旧期望的数值必须先实测，不补缺数据绕过T113。

后继绑定在效果/构图/资源之前，但当前状态/安装全量聚合与旧逐module早期链不同，需专卡
核组合故障。T143不写Host、不授予完整首故障等价、裸武器/全Analyze或Compile资格。
普通只读配对不解除兼容、adapter、完整安装/资源、战斗、注册或产品门控。

直接来源SHA/窗口：EveFitting313–377、EveWeaponBaseline13–48、Sde263–299、Attributes1–9
已在T142 identity.json精确绑定。辅助仅看Candidate/Recognized/Group签名：DefenderStock13、
Disruption16、SensorBoost19、LocalSensorBoost16、TrackingScripts6、RemoteTracking9、
FlexScripts7、AncillaryRepairs18；记录SHA，不展开新机制族正文。
