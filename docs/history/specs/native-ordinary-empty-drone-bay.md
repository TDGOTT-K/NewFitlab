# 普通空无人机 Scope6 机库投影

`CreateWithGroupsWeaponTailsAndEmptyDroneBay(application, chargeValidation)`沿原CreateCore包含Scope5，
在原pilot352、ship283、ship1271后追加pilot458、ship283、ship1271。保原pair/span/offset及
零pair路径，仅一次AdmitWithReloadSpans；重复key不去重。Plan内部EmptyDroneBay默认false，
旧5–9参构造转发10参，内部标记不公开。Scope末追加6，FailureKind末追加DroneControlRange=12。
Result旧6–9参构造转发10参并传null Bay；原公开构造、字段、六参Deconstruct及Scope0–5保持。

## 同一session与冻结顺序

仅Scope5三资源全部成功后，原consumer将原352实际Read、原session、diagnostics/warnings/
resources及已完成final/flight/tail列表传给EveOrdinaryEmptyDroneBayConsumption。任何原早错
不进入后段；不重准入、建图、求值、排空根、预读用户或从Resource反推原count/来源。

依次真实ReadNext458，fault/unsupported先于unit1；再检查finite且0≤range≤1e9。值错为
DroneControlRange / EVE_DRONE_CONTROL_RANGE / Finite bounded native drone control distance required.，
Details/Issues=null且无伪Attempt。成功才重复Read283/unit9、Read1271/unit128，各即时验单位，
随后真实checked((int)原352)，最后构造Bay。不增加第二容量值规则或省略缓存槽的逻辑Read。
ReadIndex、PlanOrdinal、Source沿实际session；unsupported保Attempt/Capability，不造实际read。
单位失败仍Unit / EVE_UNIT / 实际key，fault/unsupported沿原失败字段及编号。

后段正常拒绝保全部Scope5资源、诊断、warnings、已完成武器及实际读取前缀，DroneBay=null。
调用者按原PermitsUserReads一次Complete，拒绝封锁用户发布/解释读取。checked溢出直接传播
System.OverflowException，不catch、不造业务码或结果对象；旧Scope5仍允许超过intMax的整数。
顺序来自冻结EveFitting.cs 913–923，完整SHA为
e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16。

## 原引用与条件输出

EveOrdinaryEmptyDroneBay为public sealed、internal构造及get-only。CapacityCubicMeters、
BandwidthMegabitsPerSecond、ControlRangeMeters取后段实际Read值；MaximumActive为checked所得int。
CountRead、RangeRead、CapacityRead、BandwidthRead及封闭Reads按此顺序保四个原read引用。
Result新增可空DroneBay。不规范化−0、不clamp、不换单位，也不重算业务值。

仅Scope6在qualification原evaluationQualification之后追加droneBay，null或完整投影：
capacityCubicMeters、bandwidthMegabitsPerSecond、maximumActive、controlRangeMeters、countRead、
rangeRead、capacityRead、bandwidthRead、reads。三个double各紧随原Bits/Class，int保持整数；
四Read及reads沿原完整Read/Source投影与顺序。Scope0–5不出现该字段，原v1字段与相对顺序保持。

## 范围与验证边界

生产仅提供隔离planner、同session后段与条件JSON；默认Host、共同Prepare、Files/CLI不切换。
测试者使用真实准入、raw charge、application、planner、graph、两模式session及一次Complete，
只反射原Host精确七参容器，保各真实stage引用。原OutputPipeline显式Scope4保持。
自然、范围上下界及下一binary64、count intMax/+1、最终±0/负值与混合首错依据已实测prior；
prior的AcceptanceEvidence=false，不追认正式参考。最终unit/nonfinite可达性未证明，早源拒绝
不冒充后段差分。正式九例差分须具体获批接受的T174，175+176默认链完整组合由主控验收。
非空drones/fighters、adapter、五Pending、完整资格/兼容/性能/跨平台、战斗/注册/保存门控保持。
