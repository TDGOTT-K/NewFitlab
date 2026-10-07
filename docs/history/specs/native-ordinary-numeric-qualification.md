# 普通槽与资源数值子资格

`EveOrdinaryQualificationPlanning.Create(EveOrdinaryEffectResult)`只接受成功的
CompileWithInstallation产物；返回不可外构`EveOrdinaryQualificationPlan`或独立规划错误。
原Application、InstancePlan、InstallationValidation与Slots保引用，不再次验证安装、应用、
展开效果或构图。缺检查对象、失败检查/应用、跨实例绑定不生成规则计划。
规划根只能从原Slots与真实定义推导，不接受外部规则来源。

Slots原序逐项ship容量14/13/12/1137；每个rig紧接ship与module的唯一名称rigSize属性。
rigSize按绑定定义解析，无1547支持白名单。名称缺失/不唯一在冷规划拒绝。
后接ship49/48、ship15/11、全部marker2663模块1153原序、ship1132。
规划根保重复，RootPlan绑定同一实例计划对象；不占用户256根预算。

`EveOrdinaryQualification.Consume(plan, session)`只读取传入的session，核原InstancePlan、
RootPlan及应用Expansions对象序列。错绑定、已封闭或已消费的session返回独立失败，不重建状态。
唯一共享变更是session的internal只读Query getter；不增加公开session/Kernel能力。
求值与解释走相同规则循环；本消费者不调用CompleteUser，后继Host使用PermitsUserReads关闭session。

## 规则与返回

槽以原SlotIndex>=最终容量生成SLOT_UNAVAILABLE；rig两最终尺寸直接不等生成RIG_SIZE。
不新增单位、取整或正值限制。所有槽诊断完整收集后继续资源读取。
每个资源根成功读取后立即核单位：CPU106、PG107、1153无unitID、1132为120。
单位错返回EVE_UNIT/实际key/Details=null；不排空后续根。
全部根成功后，按CPU/PG/calibration检查负值与非有限；失败为EVE_RESOURCE_VALUE/资源id。
校准按原模块序的double selector Sum归约；解释排序不能决定求和顺序。
Used/Capacity保原值；Remaining=Capacity-Used，WithinCapacity=Used<=Capacity，不夹紧。

结果Scope固定为SlotCapacityRigSizeCpuPowergridCalibration。
IsComplete仅表示该有限规则循环完成；PermitsUserReads要求完成且槽诊断为空。
资源超限收完整RESOURCE_EXCEEDED warning，允许只读发布；不是Compile执行资格。
Diagnostics/Warnings/Resources保原序和全部字段；诊断与资源Sources保实际read对象，
read.Source保真实定义/实例/单位/边等引用。Reads封闭快照保实际前缀，不受后续session读取影响。
规则诊断的Sources同时给出实际根序号及原Slot来源；FirstFaultIndex仍属于原用户查询。

Failure区分SessionBinding、SessionState、ReadFault、Unsupported、Unit、ResourceValue。
读故障保Attempt及其Fault/Slot/来源；unsupported保Capability和无Slot/Value/Fault的尝试，
不加入实际Reads。单位错误保成功read和ReadIndex；资源值错误按资源id定位，没有伪造根故障。
旧槽/group/资源部分独立失败不给完整资源行或warnings；已有槽诊断只是不完整前缀。
拒绝后由Host以false关闭，原用户准备错误保持，其余NotEvaluated、成功索引和用户解释Reads为空。

## 验证范围

T137原期望与公开Analyze共同子投影比较全部字段、null、次序及IEEE64位；不改冻结文件。
原Rifter/Caracal、合法rig、槽31/尺寸错误、CPU/PG超限、六资源错误及校准多rig/边界/单位/
负值/求和溢出/重排都保原控制；离线rig与占位仍在T135应用层拒绝。
完整冻结返回保留hardpoint/group等未迁移诊断，不以子投影宣称完整Analyze等价。
其他有界控制验证容量小数/负值、真实rigSize定义换ID、多个槽错误仍收资源、session对象绑定、
单state/Replay与原来源、只读集合、失败无用户发布、256/257预算与重复用户根拒绝，
以及129链资格缓存不预热用户闭包。证据与实际控制以测试源码及board回执为准。

五Pending保持；普通Host沿同一session消费有限资格。完整Analyze首故障、全部安装/资源、adapter、
性能、战斗、正式注册和产品验收门控均未由本子资格解除。

## 最终常规武器子资格

CreateWithGroupsAndWeapons(application, chargeValidation)共用一次CreateCore与RootAdmission。
先核原成功应用、原安装及同实例，再要求原charge为Scope1/LimitedComplete、Plan同对象；
不重复raw检查、准入、展开、构图或求值。原Create/CreateWithGroups及五参Plan构造保持。
WeaponPlan封闭保原charge、CompletedPair、InstallationModule；按原实例索引与Same绑定，
只选Online且装载的已完成pair，保PairIndex/ModuleIndex与请求序；无选中pair也保真实空计划。

Scope2为SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibrationConventionalWeaponDamageAndParameters。
旧完整slot/rig/group/resource根为固定前缀。每炮追加13根：charge114/113、module64/104、
charge116/113、module64/104、charge117/113、module64/104、charge118/113、module64/104、
module51/101、module54/1、module160/null、module620/1、module158/1；每导弹追加8根：
charge114/113、116/113、117/113、118/113、module51/101、charge654/1、653/10、1353/null。
斜杠后为expectedUnit，身份取原pair.Module/Charge.Id；每项保RootOffset/RootCount。
炮四次64均真实ReadNextQualificationRoot，同slot自然复用缓存；导弹不读64。

Consume一次，完成旧资源后才消费尾部；每读先实际fault/unsupported再单位。
按114/116/117/118逐项共享FiniteMultiply，导弹亦damage*1；四项完成才读51并IEEE除1000，
统一拒cycle<=0或任一负分量，EVE_WEAPON_VALUE/原输入InstanceId。OrderedSumFinite从正零
按原序归约，只在终点检查有限；不先sum raw、不夹紧、不绕session读取数值。
炮读完54/160/620/158才检查tracking/resolution>0、falloff>=0及有限；54不新增非负要求。
导弹读完654/653/1353才检查全部有限且>0。三公开失败四字段精确匹配T157/null。

CompletedWeaponChecks仅加入完整成功pair，保四分量、cycle、volley、炮/导弹参数及全部原read、
pair/installation对象，没有DPS。原六参Result构造、Failure六参构造/Deconstruct与Kind0–5保持。
追加WeaponValue/WeaponParameters/ConsumerArithmetic、Issues恒null与nullable WeaponContext。
共享运算非有限保实际运算、操作数read、尝试值和NonFinite，Code=NON_FINITE、
Message=Non-finite number.；不制造Faulted根Attempt。真实根故障保Attempt/Fault/Capability/ReadIndex。
武器失败保全部已完成资源、warnings、旧diagnostics和先前完整weapon行及真实读取前缀，
立即停止后字段/后pair；旧资源失败仍为空资源/warnings。调用者按原决定关闭同一session，
消费者不CompleteUser，失败不发布用户。原Item/Definition/ExplicitValue/BaseSource/Modifiers、
slot/64位/来源顺序与Same均保持；交错调用不改变已封闭结果。

五公开参考核最终成功投影及三精确拒绝，独立消费者和Host两入口共原T156对象链。
原完整图/根、旧资格/参考/预算/129链/故障/解释断言保持；旧Host五方法以完整旧布局加独立
请求推导尾部核总Count，公共fixture不改。溢出及最终cycle零/负/下溢仅属本地session不变量，
没有新增公开冻结期望。Scope2不代表完整逐pair final→flight→crystal/reload→DPS trace，
不输出flight/reload/DPS，不承诺完整Weapons、全局首错或完整产品验收。
