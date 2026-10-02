# 同刻夹具的限定补读与交付边界

当前冻结提交为 `d45e7547f6daba2a9d94707ac30d85b2e60b59c8`，原始阅读包为 267505/300000 字节。
`Simulation.cs`、`Effects.cs`已在包内。输入补读已由共享决定71/85批准，
Vorton准入片段由99/101批准，FighterMissileReceiver限定672字节由109批准；
只读指定声明/方法，不通读所在文件。

最终限定包：

- `oracle/raw/src/src/NEngine.Core/Model.cs`：`WorldState`、`ShipState`、`AbilityState`、
  `MissileState`、`CombatEvent`、`IController`、`Observation`、`Decision`、`Intent`、`Vec3`
  的声明和默认值，合计最多10000 UTF-8字节；不读其他机制类型。
- `oracle/raw/src/src/NEngine.Core/Simulation.WarpEntry.cs`：只读
  `PrepareWarpEntries` 与 `UpdateWarpGuidance` 的夹具相关条件，最多 5000 字节。
- `oracle/raw/src/src/NEngine.Core/WarpEntry.cs`：只读请求/设置的输入声明和资格判定，最多 4000 字节。
- `tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj`：1277 字节，核对冻结 DLL 引用、
  测试框架与夹具加载方式，不修改项目文件。

`native-input-reading.md`中Bombs/NativeMotionGraph/DogmaGraph三片段上限10000字节，
另有VortonReceiver.cs784字节及FighterMissileReceiver第8及14～22行672字节；
总追加上限31733，保守包299238/300000。
超预算或需要其他正文须向主控给出最小请求；WarpDisruption正文未获准，仍未读。

当前新引擎尚无EVE战斗处理器，允许路径也不包括Rules.Eve。按决定83交付六类实际oracle输入、
必需字段投影、固定边界的逐位回归与命中证据，明确区别于新 EVE 处理器等价验收；
共享比较器/阶段/命令次序反例保留，运行注册及纵切门控仍关闭。
六类独立新EVE adapter差分仍在remaining，不在测试中伪造迁移实现。
当前五类加一个续费失败变体已有记录，第六类的新准入阻断依109停止，见warp-root-repro.md。
