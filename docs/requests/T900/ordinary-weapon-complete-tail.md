# 普通逐pair条件换弹与DPS的同session接线

T900授权T167在原Qualification planner/consumer新增明确Scope4，不切换Host。
实际消费T165条件backend、T166静态前提、T161 final/flight/reader及T162封闭数值投影。
T159/T160正式参考及历史身份保持。真实混合pair公开资格已实测六例：天然Rifter587载炮484/178
和轻导弹499/210，原Items正反序、点ID；四完整成功、两原flight/reload拒绝。临时观测不冻结，
独立正式参考由T168准备；不让参考评审顺序阻断已有生产接口。公开库存不是实际读取trace。

## 最窄共享接口

新增CreateWithGroupsAndWeaponTails(application, chargeValidation)，沿一次CreateCore初始化，
新TailPlan与Scope4/CompletedWeaponTails表达有限普通尾部；旧入口、枚举值、构造/Deconstruct保持。
原5/6/7参Plan及6/7/8参Result构造转发新增重载，不改旧调用行为。业务类型放Weapons/Tails。
成功行保原PairPlan/Final、可选同pairFlight、可选原T162 ReloadResult、Reason/null、NominalDps
及本阶段实际reads，封闭集合。失败增加nullable非positional ReloadContext持原T162失败产物，
空值序列化忽略；原失败Kind末尾追加WeaponReload，原operation末尾追加FiniteDivide。
不修改T165/T166/T162原件、内核API、Host、冻结或旧测试。

原WeaponPlan.Create增加internal重载，保持旧重载；单次逐pair追加final根、该pair flight根、
该pair tail计划。原Pair.Roots/RootCount仍只final，RootOffset是计划位置。复用T166 Classify并
保存原引用，RequiresSelector才追加连续56/null、38/9、charge161/9、1795/101和T165 span。
非fatal静态原因不生成selector/span，不冷拒绝全配装。全部候选最后一次AdmitWithReloadSpans，
空span原v1/eager行为。不能构造后再排序/重写所有offset，不能新增图/program或重复准入/展开。

Consume原绑定/初始态/资源前缀后优先TailPlan；每pair严格ConsumeFinalPair→该pair flight→tail
→NominalDps，随后下一pair。ConsumeFlight仅最窄改internal以复用；旧Scope3循环原样。
不得先调用全体ConsumeWeaponFlights再加尾部。每层成功即保存final/flight，后尾失败保它们、
此前完整tail、全部资源/warnings/diagnostics及真实读取前缀；不补伪完成行。

## 分支与数值位置

静态Unverified/ExplicitVolumeRequired产生Reload=null及原Reason后继续DPS，不是Failure。
OutsideScope只在本pair final/flight完成后给明确有限能力失败，不伪造晶体结果/原因。
RequiresSelector用原PairReader实际读56并即时unit(null)检查，成功才ResolveReloadSpan原read引用。
最终Value!=1保ONE_CHARGE_PER_ACTIVATION_REQUIRED，未选零尾部TryRoot/read/attempt/独占事件；
最终==1按原reader读38/9、161/9、1795/101，各即时核unit；全成功才构造原ReloadInputs/Project。
保T162原decimal/IEEE顺序及Failure.Code/Message/Details/Issues/null，1795单位先于容量规则。
不取raw56、不自由bool/Skip、不提前Project；物理initialized不能代替q/user独立资格。

最后仅IeeeDivide(final.VolleyDamage, final.CycleSeconds)后Finite检查NominalDps。
不预Finite中间值、不代数化，故障保ConsumerArithmetic、FiniteDivide、两个实际派生操作数、
final的完整damage/cycle来源read及尝试值/原fault；不是Dogma槽fault或库存trace。
T162数值Failure以WeaponReload或ConsumerArithmetic映入原Failure并保ReloadContext原引用；
不改原code/null或任意容差。

所有新读取定位依expected根Key/来源及实际read，PlanOrdinal独立于ReadIndex。
不得session.Reads[RootOffset]；跳过后实际累计reads可少于全部候选。成功后仍由原调用者只一次
Complete(release)。Consume不排空用户、不调用便利Evaluate/Explain、不另建state/recorder。

## 验收与有限边界

新fixture使用原准入/应用/charge/graph/session。先真实准入公开成功或拒绝，再比共同普通
weapon语义投影：原序完整final/flight/reload/reason/DPS、原四字段首错/来源/64位；不要求
新原生图和旧导出布局全局等价，旧完整参考/身份仍全部核。六混合正式参考另由T168捕获。
本卡可用原冻结Core独立执行固定六case，不冻结临时预检或由新实现反推期望。

独立session断言核前pair flight/reload/DPS先于后pair final、静态原因零selector/tail读取；
raw1→final0.9跳显式零容量后继续、raw2→final1实际选；跳独占fault/cycle/129后续仍可读，
选中早停且后pair零尝试；三读单位优先、局部数值/终点NonFinite、实际编号与封闭部分行；
q/user128缓存隔离、来源Same/物理RelatedSlot/负零、同态解释及一次发布。旧Scope0/1/2/3、
构造/预算/来源/断言不改。dev-build及定向dev-test后提交，主控稳定组合build/dotnet/handoff。
晶体/特殊family、完整lazy同根fault隐藏cycle/depth、技能adapter、五Pending、兼容/性能/跨平台、
T201–T205/T110/战斗/注册/产品门控保持，不将Scope4或局部样本称完整普通Host可用。
