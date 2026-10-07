# 首批基础任务的限定补读决定

状态：主控在现有基础施工授权内批准以下补读；不变更活跃任务的写入范围、固定套件或验收门槛。
任务原阅读包和本决定共同限制读取范围；超出所列片段或预算须再提出最小请求。
冻结正文仅来自 d45e7547f6daba2a9d94707ac30d85b2e60b59c8 的原版 oracle 导出。

## T109：fdlibm 原始表达式与许可

批准 `https://www.netlib.org/fdlibm/` 下的 `e_atan2.c`、`e_acos.c`、`s_atan.c`。
三份正文累计最多 20000 UTF-8 字节，原包 60443 字节，总计最多 80443/300000 字节。
保留来源、SHA-256、Sun 许可和运算顺序；不增加其他数学函数或 EVE 正文。
独立数值诊断不能代替固定 build/dotnet、分析器及游戏逐位差分。

## T107：静态事务、实例与保存入口

批准相对 `oracle/raw/src/src/NEngine.Core/` 的以下九个路径：
`Fitting/FittingEditor.cs`、`Fitting/FittingCompiler.cs`、`Persistence/FittingStore.cs`、
`Dogma/EveFitting.cs`、`Dogma/EveCompiledFit.cs`、`Dogma/EveImplants.cs`、
`Dogma/EveMutations.cs`、`Dogma/EveFitValidity.cs`、`Dogma/EveMetricReadouts.cs`。
`EveFitting.cs` 仅限静态模型、安装、编译相关成员，不扩展战斗正文。
另批准 `Fitting/RevisionKernel.cs`、`Fitting/Contracts.cs`、`Dogma/EveEditor.cs`、
`Persistence/EveSessionStore.cs`、`Dogma/EveBoosters.cs`，累计最多 37341 字节。
这些文件用于区分 synthetic 包装与原生 EVE 事务、保存、增效剂入口，不能用前者推测后者。
新增最多 194019 字节，原包 62387 字节，总计最多 256406/300000 字节。
用途是核对真实静态入口，补全契约证据；旧格式兼容、校准政策、部署形态仍未决。
仅调查和契约产物，不实现这些入口或变更公共 API。

## T102：真实 oracle 场景的输入与投影声明

批准 `Model.cs` 中 WorldState、ShipState、AbilityState、MissileState、CombatEvent、
IController、Observation、Decision、Intent、Vec3 的声明和默认值，累计最多 10000 字节。
批准 `Simulation.WarpEntry.cs` 的 PrepareWarpEntries、UpdateWarpGuidance 夹具相关条件，
累计最多 5000 字节；批准 `WarpEntry.cs` 的输入声明和资格判定，累计最多 4000 字节。
批准只读 `tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj`，1277 字节。
另批准 `Bombs.cs` 的 BombSettings/BombState 声明及 Damage 存活/HP/Status 过滤，最多 3000 字节；
`NativeMotionGraph.cs` 的 NativeMotionBinding 声明和 Query 输入根/绑定条件，最多 4500 字节；
`Dogma/DogmaGraph.cs` 的 DogmaGraph/DogmaItem/DogmaModifier 输入及常量声明，最多 2500 字节。
批准 `VortonReceiver.cs` 的准入条件，784 字节，限定处置见 `warp-input-metadata.md`。
批准 `FighterMissileReceiver.cs` 第 8 行及第 14～22 行，672 UTF-8 字节，
限定处置与冻结身份见 `warp-receiver-admission.md`；不追加完整文件或 ValidateSource。
新增最多 31733 字节，原包 267505 字节，总计最多 299238/300000 字节。
不通读 Model.cs，不实现 Rules.Eve。真实 oracle 记录与新引擎等价验收必须明确区分；
本补读决定不解除纵切契约门控或 runtime_registration_enabled。

## T108：Sin/Cos 的原始参考

批准 `https://www.netlib.org/fdlibm/` 的 `k_sin.c`、`k_cos.c`、`s_sin.c`、`s_cos.c`，
四份正文累计最多 20000 字节，用于内核、包装分支、求值顺序、常数及 Sun 许可的核对。
批准只读复用 `docs/requests/T104/check_reference.py`，最多 12000 字节；
原始 C 参考构建可复用该脚本已经 SHA 固定的七份 Netlib 输入，不增加其他来源。
这些参考输入仅用于数值基准，正文合计最多 30000 字节，所有附加阅读最多 62000 字节。
原始任务包加上述上限必须小于 300000 字节；不扩展 EVE 正文或 Tan/其他函数。
记录最终来源、SHA-256 和许可；不读旧仓库可变 HEAD，不改变两段约减或公共 API。

## T103：冻结图导出与数据来源

批准 `EveCompiledFit.cs`、`EveFittingGraphSnapshot.cs`、`Serialization.cs`，共 8352 字节；
以及冻结 `tests/NEngine.Tests/StaticSkillScopeTests.cs` 的 7664 字节和固定静态技能数据的
`provenance.json` 实际全文 7643 字节；`EveFighterFitTests.Fixture` 方法及必需声明最多 2000 字节。
后三项只用 git show d45e7547 读取，不能读取可变 HEAD，不读相邻 fighter 测试或其他 helper。
追加最多 25659 字节，原包 203222 字节，总包最多 228881/300000 字节。
接口批准、固定八文件定位和来源核验边界见 `static-graph-adapter.md`。
不通读 JSONL，不把未知来源改名为真实 SDE，不解除机制迁移门控。
