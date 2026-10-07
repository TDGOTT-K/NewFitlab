# T176：Scope6默认接线与独立Host/Files/CLI验证

本卡是用户授权的正式AO施工范围，替代T176草案的混合写域与旧候选层数/开工接受前置。
生产由newfitlab-5承担，测试由独立测试者承担；两者写域互斥，不使用旧board claim/launch。
本卡由监督主控登记正式机器图；执行者不修改main或其任务图/证据输入。
AO主控独占派工/队列/恢复；接管的监督主控独占正式main串行集成与最终接受。
存储及交接暂停已解除。复用既有生产候选，不重新编码；生产仅补Host/Cli定向最小编译。
参考捕获及独立测试重操作由AO排队协调，阅读/编码不占重槽，生产不跑完整验收。

## 固定输入与阶段门控

- T173/main：`5d959a1ffd8bf39cca044b51d6210ad0c781342c`；实际接受主线为
  `5a813f437131d4ab2134101866da7da025b728ad`，消费路径原字节保持。
- T175生产：`8c5bb3161c16637aa78185cc5e8785dc46bf638f`，独立开发测试已通过，尚非正式接受。
- 仅使用现有newfitlab-5生产树；保留原T175分支后，在本树新建T176分支从固定T173提交开始，
  应用固定T175生产提交及本卡固定提交，记录实际组合SHA与映射；不新建工作树。
  保留原T175树/提交/失败；不得消费main或测试者/参考者变化中的树，不在原T175分支追加T176。
- T174是正式九例差分与最终接受依赖，不是生产接线或独立测试编写/开发检查的前置。
  获得具体独立审查批准、机械发布并接受的bundle后，再固定manifest/批准/提交身份。
  未获批或不能运行时如实标阻塞，不读取未审目录冒充正式参考，不重捕获已有参考。
- T175独立测试若暴露合同变化，暂停实际受影响的接线；实现内部修复则固定新SHA后有因复验。
  当前候选开发/最小编译不代表集成或接受，最终须闭合T173、T175、T174的真实依赖。

consumes：T173上述固定SHA的共同Prepare与本卡列出的旧默认迁移文件；T175固定SHA的
QualificationPlan/Models、EmptyDroneResources消费、EmptyDroneBay实现、OrdinaryQualification/
OrdinaryEmptyDroneBay输出及native-ordinary-empty-drone-bay规格，均allow_candidate=true。
独立测试复用T175已验证role delta：test_base为生产8c5bb316，test_head为
`1a538db42234c60dac92c734086df06dc3fc3845`，原作者测试`165a820ac4cd802275182daaa066c7e24f5fb6f4`。
准确角色路径/证据取OrchestratorPilot/newfitlab/evidence/t175-delivery/delivery-validated.json及固定Git对象；
保原C盘验证树/五回执，不能切换该树使既有证明失效，也不重测未变化T175实现。
T174 Approved/.bundle及参考规格仅在具体manifest获批/发布/接受后消费，allow_candidate=false；
具体round16 manifest6f41b0e6已获board1303批准、发布及T174正式接受；固定来源6e1ff663。
不将round11来源证明或raw-oracle开发差分当作正式九例参考，不改变原批准或捕获身份。

## 生产范围与交包

生产允许修改的完整列表：

1. `src/NEngine.Host/Static/Ordinary/EveOrdinaryStaticService.cs`：仅共同Prepare的planner调用
   从CreateWithGroupsWeaponTailsAndEmptyDroneResources切到CreateWithGroupsWeaponTailsAndEmptyDroneBay。
2. `docs/requests/T176/production/`：固定版本、源码/组合映射、最小编译回执及遗留问题。

保留原准入、raw charge、application、planning、CompileExpandedQualified、query
Begin→Consume→Complete与CompleteUserEvaluation/Explanation、PermitsUserReads接线。
不加服务/DTO/图/session，不重算Bay、排空根、提前Complete或预读用户。
生产Files/CLI、T175实现与JSON schema、Kernel/API、Graph/session/Tail、测试均只读。
若固定版本不支持该单一接点，保存最小原因与受影响路径，不擅自扩写域。

最小阅读：本卡与AGENTS/WORKFLOW/ACCEPTANCE/LEDGER相关项；固定T173共同Prepare、
native-ordinary-empty-drone-resource-host规格；固定T175 QualificationPlan/Models、
EmptyDroneBay实现与native-ordinary-empty-drone-bay规格；Scope6合同和必要的有界直接闭包。
原草案仅溯源，不重新引入其旧accepted-only开工要求或混合写域。

生产仅定向dev-build Host与Cli，零警告/错误，核原候选源码前后不变；
失败仅修自身允许路径并交新SHA，保旧失败。不写或运行独立测试，不跑完整套件。
只提交本范围产物，提交信息`T176: <一句话>`。交包含T173/T175/组合/生产SHA、路径、
接口变化、编译回执、风险；直接送独立测试者和主控。无推送/发布/集成/接受授权。

## 独立测试范围

新测试允许路径：

- `tests/NEngine.Integration.Tests/Host/Static/Ordinary/EmptyDroneBay/`
- `tests/NEngine.Integration.Tests/Host/Static/Files/Ordinary/EmptyDroneBay/`
- `tests/NEngine.Integration.Tests/Cli/Ordinary/EmptyDroneBay/`
- `docs/requests/T176/testing/`

旧测试迁移仅允许以下确切文件，且仅修改受默认Scope5→6影响的期望/直接断言辅助方法；
测试者自行记录具体方法与前后迁移对应，不需逐方法审批。不得扩大到所属目录：

- `tests/NEngine.Integration.Tests/Host/Static/Ordinary/WeaponTails/WeaponTailHostLayout.cs`
- `tests/NEngine.Integration.Tests/Host/Static/Ordinary/WeaponTails/WeaponTailHostOutcome.cs`
- `tests/NEngine.Integration.Tests/Host/Static/Ordinary/WeaponTails/WeaponTailHostTests.cs`
- `tests/NEngine.Integration.Tests/Host/Static/Ordinary/WeaponTails/WeaponTailHostFailureTests.cs`
- `tests/NEngine.Integration.Tests/Host/Static/Ordinary/Groups/GroupHostReferenceTests.cs`
- `tests/NEngine.Integration.Tests/Host/Static/Ordinary/Groups/GroupHostBindingTests.cs`
- `tests/NEngine.Integration.Tests/Host/Static/Ordinary/Groups/GroupHostFailureTests.cs`
- `tests/NEngine.Integration.Tests/Host/Static/Ordinary/Numeric/NumericHostReferenceTests.cs`
- `tests/NEngine.Integration.Tests/NativeFitting/WeaponTailQualification/WeaponTailAssertions.cs`
- `tests/NEngine.Integration.Tests/Host/Static/Ordinary/EmptyDroneResources/EmptyDroneHostChecks.cs`
- `tests/NEngine.Integration.Tests/Host/Static/Ordinary/EmptyDroneResources/EmptyDroneHostBoundaryTests.cs`
- `tests/NEngine.Integration.Tests/Host/Static/Ordinary/EmptyDroneResources/EmptyDroneResourceHostTests.cs`
- `tests/NEngine.Integration.Tests/Host/Static/Ordinary/EmptyDroneResources/EmptyDroneHostOwnershipTests.cs`
- `tests/NEngine.Integration.Tests/Host/Static/Ordinary/EmptyDroneResources/EmptyDroneHostOutputTests.cs`
- `tests/NEngine.Integration.Tests/Host/Static/Files/Ordinary/EmptyDroneResources/EmptyDroneFileChecks.cs`
- `tests/NEngine.Integration.Tests/Cli/Ordinary/EveOrdinaryStaticCliTests.cs`

所有旧样本及实质断言保留：bits/null/source/order/Same、warnings/诊断、错误/退出/完整字节，
Frozen/完整参考/故障先后均不裁。显式Scope0–5与v1字节不改，二参Outcome继续固定4。
默认期望固定写6，不从actual.Scope反推；只迁移默认结构，不放宽容差、不跳过测试。
生产代码、T175测试/输出schema、共享FileFixture.Process、项目/锁/build/任务图/LEDGER、
Oracle及T168/T174资产禁止改；需额外路径时先提交最小有因卡修订请求。

独立期望来自合同/冻结oracle与获批参考，不来自新实现。测试者固定停止写后的生产SHA，
在独立干净checkout记录生产/测试/组合SHA；不重开或中断正在进行的T175独立验证。
最低覆盖：两默认模式、完整JSON/来源、旧显式兼容；tail/Scope5失败屏蔽后根；
Scope5成功后458/unit1与范围检查→重复283/unit9→1271/unit128→checked原352。
Bay四真实Read/封闭Reads、Count原引用、缓存槽复用但逻辑Read不省、ReadIndex/PlanOrdinal、
q/user独立、零pair/no-module、skip与128/129边界保持。

正式九例：natural、range-upper/over、count-intmax/+one、final-zero/minus-zero/negative、
count-over-final-negative；保原请求/31及派生31文件、完整80字段/图/Data/Plan/Store/历史身份。
正常范围拒绝保全部Scope5/武器前缀、Bay=null、精确错误且后两容量不读/用户零发布；
Fault/Unsupported/unit先后与真实Attempt保留。不可准入的unit/nonfinite不得伪造公开可达。
溢出在两Host/两Files入口断言真实OverflowException与原Message；混合错误先范围拒绝。
真实CLI溢出用新目录内有界helper记录exit/stdout/stderr，仅断言非0且无成功stdout，
不调用固定stderr空断言的共享Process，不猜平台退出码或造业务失败结果。

正常Files/CLI先核Host语义，再逐字节比较输出，保原五路径queries-only、exit0/1、
stderr空、协议/加载错误、selections拒绝、binding失配、root/link/junction拒绝、
空格/非ASCII路径、无BOM/newline与输入前后不变。
定向dev-test须非空过滤、真实执行、零失败/跳过；保原失败并直接送生产者修复，短结论送主控。
没有批准T174时仅标开发检查，不宣称正式九例差分已通过。

## 最终集成与接受

本卡不授权写main、旧board claim/launch、兄弟树submit或直接写SQLite。
监督主控另行核精确集成/完整来源/原pin和具体获批T174，固定175+176稳定生产与测试组合，
按既有入口运行当前build/dotnet/handoff及正式九例差分后接受；原suite与完整数值标准不缩减。
非空drones/fighters、adapter、五Pending、完整资格/兼容/性能/跨平台、部署/保存、
战斗纵切/正式注册及完整产品门控保持。
