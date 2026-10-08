# 案例库格式

总体设计见 `docs/ARCHITECTURE.md` 第 9 节。本页规定各类文件的格式，采集脚本和 `ne check` 都按这里读写。

## 静态配装案例 `cases/fits/<id>.json`

```json
{
  "id": "kb-582-bantam",
  "source": "zkillboard inferred fit, kb-representative-fits-v1",
  "eft": "[Bantam, Name]\nDamage Control II\n...",
  "skills": "all5",
  "states": { "high:0": "active" }
}
```

- `id`：文件名，只用小写字母、数字和连字符。
- `eft`：标准 EFT 文本，Pyfa、旧引擎和新引擎都从它导入。
- `skills`：现在只有 `all5`（全部技能 5 级）。以后加具体技能档案时再扩展。
- `states`：可选；未写的模块默认 online，能激活的不自动激活。键是物品路径（见下）。
- `droneActive`：可选；`{ "drone:0": 2 }` 指定该 EFT 无人机组中已放出的数量，默认 0。
  数量须在 0 到该组总数之间；超出最终角色放出上限或舰体带宽时报告装配问题，输出按 EFT 组顺序取可放出数量。
- 需要 EFT 表达不了的输入（深渊变异、增效剂副作用、舰队加成）时，再加字段，先改本页。

## 物品路径

三方（Pyfa、旧引擎、新引擎）用同一套路径标识物品：

| 路径 | 物品 |
|---|---|
| `ship` | 舰体 |
| `char` | 角色 |
| `mode` | 战术驱逐舰的默认防御模式，EFT 不指定模式时自动装入 |
| `low:0`、`med:2`、`high:1`、`rig:0`、`sub:0` | 该类槽位的第 n 个模块，按 EFT 里的出现顺序，从 0 起 |
| `high:1/charge` | 该模块装填的弹药 |
| `drone:0` | 第 n 组无人机，按 EFT 顺序 |
| `implant:0`、`booster:0` | 植入体、增效剂，按 EFT 顺序 |

## 参考输出 `cases/ref/<source>/<id>.json`

`<source>` 是 `pyfa` 或 `legacy`。

```json
{
  "case": "kb-582-bantam",
  "generator": { "tool": "pyfa", "version": "v2.68.0", "data": "..." },
  "items": {
    "ship": { "263": 1250.0, "265": 300.5 },
    "low:0": { "...": 0.0 }
  },
  "stats": { "ehp.omni": 4321.5 }
}
```

- `items`：每个物品经过全部修饰后的属性值，键是属性 ID 的十进制字符串。
  数值按 JSON double 原样写出，不四舍五入。只写参考实际算出的属性，不补默认值。
- `stats`：派生数值，名称取自下表。参考算不出的统计量不写，不写 null。
- `generator.data`：参考所用静态数据的版本标识（Pyfa 数据版本或 SDE build）。
- `comparisonExclusions`：可选对象，统计量名称对应不比对的原因；被排除的统计量不写入 `stats`。
  总输出遇到未支持组件时必须记录原因，不能拿部分输出充当全量参考。
- `dataMismatch`：可选数组，每条为
  `{ "type": <typeId>, "attribute": <attributeId>, "pyfa": <基础值>, "sde": <基础值> }`。
  对比 Pyfa 与 SDE 3503375 的基础属性，包含质量、容量、体积、半径，尚未应用配装修饰。
  单边未显式写出的属性采用该数据源的属性默认值；连属性定义也不存在时写 null。
  同一类型在案例内去重，包含 EFT 货舱物品；没有差异时省略字段。
- Pyfa 的角色没有独立属性字典，`items.char` 输出空对象；技能效果仍按内置 All 5 角色应用。
- Pyfa 采集先运行 `tools/capture/pyfa/setup.ps1`，再用
  `.tools/pyfa-venv/Scripts/python.exe tools/capture/pyfa/capture.py --all`。
  setup 下载 Pyfa v2.68.0 到 `.tools/Pyfa-2.68.0/`，从 `data/source-lock.json` 下载并校验 SDE，
  将其转换为 Pyfa `db_update` 的输入后重建
  `eve.db`；保持 v2.68.0 代码和数据库后处理不变，不使用其自带的旧版计算数据。
  可用 setup 的 `-Sde` 和 capture 的 `--sde` 指定同一份锁定 zip；默认位于 `.cache/sde/`。
  已有 Pyfa checkout 可分别用 `-Pyfa`/`--pyfa` 指定；采集拒绝其他版本或旧数据数据库。
  全量采集同时重新生成 `handlers.json`；`generator.data` 为 3503375。
  空 EFT 或缺少变异数据的案例失败，不生成参考；eos 原始错误日志保存在
  `.tools/pyfa-venv/capture-eos.log`，保留 Pyfa 对未实现效果使用空处理器的行为。
- 文件由 `tools/capture/` 下的脚本生成，不手改。

## 统计量名称

先只定下面这些；新增统计量时先在这里加一行，写清定义。

| 名称 | 定义 |
|---|---|
| `cpu.used` / `cpu.total` | 已用 / 总 CPU |
| `pg.used` / `pg.total` | 已用 / 总能量栅格 |
| `calibration.used` / `calibration.total` | 已用 / 总校准值 |
| `hp.shield` / `hp.armor` / `hp.hull` | 各层 HP |
| `resist.<layer>.<em\|thermal\|kinetic\|explosive>` | 抗性，0～1 |
| `ehp.omni` | 四种伤害各 25% 时三层 EHP 之和 |
| `ehp.em` / `ehp.thermal` / `ehp.kinetic` / `ehp.explosive` | 100% 指定伤害类型时，按 shield、armor、hull 顺序累加各层最终 HP ÷ 该层对应最终共振；伤害顺序为 EM、thermal、kinetic、explosive。不含维修、回充、伤害应用或运行期效果 |
| `cap.capacity` / `cap.recharge_s` | 电容容量 / 回充时间（秒） |
| `speed.max` | 最大速度（m/s），按当前模块状态 |
| `align_s` | 起跳时间（秒），未取整 |
| `signature` | 信号半径（m） |
| `lock.range` / `lock.scanres` / `lock.max_targets` | 锁定距离 / 扫描分辨率 / 最大锁定数 |
| `sensor.radar` / `sensor.ladar` / `sensor.magnetometric` / `sensor.gravimetric` | 舰体最终雷达 / 光雷达 / 磁力 / 引力传感器强度，分别直接读取 SDE 3503375 的 208 `scanRadarStrength` / 209 `scanLadarStrength` / 210 `scanMagnetometricStrength` / 211 `scanGravimetricStrength`（单位 120，默认 0）。保留全部四通道，不按种族推断，也不取最大值；含技能及当前状态启用的配装修饰，不含 ECM 或运行期应用 |
| `dps.turret` / `volley.turret` | active/overload 的已装填常规能量/射弹/混合炮台输出：各炮最终模块 64 × 弹药 114/116/117/118 之和为该炮齐射 HP；累加各炮齐射为 volley，累加各炮齐射 ÷ 最终模块 51/1000 秒为 DPS。online/offline/未装填为 0。不含装填时间、命中应用、导弹/无人机/铁骑、熵增或 Vorton |
| `dps.missile` / `volley.missile` | active/overload 的已装填常规导弹发射器（含火箭、快速及 XL）输出：弹药最终 114/116/117/118 之和 × 角色最终 212 为单发齐射 HP；累加齐射为 volley，累加各齐射 ÷ 对应发射器最终 51/1000 秒为 DPS。online/offline/未装填为 0。不含装填时间、爆炸速度/半径应用、飞行时间、炸弹、反导或持续伤害弹头。参考已将角色乘数折入弹药通道，不重复相乘 |

| `dps.drone` / `volley.drone` | 仅已放出的常规战斗无人机（含岗哨）：各组可放出数量 × 最终 64 × 最终 114/116/117/118 之和为齐射；各组齐射 ÷ 最终 51/1000 秒为 DPS。不含追踪、飞行、应用或铁骑；非伤害无人机也占用放出数量和带宽 |
| `dps.total` / `volley.total` | 炮台、导弹和无人机三个分量之和，始终存在（无输出时 0）。Pyfa 参考使用 getTotalDps()/getTotalVolley()；装有未支持伤害组件（如智能炸弹、Vorton、熵增、铁骑）时不比对总输出并记录原因 |

电容稳定性、持续坦度这类有多种口径的统计量，等第一批属性比对跑通后再定义，避免口径争论。

传感器四通道参考：Pyfa v2.68.0 逐项调用 `fit.ship.getModifiedItemAttr` 读取上述具名属性；
冻结旧引擎 `53ac75391ce1673a2fb591e676a351d10ef51c26` 的 `EveMetricReadouts.cs` 将
`sensorStrengths.radar/ladar/magnetometric/gravimetric` 分别绑定到 `ship/208/209/210/211`。
#81 的双参考批次仅六例：`turret-rifter-active`、`missile-kestrel-active`、`drone-vexor-bonused`、
`sensor-punisher-radar`、`sensor-kestrel-stacking`、`sensor-kestrel-inactive`。后两例使用相同的两个
ECCM Script 装填 Sensor Booster II，分别 active 与 online，覆盖修饰叠加和未激活对照。
两个采集脚本均可用 `--preserve-stats-from <旧参考目录>` 有界刷新：仍由参考引擎重算全部值，
要求已存在的物品属性和统计量与旧参考精确一致，只增加四个 sensor 统计量；新案例照常完整输出。

单伤害 EHP 参考直接调用参考引擎：Pyfa v2.68.0 的
[`DamagePattern.BUILTINS` / `calculateEhp` / `effectivify`](https://github.com/pyfa-org/Pyfa/blob/075d5c4585b48de6401cb52f74c679c6f994cf19/eos/saveddata/damagePattern.py)
中 -2、-3、-4、-5 分别是 (1,0,0,0)、(0,1,0,0)、(0,0,1,0)、(0,0,0,1)，
顺序为 EM、thermal、kinetic、explosive；设置 `fit.damagePattern` 后读取 `fit.ehp` 三层之和。
冻结旧引擎提交 `53ac75391ce1673a2fb591e676a351d10ef51c26` 的
`src/NEngine.Core/Dogma/ShipMetrics.cs` 中 `ShipMetrics.Analyze` / `Layer` 定义相同的 paper EHP；
采集用 `sde-fit --metrics` 传入具名 `incomingDamage` 单通道权重，读取
`defense.effectiveHitpoints`，保留每个 profile 的原始 CLI 输出。
普通 omni 输出仍单独采集。#64 的有界双参考批次为 `ehp-shield`、`ehp-armor`、`ehp-hull`、
`ehp-resist-stacking`、`turret-rifter-active`、`missile-kestrel-active`；每例都采集四种单伤害 profile。

## 判定表与容差

- `cases/DEVIATIONS.md`：一行一条，`| 机制或属性 | 采用 | 依据 |`。
- `cases/tolerance.json`：`{ "default": 1e-9, "overrides": { "<统计量或属性ID>": { "rel": 1e-6, "why": "..." } } }`。
