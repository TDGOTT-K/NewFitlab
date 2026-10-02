# 真实跃迁输入与保留的准入复现

当前六类参考基线已包含真实跃迁输入、固定记录和独立命中断言。
来源为未修改的d45e7547原版oracle；受控图为controlled-fixture-no-SDE，不代表SDE配装。
独立新EVE等价归T110；正式运行注册仍关闭。

## 当前成功输入

- 输入：`tests/fixtures/boundary/renewal-warp-entry.input.json`，SHA-256为
  `fabe5d4269c108c11038ce071deddded89dd95b59d72731bd993f66b9592bc20`。
- 记录：`tests/fixtures/boundary/renewal-warp-entry.oracle.json`，SHA-256为
  `ab105f2cbf8218609795958c1faca879c5d9d8e96b7d17e62bc0add252f55b8f`。
- 图及快照hash：`83596a7a55200eb138892b78191c035151eb289983e9bffa55861c64406ffc9d`。

生成器只采用`docs/requests/T900/warp-fixture-correction.md`核实的七项修正：
104/153名称和单位、4/37/600单位，以及显式1281=1、1538=0。
6186/2189的已核名称、单位108、值1及其他定义/值保持；DefaultValue=0、Stackable=true。
质量100000000、系数0.000001、路线200km、基础速度1×倍率3构成3 AU/s受控场景。

固定边界为0/1000000微秒。首次激活支付10后电容5；同刻续费因不足10失败，旧效果EXPIRED，
速度上限200→100。进入速度位模式40544C6AD2A71CD2满足新上限75%，但不满足旧上限75%。
WarpEntryReady12→WarpPaid13→SpatialDeparture14均在1000000微秒，舰船与行程实际inTransit。
费用位模式3F2185F352B66F39，余额4013FFDCF4195A93；支付回执、事件金额和实际电容逐位对应。
旅行时长11612961微秒、安排到达12612961微秒；没有覆盖到达、受扰或部分支付。

参考记录由卡内唯一一次限定capture产生，不在回归测试中生成。
正常复验使用`BoundaryRegressionTests`和`Renewal_speed_change_reaches_real_warp_payment_and_departure`；
比较一侧加载固定记录，另一侧重新执行真实oracle。

## 保留的失败输入

以下字节取自固定本人产物f5fd5ba0641b184b99a88fae9a7d83e58b9b4fcf，无成功参考记录。
本树仅复制其输入；原树`.worktrees/T102-1/`及原始失败回执保持原位。

| 输入 | SHA-256 | 第一边界的真实准入失败 |
|---|---|---|
| renewal-warp-entry.fighter-receiver-failure.input.json | 7cd34a59e8471c38938b23a625bb5b0802367c1f6ebf1852e059923fe2013529 | FighterMissileReceiver.Evaluate:17，Pinned receiver attribute name and unit required |
| renewal-warp-entry.warp-status-failure.input.json | 7beb6feeadeecbe303618c9eadc9659809b1f2f5841ddf6b998504bcf426ab4b | WarpDisruption.Status:35，Bounded integral signed status required，Code=WARP_STATUS |

路径均在`tests/fixtures/boundary/`。复现时将相应文件作为BoundaryInput传入OracleBoundaryAdapter，
调用Advance(0)，不覆盖当前成功输入或重新capture。后者最小栈为：

```text
WarpDisruption.Status:35
EffectSystem.Query:488 / EffectSystem.Reconcile:299
Simulation.ReconcileEffectsAndLocks:751
Simulation.Boundary:200 / Simulation.RunUntil:48
```

BoundaryManifestTests核对两份失败输入原始hash，并实际断言保留的WARP_STATUS失败。
完整日志分别仍在旧树的dotnet-73c6bfe92f04、dotnet-3ad53d11c38d等原始回执中。
