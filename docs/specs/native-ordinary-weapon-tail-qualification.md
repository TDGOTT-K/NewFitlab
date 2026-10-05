# 有限逐 pair 条件换弹与最终 DPS 资格

`CreateWithGroupsAndWeaponTails(application, chargeValidation)`沿原一次 CreateCore、原槽/group/resource
前缀及原 Scope1 完成 charge 绑定，新增 Scope4。旧入口和 Scope0/1/2/3不变，Host未切换。
Plan原5/6/7参数构造转发8参数构造；Result原6/7/8参数构造转发9参数构造。
新增 TailPlan、CompletedWeaponTails；Failure原构造/Deconstruct保持，Kind末尾追加 WeaponReload。
ReloadContext为非 positional nullable原 ReloadResult，空 JSON 忽略。原武器 Operation末尾追加 FiniteDivide。

## 冷规划与实际顺序

原 WeaponPlan.Create保旧重载，单循环按原 online且loaded pair请求序追加原 final根、同pair
flight四根、tail候选，然后下一pair。原 PairPlan.Roots/RootCount仍只表示final；offset为候选计划位置。
TailPairPlan保原PairPlan、可选同pair FlightPlan及T166 Classify原产物。仅 RequiresSelector追加
module56/null、module38/9、charge161/9、module1795/101和有序T165 span。
最终一次 AdmitWithReloadSpans消费全部候选；空span保原v1 SHA与eager路径，不冷全配装拒绝后pair。
不复制准入、应用、图或程序，不先规划全体final/flight再重排。

Consume保原绑定、初始session及完整资源前缀，TailPlan优先于旧FlightPlan/WeaponPlan循环。
每pair调用原ConsumeFinalPair，成功立即保存final；再复用原ConsumeFlight，成功立即保存flight；
再执行tail、最终NominalDps，完整成功才保存tail行。然后处理下一pair。旧Scope3循环保持。
所有读取经原PairReader和传入的同一session，先fault/unsupported再即时单位核对。
PlanOrdinal与实际ReadIndex独立；跳过后不会用Reads[RootOffset]定位实际read。

## 换弹与故障

静态 TurretChargeConsumptionUnverified/ExplicitVolumeRequired无selector/span/尾部实际read，
行保Reload=null和原Reason，继续最终DPS。OutsideScope只在当前pair final/flight完成后返回
WeaponReload / WEAPON_RELOAD_OUTSIDE_SCOPE / Crystal reload qualification is outside this scope.，
不生成晶体或伪造Reason。Details与Issues保持null。

RequiresSelector实际读最终56且先核null单位，再用原read引用调用T165 ResolveReloadSpan。
Value!=1保ONE_CHARGE_PER_ACTIVATION_REQUIRED，后三根零实际尝试/读取/独占事件，继续DPS。
Value==1依次实际读38/9、161/9、1795/101，各即时核unit；三read全成功才调用T162 Project。
保原decimal容量与IEEE换弹DPS顺序、Code/Message/Details/Issues/null，1795单位优先于容量规则。
T162失败保原ReloadResult引用为ReloadContext；数值规则映WeaponReload，终点非有限映ConsumerArithmetic。
不raw56预选，不提供任意bool/Skip，不便利排空、不重建state/recorder。

最终仅共享IeeeDivide(final.VolleyDamage,final.CycleSeconds)后Finite；不提前有限检查或代数改写。
失败保ConsumerArithmetic / NON_FINITE / Non-finite number.，WeaponContext为FiniteDivide，
保两个原派生操作数、final全部damage/multiplier/cycle实际来源read、尝试值及NonFinite。
这不是Dogma槽fault，没有伪造Attempt。成功行封闭原Final、可选Flight/ReloadResult、Reason/null、
NominalDps及本selector/reload阶段实际reads。

任何后尾故障保当前已经完成的final/flight、此前完整tail行、resources/warnings/diagnostics及
实际读前缀。消费者不Complete或读取用户；调用者按原位置一次Complete(PermitsUserReads)。
结果快照与只读行不会被后续session交错修改；来源Same、物理RelatedSlot、null与IEEE64位保持。

## 验证与边界

独立WeaponTailQualification使用原准入/应用/charge/graph/session，冻结raw Core直接产生期望。
真实Rifter587载484/178与499/210，原技能并集、z.gun.20/a.missile.3、Items正反顺序自然成功；
前导弹flight0或容量0、后炮Gunnery441=-20产生最终cycle0，保原前pair首错。
effect414原唯一modifier将target51改56，仍保source441/operation6/skill3300/domain/function；
raw1→final0.9跳过显式零炮容量并继续后导弹，raw2与441=-10→final1实际选200发。
派生控制核唯一occurrence、原值、完整原/改记录、唯一字段还原及关联provenance哈希。
比较共同语义完整final/flight/reload/reason/DPS与来源64位、首错四字段，不要求全图布局等价。
T159/T160完整获批原字节/manifest/历史身份与原消费者保持，不冻结本卡临时执行；六正式参考属T168。

本地session断言核未选独占fault/cycle/129尾部、选中首停/后pair零读取、各即时单位及后三unit
先于容量、decimal/IEEE拒绝顺序、终点NonFinite、计划/实际编号、部分行/上下文/资源warning、
q/user深度资格隔离、同态sparse来源/RelatedSlot/null/负零、封闭交错与一次发布、旧构造/枚举/预算。
直接补读来源为原Qualification调用链/限定fixture及原Graph/ConditionalRootCursor与冻结EveFitting
740–750/847–895、EveReload及原getter；没有引入新机制族。

开发检查点不等于正式接受。固定消费T165/T166候选，只向前一层；完整组合验收由主控处理。
晶体/特殊family、完整lazy、adapter、五Pending、兼容、性能/跨平台、战斗/注册及产品门控保持。
