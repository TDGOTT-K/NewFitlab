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
任何独立失败都不给完整资源行或warnings；已有槽诊断只是不完整前缀。
拒绝后由Host以false关闭，原用户准备错误保持，其余NotEvaluated、成功索引和用户解释Reads为空。

## 验证范围

T137原期望与公开Analyze共同子投影比较全部字段、null、次序及IEEE64位；不改冻结文件。
原Rifter/Caracal、合法rig、槽31/尺寸错误、CPU/PG超限、六资源错误及校准多rig/边界/单位/
负值/求和溢出/重排都保原控制；离线rig与占位仍在T135应用层拒绝。
完整冻结返回保留hardpoint/group等未迁移诊断，不以子投影宣称完整Analyze等价。
其他有界控制验证容量小数/负值、真实rigSize定义换ID、多个槽错误仍收资源、session对象绑定、
单state/Replay与原来源、只读集合、失败无用户发布、256/257预算与重复用户根拒绝，
以及129链资格缓存不预热用户闭包。证据与实际控制以测试源码及board回执为准。

五Pending保持；Host/输出尚未接入。完整Analyze首故障、全部安装/资源、弹药、adapter、
性能、战斗、正式注册和产品验收门控均未由本子资格解除。
