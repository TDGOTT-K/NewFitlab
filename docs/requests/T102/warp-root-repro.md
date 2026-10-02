# 真实跃迁入口的根属性最小复现

其他五类已由原版oracle生成实际状态/事件记录，跃迁输入尚未冻结为成功夹具。
当前输入SHA-256为`7beb6feeadeecbe303618c9eadc9659809b1f2f5841ddf6b998504bcf426ab4b`。

复现入口：编译当前Integration项目后，以反射调用
`WarpFixtureInput.Create(root)`，再执行
`./tests/fixtures/boundary/capture.ps1 renewal-warp-entry`。
输入为本任务目录的 `renewal-warp-entry.input.json`，不是新EVE处理器。

原版NativeMotionGraph.Query除4/70/37/552/76外，还无条件查询其他接收端根。
两轮有界补根后的VortonReceiver准入问题，已由主控决定99/101定位为6186元数据不符。
当前受控图按限定处置，将6186名称设为`chainLightningDamageResistance`、UnitId设108，
保留DefaultValue=0、Stackable=true和值1；图与快照hash随输入重新生成。
另按决定109，2189名称为`fighterAbilityAntiFighterMissileResistance`、UnitId为108，
同样保留Value=1、DefaultValue=0、Stackable=true。不增加2170，未读取ValidateSource。
已获准读取VortonReceiver.cs784字节和FighterMissileReceiver第8及14～22行672字节；
保守阅读包上限299238/300000字节，后者SHA-256为
`525af8ce41acb0329f694303593290d97260e57871e3884e08cd872919d00c41`。

该输入在第一边界仍失败，尚未到实际支付或离场：

```text
NEngine.Core.EngineException: Bounded integral signed status required.
WarpDisruption.Status:35
EffectSystem.Query:488 / EffectSystem.Reconcile:299
Simulation.ReconcileEffectsAndLocks:751
Simulation.Boundary:200
Simulation.RunUntil:48
```

失败已通过共享board消息113送主控。按109的“新失败仍保留并停”，
此路径暂停：未读WarpDisruption正文，不猜根或元数据，不继续增加capture轮数。
请主控决定该准入依赖的限定处置或拆分边界；其他五类逐位回归与独立命中断言继续。

前一个FighterMissileReceiver准入失败的实际输入原位另存为
`tests/fixtures/boundary/renewal-warp-entry.fighter-receiver-failure.input.json`，
SHA-256为`7cd34a59e8471c38938b23a625bb5b0802367c1f6ebf1852e059923fe2013529`。
原始固定dotnet回执`evidence/dotnet-73c6bfe92f04/`保留该故障和完整栈；不删除或覆盖失败。

控制图明确标为controlled-fixture-no-SDE，不能冒充真实SDE配装覆盖。
实际支付/离场仍须真实执行；纯KinematicReady不会替代该类别的验收。
