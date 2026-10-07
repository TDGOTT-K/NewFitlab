# 普通实例自动效果应用：有源契约

本调查消费公开 `EveStaticDataAdmission.Compile` 和 `EveFitInstanceAdmission.Compile` 的结果。
效果展开、自动应用、完整配装资格是不同职责；T114 五项 Pending 不因本调查或下一卡自动解除。
旧应用主循环只读取冻结提交 `d45e7547f6daba2a9d94707ac30d85b2e60b59c8` 的
`src/NEngine.Core/Dogma/EveFitting.cs:447～692、1033`，来源载体由 T900 manifest 绑定。
另外只读主控454/457/459/460批准的28个dispatch窗口，共4767原UTF8字节；
完整路径、精确行号、Git blob及SHA绑定四份本人manifest与紧凑dispatch-sources载体。
下表行号均指旧原文件；helper 未读意味着条件识别集、校验、目标、公式和失败优先级未核定。
表中的可见状态是调用点直接证据，不把其说明文字当成 helper 实现证据。

## 清点输入与可复验身份

`Inventory.csproj` 是本人目录内、无新增包引用、只引用当前已构建 Admission DLL 的离线入口。
仓库统一props仍带既有4.14.0分析器，入口的锁文件固定同版本，没有另选依赖。
`Inventory.cs` 不构造 Admitted 对象、不引用 oracle 或测试 DLL，不修改输入资产。
先按 manifest 原序验证 31 路径、字节数、SHA-256、Git blob；独立重算按路径排序的 subset 身份，
再用与 `StaticDataFixture.Expected` 相同的固定 Binding 做真正数据准入。
准入对象的 Binding/subset/sourceManifest 必须一致；sourceManifest 固定
`a02b4ecad466e3e80e7f40ab7d7e8474c55a508b5be21757fa34a8bf739310a6`。
`source_identity.py` 只对 raw 冻结文件做全文件哈希，不展开未批准正文；逐窗口核载体原字节。

每份清单从真正的 `Plan.Instances` 按原 ordinal 枚举，包含 pilot、ship、模块、紧随的 charge、
原请求技能及准入派生先决技能，不使用 request.items 替代计划。
按每实例 `Data.TypeDogma.Effects` 原 ordinal 列出重复 effect 身份，绝不排序为 effect ID 集合。
逐项对照原 `dogmaEffects` 的 effectID/isDefault 原序。不存在 typeDogma 标 `missing`，
存在但无效果标 `empty`；pilot TypeId=0 的缺数据不是缺类型准入失败。
active 只关联 `Plan.DeclaredStates`，没有声明时为 `{status:absent,value:null}`，不是 false。
Online/Overheated、关系、type/group/category、全部记录来源、modifier 元数据及属性原64位保留。
每来源含表/ID、原文件完整身份、原行和 rawLine SHA；原字节仍在绑定资产，重复来源不合并。
pilot 的属性来源也保留，不能把空 TypeSource 错当没有原来源。
snapshot 只机器摘取 coverage 作定位并保留原文件 hash；不作为清点数值、边或期望缓存。

复验在固定 SDK 下构建当前生产程序集后执行：

```powershell
& 'D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet/dotnet.exe' run `
  --project docs/requests/T125/Inventory.csproj -c Release --no-build -- (Get-Location).Path --check
python docs/requests/T125/source_identity.py
```

首次构建离线清点入口使用同一 SDK、原生 NuGet、`-p:RestoreLockedMode=true`
和 `-p:UseSharedCompilation=false`；无新增包，产出 bin/obj 不提交。

真实准入清点结果：Rifter含16实例（pilot1/ship1/module4/charge3/skill7）、68个效果；
Caracal含19实例（pilot1/ship1/module5/charge5/skill7）、64个效果。
各自仅pilot缺typeDogma，无空effects实例；DeclaredStates为15/18，仅pilot状态absent，
全部已声明Active为false。卡内两份snapshot根部coverage字段缺失，定位明确标absent。
原数据manifest SHA为 `7dadca45d331a82fec6390dd93c9bdaed9fe55c72892129bf988de8a35ec9646`，
subset为 `7824246951439458dc655c4b53473059c8493c3c90fa0c02d40dcfe77c86c68a`；
生成清单固定UTF8无BOM/LF，SHA为
`3e593f5e8f5c49775e10578914081f6c07c65e615a3b386b6a7b2eafcf56ef01`，与Git blob原字节一致。

## 已直接读到的顺序

旧 447 跳过 TypeId=0，其余按 `graph.Items` 原序；448/1033 按 typeDogma 数组原序。
1033 明确缺 typeDogma 返回空序列；`SdeCompiler.Array` 如何处理缺字段未读，不凭名字推断。
450～454 在 gate 前读取 effect/name/category，建立 coverage，计算 booster 选择。
新字段对应 `Instances`、`TypeId`、`TypeDogma.Effects`、`EffectId/IsDefault`、
`EveEffectMetadata.Name/CategoryId/Modifiers`；source/group/category 必须与 effect category 分开。

| 优先级 / 旧行 | 条件与可见行为 | 新字段 / 未读依赖 |
|---|---|---|
| 1 / 453～455 | booster 非0 category先 unsupported_static/BOOSTER_EFFECT_CATEGORY | 普通准入拒绝 booster；Chances 未读 |
| 2 / 456～459 | 非booster implant先 NonCombatEffect，再1/2/5拒绝 | CategoryId=20不在普通入口；NonCombatEffect未读 |
| 3 / 460 | skill cat16 effect132 → external_skill_state，gate前结束 | Instance.CategoryId、effect ID；不负责训练进程 |
| 4 / 461 | Slots成员或16/40/42 → installation_marker，gate前结束 | Slots已核12/13/11/2663；不能仅按空modifier识别marker |
| 5 / 462～464 | utility drone已投影且Definition非空 → outside_static_projection | cat18不准入；Definition/utilityDrones未读 |
| 6 / 465～468 | cat7/group53/effect10先ValidateActivation，成功outside，异常unsupported | GroupId、IsDefault；Crystals校验未读 |
| 7 / 469～472 | cat32/3772～3774先Modifiers；3772 marker，其余applied并追加边 | 普通入口排除cat32；Subsystems未读 |
| 8 / 473～476 | cat7/group862/effect101先ValidateLauncher，成功outside | BombInputs校验未读，不能先按weapon或inactive跳过 |
| 9 / 477 | cat8/ChargeGroup/effect2971 → outside | ChargeGroup已核90/863/864 |
| 10 / 478～481 | cat7/group76/effect48先Validate，成功outside | CapacitorInjector未读 |
| 11 / 482～485 | effect38先Smartbomb.Validate，成功outside | 无source类别前提；helper未读 |
| 12 / 486～489 | effect8037先Vorton.Validate，成功outside | 无source类别前提；helper未读 |
| 13 / 490～493 | effect6995先Entropic.Validate，成功outside | 无source类别前提；helper未读 |
| 14 / 494～498 | cat7/LocalSensorBoost.Recognized先Validate，再active决定添加Modifiers或inactive | 识别2670；Validate/Modifiers未读 |
| 15 / 499～504 | cat7/Energy.Recognized先Validate，成功outside | 识别6184/6187/6197；Validate未读 |
| 16 / 505～510 | cat7/Ewar.Recognized先Validate，成功outside | 识别6425/6426；Validate未读 |
| 17 / 511～514 | cat8/group908/6848或6849先ValidateTarget，成功outside | FocusedInterdiction未读 |
| 18 / 515～518 | cat7/3380先Validate，再active应用两边或inactive | InterdictionEmitter未读 |
| 19 / 519～522 | cat7/8117先Validate，再active应用一边或inactive | Nullifier未读 |
| 20 / 523～527 | cat7/8121先Validate，再active应用一边或inactive | WarpStabilizer未读 |
| 21 / 528～531 | cat7/WarpDisruption.Recognized先Validate，成功outside | 识别39/5934；Validate未读 |
| 22 / 532～537 | cat7/Disruption.Recognized先Validate，成功outside | 识别6422/6423/6424；Validate未读 |
| 23 / 538～541 | cat7/SensorBoost.Recognized先Validate，成功outside | 识别6427；Validate未读 |
| 24 / 542～545 | cat7/Ecm.Recognized先Validate，成功outside | 识别6470；Validate未读 |
| 25 / 546～553 | cat7/Repairs.Recognized先Validate，可能Ancillary.Bind，成功outside | 主/Ancillary识别已读；Validate/Bind未读 |
| 26 / 554～558 | fighter cat87列举能力：非空modifier拒绝，空outside | cat87普通入口排除；Array helper未读 |
| 27 / 559～561 | effect2971/internal fighter bomb → outside | fighterBombs构建未读，普通入口排除fighter |
| 28 / 562～572 | cat7/group1770/6732～6736：active分支完整Validate再按装载/context决定；inactive仍ValidateEffect | CommandBurst两种校验未读，不能inactive绕过校验 |
| 29 / 573～579 | cat8/DefenderStock.ChargeTypeId/103：先父launcher/Pair/name/category核验，再Online决定outside或inactive | Charge32782/Launcher44102/Pair已核；OtherId不保证兼容性 |
| 30 / 580～582 | group4807/effect101模块或group4808/effect12174弹药按Online决定outside/inactive | 可见双分支；OutputUnavailable文本未读 |
| 31 / 583～585 | 通用gate：cat4离线、cat5不热、cat1/2无active或非default且无jumpportal例外 → inactive | JumpPortal识别/ReviewedEffect/签名Modifier已读；Store helper未读 |
| 32 / 586～588 | cat7/6753且context自接收 → outside | context普通入口排除，不能新造默认策略 |
| 33 / 589～592 | cat7/MicroJump.Recognized先Validate再Signature添加一边 | 识别4921/6208/12126；Validate/签名未读 |
| 34 / 593～597 | cat7/6063校验后先添加四传感器边，仍报unsupported | Entosis未读；unsupported不等于图绝对无副作用 |
| 35 / 598～604 | cat7/ReactiveArmor.EffectId：Validate后要求initial，否则故障；成功添加四边 | 常量4928；Validate/Modifiers未读，不制定adaptive政策 |
| 36 / 605～608 | cat7/EmergencyHullEnergizer.EffectId先Validate再四边 | 常量6484；Validate/Modifiers未读 |
| 37 / 609～612 | cat7/BreachControl.EffectId先Validate再一边 | 常量12916；Validate/Modifier未读 |
| 38 / 613～616 | cat7/UtilityActivation.Recognized校验，成功outside，文本区分Compressor | 主/引用识别及常量已读；Validate未读 |
| 39 / 617～619 | cat8/group394、395、396/104/name/category精确匹配 → outside | gate之后，不能将此匹配前移 |
| 40 / 620～622 | cat8/group479/3793/probeLaunching/cat1 → outside | 精确metadata，gate之后 |
| 41 / 623～625 | cat8/DeployedProbe.ChargeGroup/127/torpedoLaunching/cat1 → outside | ChargeGroup548/4088已核；Family文本未读 |
| 42 / 626～628 | cat7/group589/101/useMissiles/cat1 → outside | gate之后，优于通用weapon |
| 43 / 629 | effect9/34/101且cat1/2 → outside_static_projection | gate之后，不生成武器动作或damage公式 |
| 44 / 630 | effect10、cat18/group100 → outside | 普通入口拒绝drone |
| 45 / 631 | 非0/1/2/4/5 → unsupported_static/EFFECT_CATEGORY | 在前述特殊分支及gate之后，未知category不能默认为inactive |
| 46 / 632～677 | 空modifier进入imperative adapters，详见下表 | Modifiers.Count=0不是普通无目标成功 |
| 47 / 678～692 | 声明逐modifier Operation→Semantic.Resolve→Bind，全effect成功才发布边 | T115已有单effect契约，不能替代应用资格 |

所有表中含 try 的特殊分支捕获 EngineException，coverage 为 unsupported_static/原 Code 后继续下一effect。
未读 helper 的异常代码、验证顺序和边构造不能从这一捕获推断。
通用 gate 的布尔组合按原 C# 优先级：1/2类必须 active，且 default 或已审 JumpPortal 例外。
category0不受此 gate 的Online/Active/Overheated过滤；技能等级不足不在这个窗口中筛掉效果。
absent state 是新计划事实；旧 active 字典缺键在调用点用 GetValueOrDefault 得 false，
但 active 字典如何构建不在已读窗口，不能把新清单的 absent 伪写成已声明inactive。

## 空 modifier adapter 与声明原子性

| 旧行 | 空声明下可见精确条件和边 | 未读范围 |
|---|---|---|
| 635～642 | skill11579/effect848必须cat0及精确长name；shipID/LocationRequiredSkillModifier(skill11579)，619→560/op6/无惩罚 | DogmaScope.Select；原字段/目标语义未读 |
| 643～652 | effect6730/6731 → EvePropulsion.Compile，成功applied | Compile及RuleVersion未读，不限cat7的条件不能擅自加上 |
| 654～661 | skill cat16、types20209/20210/20211/20212/20213/25718、1851/cat0/selfRof；charID/OwnerRequiredSkillModifier(skill=source.TypeId)，仅cat7目标，293→51/op6/无惩罚 | DogmaScope；163已缩放的注释不能替代效果数值差分 |
| 662～669 | cat16、types3320/3321/3322/3324/3325/3326/25719、660/661/662/668；charID/OwnerRequiredSkillModifier，292→114/116/118/117、op6/无惩罚 | DogmaScope；可见条件没有额外name/category校验 |
| 670～674 | cat16、types24241/33699/3441/23594/12484～12487/60515、1730；筛cat18/group100，292→64/op6/无惩罚 | DogmaScope；普通计划没有drone，不等于helper已验收 |
| 675～677 | 其余空modifier → unsupported_static/IMPERATIVE_EFFECT_ADAPTER_MISSING | 不可冒充resolved_no_targets或默认成功 |

678～692 的临时 additions 只在全部modifier成功后加入图。
modifier原ordinal内先Operation，再Resolve（可能保留semantic诊断），再逐target Bind；
失败丢弃本effect临时边，但此前effect边及semantic诊断不撤销。
selected=false仍执行完整声明链，最后inactive_side_effect并保留目标数量；不能先跳过未选择side effect。
惩罚资格为source cat7且不是mode且effect cat不是5；新 `EveDeclarativeEdge` 与旧绑定同字段。
T115失败不发布 Expansion，保留SemanticBindings；T116失败不发布部分Query/图，
它与旧 coverage继续策略是不同层契约，自动冷准入应明确自己的拒绝结果，不能伪称旧查询成功。

## 未核实依赖和后续边界

消息454批准的17个dispatch窗口已机械封存为 `dispatch-sources.txt`，
原字节/完整源身份见 `dispatch-windows.json`。已读识别条件补充如下；校验与边helper仍未读。

| 原文件 / 原行 | 直接识别集合 |
|---|---|
| EveFitting.cs / 169～170 | Slots=12/13/11/2663，高/中/低/rig标记；安装容量逻辑未扩读 |
| EveLocalSensorBoost.cs / 16 | 2670 |
| EveEnergy.cs / 21 | 6184/6187/6197 |
| EveEwar.cs / 21 | 6425/6426 |
| EveWarpDisruption.cs / 33 | 39/5934 |
| EveDisruption.cs / 16 | 6422/6423/6424 |
| EveSensorBoost.cs / 19 | 6427 |
| EveEcm.cs / 14 | 6470 |
| EveRepairs.cs / 22、EveAncillaryRepairs.cs / 17 | 7166/4/26/27/6185/6186/6188，加4936/5275/6651/6652 |
| EveBombInputs.cs / 35 | ChargeGroup=90/863/864 |
| EveStaticJumpPortal.cs / 8 | 2152/3674 |
| EveStaticMicroJump.cs / 8 | 4921/6208/12126 |
| EveStaticUtilityActivation.cs / 10 | 67/2726/1738/2757/46/47，加下列五依赖的完整识别集 |
| EveCompressor.cs / 7 | 8364 |
| EveTargetingUtility.cs / 7 | 54/55/2255 |
| EveBurstProjector.cs / 8 | 6476/6477/6478/6479/6481/6482/6513 |
| EveRemoteTracking.cs / 9 | 6428 |
| EveBurstJammer.cs / 7 | 6714 |
| EveReactiveArmor.cs / 7 | 4928 |
| EveEmergencyHullEnergizer.cs / 7 | 6484 |
| EveBreachControl.cs / 7 | 12916 |
| EveDefenderStock.cs / 8～9、14 | LauncherTypeId44102、ChargeTypeId32782；Pair只检查两者精确相等 |
| EveDeployedProbeLoading.cs / 8 | ChargeGroup548/4088 |

JumpPortal.ReviewedEffect的11～34行直接控制流已读：只认group590/4184/4127；
任何default引用返回null；排除16后恰好一个cat1/2 activation且为2152/3674；
2152限定590/4184、3674限定4127。精确name/guid、cat1/discharge6/duration1002、
七false标志及五禁止字段、恰好两modifier且匹配(104,852,2)/(37,20,6)、
显式skill182=24562、finite非负cost6/正duration1002/finite20与852、四单位全部匹配才返回ID。
Number是窗口内本地函数，可直接确认；35～37行Modifier要求恰好五字段，
domain=shipID、func=ItemModifier，modified/modifying/operation精确等于传入参数。
此签名只判结构，不是添加边的adapter；SdeStore/SdeCompiler依赖不猜实现。
对本卡现有模块group55/59/510，不命中group限定；这不是整个普通类别的证明。

消息457批准的7项正文已封存/读取，精确窗口/字节/来源见 `supplemental-windows.json`，
合计771字节，与首批3708累计4479字节；两个原manifest不改写。
消息459批准DefenderStock.ChargeTypeId/Pair、DeployedProbeLoading.ChargeGroup的
三个最短窗口43/131/69字节，精确来源见 `ordinary-windows.json`。
消息460批准Pair引用的LauncherTypeId第8行45字节，来源见 `launcher-window.json`。
四份manifest原样保留，累计28窗口/4767原字节，已读分类依赖闭合；
不会凭两份样本未命中把这些普通可达分支排除出整个普通类别。
Rifter各group55/59、普通弹药group83不命中已读特殊dispatch，
但完整声明/图数值尚未做本调查独立差分，仍只作为下一小卡候选成功范围。
Caracal的skill.3321/skill.3324各有660/661/662/668，合计8个真实空modifier adapter命中，
与662～669精确条件吻合；将它们删掉或当inactive会改变图，不能报完整支持。

普通 T114 能排除非普通类别/context/mutation，却不能排除cat7特殊组、imperative技能、
未知effect类别或声明命中特殊机制。只有查到分类条件才可判断一个effect能走通用链。
Slots及各Recognized、ChargeGroup、EffectId常量决定dispatch优先级；helper内部校验/边则另需最短阅读。
不因同effectID曾在另一source成功而给本实例支持资格，所有判定保留source/type/group/category/state。

补读问题通过board由主控处理；本调查没有读取任何特殊Validate/生成Modifiers链。
下一卡核封存dispatch窗口，再实现有界自动选择及完整coverage/明确拒绝，
不顺带实现propulsion、missile skill、repair或武器adapter。
保留T114五Pending、T201～T205/T110、大规模迁移、正式注册和所有业务兼容门控。
