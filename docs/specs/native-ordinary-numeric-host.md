# 普通Host有限槽、硬点、group、资源与最终武器资格

普通EvaluateOrdinary与ExplainOrdinaryInitialEvaluation消费CreateWithGroupsAndWeapons模式。
Prepare一次实例准入、一次ValidateWithWeaponSources、一次CompileWithInstallation，
把原charge传一次CreateWithGroupsAndWeapons，成功后把原应用Expansions
与原RootPlan传入一次CompileExpandedQualified。图成功才创建一个state或初始Replay，
Consume一次并将原PermitsUserReads交给同session的CompleteUser方法。解释不先求值。
Host不重复安装检查、效果展开、规则循环或资源算术，不另建服务、图或输出协议。

两种原Host结果增加QualificationPlanning与Qualification，直接保存真实对象。
原internal三参、四参签名保持，委托新增六参构造；没有可选参代替旧签名。
原状态InstanceRejected=0、GraphRejected=1、Evaluated=2、ApplicationRejected=3不变，
追加QualificationRejected=4。优先级为实例拒绝、应用拒绝、规划拒绝、图拒绝、
消费不允许发布、Evaluated；显式入口两项始终null，不自动接入普通资格。

规划拒绝没有图或数值结果；图拒绝保原规划对象但不Begin/Consume。
消费失败或槽/尺寸/硬点/group诊断保原图、资格结果与Complete(false)的未发布用户结果。
武器尾部独立失败保已完成全部资源/warnings和先前完整weapon行；旧资源部分失败仍不保部分行。
用户准备错误保留，其余NotEvaluated，成功索引为空、FirstFaultIndex=-1，解释Reads为空。
资源超限warning允许发布。用户根自身fault仍为Evaluated，保原fault、成功前缀和索引，
不混作资格fault；资格单位/负值/非有限/fault/unsupported保真实失败定位和读取前缀，
不补造部分Analysis、资源行或warnings。

Scope2为SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibrationConventionalWeaponDamageAndParameters，
GroupPlan与WeaponPlan均为真实原计划；后者绑定原Scope1 charge/完成pair及安装对象。
根序为槽/rig、ship101/102、各group按1544全体/978在线/763声明激活的成员，最后资源根；
资源后接Online装载pair的13炮根或8导弹根，精确单位/顺序/算术见numeric-qualification与
ordinary-final-weapon-qualification。组与成员保输入序，重复根不去重。
诊断顺序为槽/rig、硬点、group；规则诊断仍读全部资源和武器尾部
及warning，故障/unsupported则保真实读取前缀，不排空后缀、不发布用户。
资源展示为CPU/PG/calibration、launcherHardpoints、turretHardpoints五行。
规划、应用、实例、安装Slots、RootPlan、图Expansions及读取来源保持原对象；
槽/rig诊断Origin来自原Slots，硬点/group的Origin=null、Sources来自原Reads。
资格与用户重叠根共原state/Replay槽。独立Create/CreateWithGroups及其Scope0/1保持原行为。
资格不占用户256根预算，不预热用户129链支持边界。五Pending保持；不声明完整Analyze
首故障等价、flight/reload/DPS、额外adapter、完整安装/资源、完整产品、战斗或正式注册资格。

## 控制与参考

Numeric目录将T137/T138固定35控制逐一接入实际Host两种模式，读取原expected.json，
同时执行未修改公开冻结Analyze；共同投影为槽容量/尺寸/硬点/group六类诊断及五资源，
原槽/尺寸/三资源的字段、数值和顺序不删。
全部字段、null、顺序、资源/诊断数值IEEE64位保持，完整冻结返回不删除其他诊断。
新增多槽错仍读资源、CPU/PG恰好满载和超限、容量小数/负值、早期单位错与后根fault/
unsupported、缺metadata冷拒绝、256预算/原索引/129链、真实构造与显式入口、
解释先调用/请求交错/同槽事件唯一/原来源引用及只读集合控制。
原十二合法变体全图/全根差分与原用户fault断言保持。
Groups目录复用T139固定16控制，两种Host入口独立运行：十五可达中七发布、八资格拒绝；
gyro-active保ApplicationRejected及完整状态诊断，没有规划、图、数值或解释读取。
完整冻结返回仍保drone等未迁移行；RuleReadOrder是来源支持的计划，不是执行事件流。
接线控制覆盖早group故障/unsupported优先于后资源单位错、完整规则诊断后的资源失败、
拒绝仍读资源warning、用户准备错误原索引、交错请求及重叠硬点/group根共Replay槽。
派生warning控制先调用公开Analyze，完整输出、输入、manifest及来源身份留在
.tools/T144-local-reference；不从新Host结果计算旧期望。

局部NumericFixture只补合成Host故障/图拒绝控制缺失的合法资格定义、单位、容量与默认零资源，
不改公共ApplicationFixture/PilotDamageFixture或原用户根、算术、源值、fault、前缀和来源。
硬点/group只补缺101/102/1544/978/763定义及默认零，不加单位/marker或覆盖原值。
InstallationHostAssertions.Compare对真实34268增加尺寸拒绝、完整Details/来源及不发布断言；
原安装成功/Slots/五Pending保留，31680合法分支继续原求值解释比较。

FinalWeapons独立测试消费原T157五完整参考，Evaluate与Explain均核最终成功伤害/cycle/volley/
参数、三拒绝Code/Message/Details/Issues及null，原ChargeValidation沿应用/规划/图/结果Same。
旧Numeric/Groups控制保原完整公开捕获；布局严核旧前缀、独立请求推导尾部和总Count，
新增读取从同次完整Analysis.Attributes核64位/定义/单位/来源及原修饰步骤与公式。
公共GroupQualificationFixture不改，Scope2辅助保持原诊断/资源/warning/来源全部断言。
旧资源失败以旧布局终点ship1132定位，三Online炮39新增根均未读，不以裁尾取得旧Count。
开发检查只证明候选，完整组合build/dotnet/handoff及正式接受仍由主控完成。
