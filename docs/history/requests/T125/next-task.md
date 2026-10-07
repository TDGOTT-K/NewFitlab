# 下一小卡建议：有界普通实例效果分类与选择

这是建议，不派发、不授权生产实现；主控先接受T125并审定支持签名表和新卡阅读包。
目标是消除调用方逐effect手选，让一份真正T114计划在**明确的普通声明范围**内自动形成
原序选择/coverage。实际整图接法由后继核定，不增加图/查询入口。
不能命名为完整配装准入，不能把五Pending改成成功。

## 接口与允许修改建议

在 `src/NEngine.Admission/NativeFitting/Effects/Application/` 增加冷入口
`EveOrdinaryEffectApplication.Compile(EveFitInstancePlan instances, AdmittedEveStaticData data)`，
返回不可外构的ApplicationPlan或带source/effect原ordinal和原来源的失败。
成功计划含数据/输入身份、全部有序coverage、每实例原ordinal选择和T115展开；
选择使用冷模型的SourceId/EffectId，不依赖此次未核定的整图实现接法。
数值图/查询仍属T116及后继消费者，不新增Kernel API、不改Host/CLI默认行为。
coverage与选择的关系必须精确：marker/external/inactive/outside均不成为选择，
每个声明成功选择可对应零或多条边；不能按effectID去重，不丢无目标成功。

生产路径只上述新目录；测试在 `tests/NEngine.Integration.Tests/NativeFitting/Application/`，
规格另设 `docs/specs/native-ordinary-effect-application.md`，requests本人目录。
实际任务图、输出/阅读预算和公开冷模型由主控建卡；本建议不修改任何现有卡/门控。
必读当前 `EveDeclarativeEffectExpansion.cs` 及其独立比较测试的准确入口，
由主控只给最短窗口；T125没有读取实现。不得以此卡扩大整图消费施工。

## 支持和明确拒绝

范围先限定为经有源调查审定的source/type/group/category/effect/default/metadata签名表，
包含普通船、模块、弹药和其派生技能；不能只写一个effect ID白名单或开放所有cat0/4声明。
由本卡两份真实清单及新卡独立冻结比较生成支持表，不从snapshot输出反推期望。
候选支持：pilot跳过、skill132外部训练状态、审定Slots/16/40/42标记、已审通用状态gate、
常规weapon生命周期outside coverage，以及未命中特殊分支的非空modifier→T115声明。
精确匹配后的nondefault263与不热3025也应有显式inactive coverage，不能漏记录。

所有未审签名、特殊helper命中、未知category、需要adapter的空声明明确拒绝；
不因为Online/Active/Overheated为false就静默支持未知机制。
缺typeDogma和空effects沿1033不产生effect coverage，但在实例覆盖中分别标记。
无状态记录保留absent；只在已审gate求值时引用旧缺键false规则，不伪造DeclaredState。
booster/implant/drone/fighter/subsystem/context/mutation继续由T114拒绝，不扩大入口范围。

卡内Rifter实际16实例/68效果，是首个无新增imperative adapter的候选成功图，
要在dispatch常量审定与全部原图差分后才能承诺支持；本调查没有完成该图数值验收。
Caracal实际19实例/64效果，skill.3321与skill.3324的660/661/662/668为空modifier，
按旧662～669需要显式missile damage adapter；下一卡必须精确拒绝，
不得过滤这些技能、删除对应效果、称其inactive或沿用手工1024/5131就报告完整支持。
missile adapter独立后续卡负责，不将其偷渡到本卡。

## 最短补读前置

精确source/blob/SHA、窗口和UTF8字节见四份本人manifest，共28窗口/4767字节。
正文经消息454/457/459/460精确批准已封存，验证/Modifiers链未读；以下不授权扩读。
所有路径前缀为冻结 `src/NEngine.Core/Dogma/`。

| 文件 / 成员 | 原行 | 字节 | 原因 |
|---|---|---:|---|
| EveFitting.cs / Slots | 169～170 | 180 | gate前installation marker集合 |
| EveLocalSensorBoost.cs / Recognized | 16 | 53 | gate前特殊识别 |
| EveEnergy.cs / Recognized | 21 | 71 | gate前特殊识别 |
| EveEwar.cs / Recognized | 21 | 75 | gate前特殊识别 |
| EveWarpDisruption.cs / Recognized | 33 | 69 | gate前特殊识别 |
| EveDisruption.cs / Recognized | 16 | 71 | gate前特殊识别 |
| EveSensorBoost.cs / Recognized | 19 | 53 | gate前特殊识别 |
| EveEcm.cs / Recognized | 14 | 53 | gate前特殊识别 |
| EveRepairs.cs / Recognized | 22 | 150 | gate前特殊识别 |
| EveBombInputs.cs / ChargeGroup | 35 | 74 | 弹药gate前特殊识别 |
| EveStaticJumpPortal.cs / Recognized、ReviewedEffect | 8、11～34 | 63、2351 | nondefault gate例外及失败 |
| EveStaticMicroJump.cs / Recognized | 8 | 72 | gate后特殊识别 |
| EveStaticUtilityActivation.cs / Recognized | 10 | 264 | gate后特殊识别 |
| EveReactiveArmor.cs / EffectId | 7 | 36 | gate后特殊常量 |
| EveEmergencyHullEnergizer.cs / EffectId | 7 | 36 | gate后特殊常量 |
| EveBreachControl.cs / EffectId | 7 | 37 | gate后特殊常量 |

已批补读7窗口见 `supplemental-windows.json`：AncillaryRepairs.Recognized17行87B、
Compressor.EffectId7行36B、TargetingUtility.Recognized7行75B、BurstProjector.Recognized8行111B、
RemoteTracking.EffectId9行36B、BurstJammer.EffectId7行36B、JumpPortal.Modifier35～37行390B，
均为同前缀.cs文件，总771B，正文经消息457批准已读；累计原正文4479B。
已批3窗口见 `ordinary-windows.json`：DefenderStock.ChargeTypeId9行43B、Pair14行131B、
DeployedProbeLoading.ChargeGroup8行69B，合计243B，经消息459已读；
Pair引用的LauncherTypeId8行45B，经消息460已读，绑定 `launcher-window.json`。
识别为Charge32782/Launcher44102精确Pair、ChargeGroup548/4088，分类常量链已闭合。
Rifter候选不能证明整个普通输入空间；不需支持的特殊命中只明确拒绝，不扩读Validate/Modifiers链。
普通category7/8可达Defender/DeployedProbe分支，不能用样本未命中推断它们不存在；
下一卡对这些未支持机制明确拒绝，不扩读Family/Validate/Modifiers。

## 有源验收和失败优先级

每份新输入通过真实T113/T114；数据、实例和全定义来源/原序/原64位逐字段对照。
独立oracle从31封存原文件合并真实Store，冻结EveFitting重新执行，不读取snapshot数值作期望。
在已审范围中比较全部图definitions/items/modifiers/关系、原序coverage及reason/targets、
全部semantic字段，再用冻结DogmaEvaluator对同一有序根做原64位/fault/location差分。
原生额外身份独立编码复算，不把旧FitHash/graphHash假冒成原生身份。
Rifter固定5输入：原请求；仅反转items原序；全部模块Online=false且Active/Overheated=false；
全部模块Active=true；全部模块Overheated=true。其余字段沿原输入，均真实重新准入/重算。
固定根原序为ship/37，再gun1、gun2、gun3各51/54/64/158/160，共16根、80结果，
这些属性已在T125真正plan中核存在；完整图/边/coverage仍全字段比较，不只检查这16数值。
先独立测试图投影及冻结求值，不在本卡接生产查询入口；无随机扩样，不放宽原64位检查。

Caracal必须在第一次真实adapter命中定位拒绝，保存此前coverage与semantic诊断但不发布ApplicationPlan。
反例包含同effect不同source、缺typeDogma与空effects、重复effect位置、absent声明状态、
marker优于gate、先Validate再inactive特殊命中不能假装通用inactive、cat0离线仍生效、
cat1/2 active与default组合、cat5热状态、未知category/空adapter/后项声明失败。
控制数据沿31文件真实公开准入，不手造Admitted或绕过源验证，不更改冻结/期望/容差。

入口先完整身份核对，再按实例/effect原序查签名及dispatch；不支持签名明确能力拒绝。
受支持effect按原447～692顺序分类/gate/声明，modifier先Operation→Resolve→Bind。
首个错误位置决定拒绝；T115后项失败不发布部分边，Application失败不发布部分计划，
T116仍按其身份→选择→根→effect→graph的错误先后执行，不让未知根隐藏图错误。
明确拒绝边界不与旧继续式coverage混称等价；成功范围必须保持旧逐字段逐位行为。

固定验收仍为packet、check_source、build180/dotnet180/handoff60，零警告/失败/跳过、真实断言。
主控独占数字时段；预先raw→patched完整1081资产封存，数字后只核身份，最多两轮有因修复。
记录原失败、真实测试数与回执，不能因现有1046测试通过就宣称新机制完成。
T114五Pending、T201～T205/T110、大规模迁移、正式注册与业务兼容政策保持原门控。
