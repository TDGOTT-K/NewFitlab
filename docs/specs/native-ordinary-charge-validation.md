# 原始常规武器弹药配对

`EveOrdinaryChargeValidation.Validate(EveFitInstancePlan)` 是独立冷检查，位于 Admission
NativeFitting/ChargeValidation。它只用原计划的 Data、实例和 OtherId，不重新准入、应用效果、
构图或求值。结果 Plan 与输入为同一对象。

原 Validate 保持 Scope0=`RawConventionalWeaponChargePair` 及全部原行为。
ValidateWithWeaponSources 使用 Scope1=`RawConventionalWeaponChargePairAndWeaponSources`；
两个入口共享单一逐pair实现，结果保存实际Scope，不先运行一次旧Validate。
全部已装载 pair 在相应Scope内成功才为 LimitedComplete；
首个数据/规则失败为 Rejected，首个范围屏障为 Unsupported。没有弹药的模块不分类、不读
配对属性；离线已装载模块仍检查。模块按原实例序处理，未知后项保留之前 CompletedPairs，
但整个结果不发布 LimitedComplete。

## 分类与读取

特殊屏障按 ordinary-charge-validation 主控合同的装载优先级执行：defender、disruption、
sensor/local sensor、tracking、flex、4807、862、76、ancillary、899、1770、481、589、483，
随后 charge4808。只返回 `ORDINARY_CHARGE_CAPABILITY_UNSUPPORTED`，不调用特殊 helper。
之后唯一 default34 为 ConventionalTurret，唯一 default101 为 Missile；缺失/多 default、
10/6995/8037 或其他默认效果均 Unsupported。资格不依赖样本 TypeId 或 effectCategory。

从原 typeDogma 显式属性识别 604/605/606/609/610，按此固定次序调用 Data.Attribute，
每项先核单位115，再核非负，全部读完才比较 charge.GroupId。前字段已经匹配不跳过后字段。
常规炮随后 module128、charge128，各自单位117及非负，再直接 double 相等；导弹不读128。
无显式允许组直接不兼容；定义默认值不填入配对。±0保留原位，小数不取整、不夹紧。

单位、负值、组不匹配、尺寸不匹配的 Code/Message 与冻结 helper 精确相同。
缺值为 SDE_ATTRIBUTE_MISSING；缺定义为 SDE_RECORD_MISSING，保完整旧 Details 的
dogmaAttributes ResourceId 与 Dependencies。其余已测配对失败 Details/Issues 为 null。
失败后不读后字段或后模块。Scope0不读取周期51、伤害64；两Scope都不读取资源或完整Analysis。
cpu-alone 在此有限 scope 成功，不掩盖其完整 Analyze 的 CPU 单位错误。

Scope1在每pair的group及炮size通过后，立即读取module51/unit101，先单位后非负。
按原值除1000换算秒后检查seconds<=0，返回既有Value类别的EVE_CYCLE / Cycle must be positive.；
极小正原值可能换算为零，不能仅检查原值为正。炮再读module64/unit104，导弹不读64。
随后charge114/116/117/118各unit113，逐项先单位后非负。只读显式原Data.Attribute，
不补默认、不用最终图值，不求总伤害/DPS，不加入finite/夹紧或重复准入规则。

## 结果与来源

CompletedPairs 持 Pair 与 family。PairIndex 为装载 pair 原序，ModuleIndex 为所有模块原序，
另保 module/charge 原实例索引、原实例、原 type/typeDogma 对象。失败定位同一 Pair；
属性故障附本次 Attempt，组匹配失败没有伪造单属性定位，能力失败附 typed Barrier。

Attempts 只记录本消费者实际调用 Data.Attribute 的原序，包含首个失败尝试；Raw 为该调用
返回的 EveAttributeValue，Definition 与 Raw.Source 保原对象。缺值/缺定义不伪造 Value/Source。
ValidatedInputs 只含单位/非负均成功的同一 Attempt 对象。所有集合封闭只读，原计划五个
Effects/ChargeCompatibility/ActivationApplicability/Installation/Resources 仍 Pending。
T142 PairSources 是静态来源投影，不是旧执行 trace；新 Attempts 不冒充旧动态跟踪。
Scope1当前pair只有全部新来源成功才完成；首故障保之前完整pair及含首失败的Attempts前缀。
51零已通过单位及非负，仍属于ValidatedInputs；Cycle故障定位同一Attempt，当前pair不完成。
缺定义/显式值保持实际status/null，原Code/Message/Details/Issues及Data/Pair/实例/typeDogma/
Definition/Raw.Source引用不变，不伪造来源。

## 验证边界

原 T142 十二控制及605正例消费未改的冻结期望；原610控制仍 T113 MissingReference/no Plan。
十个新增公开 Analyze 控制先实跑再机械冻结：604已匹配但605单位错、group先于size、
module128先于charge128、第二pair拒绝、module/charge缺128、128单位、±0/小数尺寸与小数组。
精确检查完整异常字段、null、IEEE64、原序来源和读取前缀；原31文件/比较器/四期望不改。

独立结构控制覆盖各特殊屏障、缺/未知/多default、无charge、同family非样本TypeId及category0、
后未知保前缀、原对象/只读、缺定义真实 Sde.Attribute Details。独立五字段逆序控制由公开
EveWeaponBaseline 实测越过配对后缺周期51，验证固定五字段全读；声明默认组不替代显式值。
结构控制的610定义仅属独立测试数据，不补原T142缺定义，不宣称特殊 helper 已验。

Scope1消费T155获批原八JSON与identity：两成功来源投影及六精确公开四字段异常/null，
原第一module/charge、输入与派生身份、完整Plan/Store库存及全部原64位/来源逐项核对。
独立边界用冻结Baseline实测比较单位/负值/缺定义/值/默认、±0与极小周期；固定全读取序列，
核每个Attempt索引、ExpectedUnit、原对象/位值/来源和ValidatedInputs，不从新结果计算期望。
非样本34/101、五group逆序、无charge/离线、后pair故障/后unsupported、封闭及交错结果保持。

这不是完整首故障、裸武器或 Analyze 等价。后继需独立绑定并验证与逐 module 早期链的关系；
不授予兼容/adapter、完整安装与资源、战斗、正式注册或完整产品资格。
