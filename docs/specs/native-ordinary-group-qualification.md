# 同图硬点与装备组子资格

`EveOrdinaryQualificationPlanning.CreateWithGroups(application)`消费原成功的
CompileWithInstallation产物。与Create共用冷规划，只生成一次有序根列表并准入一次。
原Create、数值Scope=0与原数值行为保持；新增模式Scope为
`SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibration=1`，不代表完整安装或执行资格。

Plan.GroupPlan在原模式为null；扩大模式的具体计划与各小类均不可外构，集合封闭只读。
硬点成员保原InstallationModule、DeclaredState、TypeDogma marker引用及EffectMetadata；
装备组成员保原槽描述中的模块来源。Application/InstancePlan/InstallationValidation/Slots
保同一对象，不重新检查应用、不重复展开效果。模块来源不由外部传入，技能和弹药不计入。

## 有序规划与读取

根序为原槽容量/rigSize，ship101 launcher、ship102 turret，然后各真实GroupId首次出现顺序。
每组依次1544全部已装、978 Online、763原DeclaredState.Active，成员保持输入顺序。
最后接原CPU/PG/calibration根，保重复根；一次CompileExpandedQualified生成图。

`Consume(plan, session)`签名不变，核同一实例、根计划及原展开对象序列。
在原槽循环与资源循环之间读取GroupPlan，使用原同一个Read函数、state或Replay；
两种模式没有额外图、状态、回放或通用规则callback。最终发布仍由调用者一次
CompleteUser*(result.PermitsUserReads)决定，消费者不提前封闭会话。

## 硬点与group语义

硬点marker40/42计全部已装成员，包括离线；双marker分别计入两个集合。
Used为成员数，Capacity为最终图值，Remaining=Capacity-Used，WithinCapacity=Used<=Capacity。
不加单位、正值、取整或warning规则。超限产生完整HARDPOINT_LIMIT：原label、用量、容量、
Ordinal排序的全部输入名称，InstanceId=null；Details为/items、船TypeId、ResourceId、
Used、Limit及ship101/102依赖，其余null。排序只用于消息，不改变成员或根顺序。

group每个范围读取全部最终图值，过滤零和负值后取正最小值；无正值不限制，相等通过。
超限依次QUANTITY_LIMIT、ONLINE_GROUP_LIMIT、ACTIVE_GROUP_LIMIT，消息为group及原GroupId；
InstanceId=null、Details除Dependencies外全null。Dependencies保该范围全部读取键，
包括非正值成员，不只记录提供限制的成员；Sources引用原session中的实际读取对象。
原请求状态拒绝保持，gyro-active不产生计划、不构图或数值读取。

诊断顺序为槽/rig→两硬点→各group，规则错误仍继续读取资源。
Resources展示顺序为CPU/PG/calibration→launcherHardpoints→turretHardpoints。
故障、unsupported、资源单位或值错仍独立失败，没有部分资源或warnings；已收诊断仅为
实际读取前缀。早group故障优先于后资源单位错，不排空后缀。
IsComplete只代表此有限循环完成；PermitsUserReads要求无独立失败且无规则诊断。
结果Reads为封闭快照，后续调用者推进或关闭session不能改写它。

## 验证边界

GroupQualification独立测试按控制键读取T139原expected/controls，重新执行公开冻结参考，
核身份及完整原返回；十五可达控制比较五项有限资源、全部Errors/Warnings、null、原序及64位。
group/硬点每根最终值还与原TracesInRuleOrder逐位比较；不把来源投影解释成动态执行事件。
gyro-active保公开参考完整状态错误和group错误，同时验证新应用真实拒绝，不剔诊断凑相等。

局部派生控制通过原公开Analyze获取期望：异质组员正最小/零/负值/负零/小数/边界、
硬点负值/负零/小数/异单位、真实声明效果修改group最终值及规则错误并存资源warning。
原始输出、派生输入/manifest、修改记录、实际加载Core身份保留.tools/T141-local-reference。
另测实际故障前缀、unsupported、资源优先级、对象绑定、只读来源、重复根、单state/Replay、
用户索引/256预算/重复拒绝及129链独立缓存；旧数值99控制与冻结期望均保持。

不接Host，不实现弹药资格、其他adapter或完整Analyze首故障等价。
五Pending、战斗、正式注册、性能与完整产品验收门控保持。
