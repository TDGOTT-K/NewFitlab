# 普通空无人机 Scope6 机库投影合同

这是T900的有界后继契约，不是参考批准或产品接受。原Scope0–5、T114空drones/角色正源、
64位/完整来源/首错/用户封锁及现有产品门控保持。T173正在固定基线上接默认Scope5；
后继涉及共同Prepare，必须消费其停止写入后的固定提交，不读在途树或竞争改该文件。
参考T174可独立准备/捕获，不依赖Host接线排队；正式消费只用具体获批新bundle或合法固定候选。

## 冻结依据与先验边界

原EveFitting.cs的913–923，完整SHA
e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16，raw/patched同字节。
352严格null单位及非负整数、283/unit9与1271/unit128三资源已由T172实现；后段为：
458/unit1 → 有限且0≤range≤1e9 → 再Read283/unit9 → 再Read1271/unit128 →
checked((int)已读352) → 赋DroneBay。923构造参数从左到右，不能提前转换或省两次重复Read。

已实际双公开入口证明的九例：自然、range=1e9及下一binary64、count=intMax及+1、
458的最终+0/−0/−1、count-over+最终负range。最终bound控制只增458.maxAttributeID=459，
改459.default；保原1373/458显式20000及unit1。最终±0成功且保bits，负range/上界邻值为
EVE_DRONE_CONTROL_RANGE；count+1为System.OverflowException；混合实际先range拒绝。
早源458负值/−0/错unit被角色准入拒绝，不得冒充后段差分；最终错unit/非有限可达性未证明。

原round2/3仅实际prior，AcceptanceEvidence=false，不改其字节或追认为独立bundle。
T174新独立Capture仅Link原StaticDataFixture与InstanceFixture；完整Compile/Imports/锁/
第三方实际加载（含xunit.v3.assert）、PE-PDB/embedded源码、Store与来源身份须闭合。
按reference-bundle-contract保完整80字段/图/准入Data/Plan/原请求/派生31文件/null/bits/顺序；
只比较这个后段的公共投影。完整库存/Attributes/EvaluateBase不冒充重复执行trace。
参考manifest由主控一次具体审查批准后才机械发布；新唯一根见T174，不自动白名单其他路径。

## 最小接口与同图接法

沿既有CreateCore新增CreateWithGroupsWeaponTailsAndEmptyDroneBay(application,charge)；
内部标记EmptyDroneBay，默认false，旧Plan5–9参转发新增10参，内部标记不公开。
启用同时包含原Scope5。在352/283/1271之后追加pilot458、ship283、ship1271三个候选，
仅原一次AdmitWithReloadSpans；原span/pair/offset不变、零pair也追加，duplicate key不去重。
Scope末追加6，FailureKind末追加DroneControlRange；所有原枚举数值/公开构造/Deconstruct保持。

T172三资源全部成功后，将原count的真实Read显式传给新内部consumer，原session及全部列表
原样传递；不要从Resource反推count/来源、重准入/图/求值、提前Complete或预读用户。
ReadNext458各原Fault/Unsupported先于unit1，随后原finite/<0/>1e9条件；失败用
DroneControlRange / EVE_DRONE_CONTROL_RANGE / Finite bounded native drone control distance required.，
Details/Issues=null，值错不伪slot fault/Attempt。Read的单位失败沿原EVE_UNIT与key，
Fault/Unsupported保原Attempt/ReadIndex/Capability/实际Reads，unsupported不造实际read。
range成功才重复读取283与1271，各即时单位，再真实checked转换，最后构造Bay。
不能为后两容量再加不同于冻结923的值规则，亦不能从Scope5缓存行直接省逻辑Read。
缓存可复用槽，ReadIndex/PlanOrdinal及来源仍逐次记录；无span沿原eager，不称完整惰性。

新增public sealed class EveOrdinaryEmptyDroneBay，仅internal构造、get-only：
CapacityCubicMeters、BandwidthMegabitsPerSecond、MaximumActive(int)、ControlRangeMeters；
CountRead、RangeRead、CapacityRead、BandwidthRead，以及封闭只读Reads（按这四个原实际引用）。
三个double沿真实后段Reads值，int由真实checked转换产生；不规范化−0、不换单位、不clamp。
EveOrdinaryQualificationResult新增可空DroneBay；旧6–9参均转发新增10参并传null。
Bay只在923赋值位置出现。正常拒绝保全部Scope5资源/诊断/warnings/已完成武器/实际前缀，
DroneBay=null；调用者仍按原PermitsUserReads一次Complete，零用户发布/解释读取。

溢出决定：直接在原923位置传播真实System.OverflowException，不catch、不造EVE_DRONE_COUNT/
NON_FINITE或其他Engine码，不返回默认Bay。旧Scope5仍允许大整数；Scope6两模式及Files入口
观察原异常类型/消息，无结果对象可伪造。真实CLI该算术故障非0且不发布成功stdout；
不能冒称它是原协议普通拒绝exit1或保证其他进程精确退出码。正常范围拒绝仍沿原exit1。
这符合原错误分类和冻结行为，不是取消任何业务门控。

共同Prepare唯一planner切到Scope6；Evaluate/Explain仍共用原应用/规划/编译及同session；
不加外层服务/DTO/重算Bay。该接点须与Scope6验收在同一个产品闭环，不只验裸consumer。

## JSON与Files/CLI

原T170所有字段及相对顺序保持。仅Scope6的qualification末尾新增droneBay：
null或capacityCubicMeters(+Bits/+Class)、bandwidthMegabitsPerSecond(+Bits/+Class)、
maximumActive(int)、controlRangeMeters(+Bits/+Class)、countRead、rangeRead、capacityRead、
bandwidthRead、reads。Read用原完整投影；失败仍原failure四字段/null及完整来源/上下文。
Scope0–5不增此字段，显式v1字节保持；非资格成功不伪Bay。
可在现有OrdinaryQualification投影最窄构造后追加字段，不另改全局serializer/协议。
Files/CLI沿既有五路径入口；正常两模式Output/stdout逐字节等于真实Host序列化，
exit0/1及旧2–4/只读/link/无BOM或newline保持；超出int的意外算术异常单独核，不伪业务码。

## 验收与精确迁移

生产后继需准入/application/raw charge/真实planner/同图两session，独立末六ordinal、
三资源之后实际458→283→1271、完整Source/Same/封闭引用/skip后续/零pair/用户缓存与预算。
九例用正式新参考的有界公共Bay/资源/原异常差分；完整80字段/图/来源仍机器核不裁。
tail失败屏蔽Scope5/6，Scope5失败屏蔽458，range失败不尝试重复容量；正常拒绝保prefix，
用户零发布/解释读取。无法经准入到达的单位/非有限控制只验真实早拒绝，不强迫成功。
同一immutable session中首次容量成功后，重复容量的值/单位不应凭空变化；不要求制造
不成立的“第二次才单位错”样本。实际RootPlan/session合成unsupported边界须记录真实路径。

新默认会改变旧默认结构期望，后继卡要明确列旧helper/构造反射/默认方法的最窄迁移表：
只增Scope6/三个末根/Bay字段及内部10参，原样本/字段/bits/null/source/order/Same/首错全部保留。
T172 Constructor_deconstruction_and_original_enum_positions_remain_available仅将Plan及Result
精确参数长度集合末加10，原Scope4/Failure10,11/六参Deconstruct/内部标记断言不删。
T173原tests/默认helper按实际提交后核，不在其运行期间先改，范围超卡先有界补齐授权。
原明确Scope0–5调用仍固定原scope、资源、根数和字节；不把actual.Scope充expected。
开发dev-build/dev-test、最终稳定组合build/dotnet/handoff及必要工具套件按WORKFLOW；
未测部分仍缺口，有限Bay不代表非空drones/fighters/完整资格/adapter/兼容/产品。
