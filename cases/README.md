# 案例库格式

#632 command evidence lives in `cases/combat/commands/` (not the legacy scalar-slice case format).
`python tools/capture/combat/cycle_locks.py` imports those EFTs and executes explicit commands using
unchanged frozen `53ac75391ce1673a2fb591e676a351d10ef51c26`; `--validate` recaptures without rewriting.
Raw requests, commands, observations and events are retained in `cases/ref/legacy/combat-raw/`.
`ParallelLockTests` compares completed/pending locks and independent timing anchors against this capture;
the source has eight fitted slots, different target signatures, actual-limit rejection and cancellation/reuse.
`combat-cycle-end` independently observes paid armor delivery after deactivation; ordinary legacy Active
is immediate-stop, not the approved live state oracle. There is no ordinary legacy auto-repeat command,
and public checkpoints require whole decision-seconds. These precise gaps are retained in `referenceGaps`;
the approved #539 desired/actual/repeat model and microsecond stop boundaries are regression/replay checks,
not independent reference claims. Old scalar slices and their captured stop semantics are unchanged.

#634 schema 20 heat command evidence also lives in `cases/combat/commands/`, with generated answers/raw
under `cases/ref/legacy/` and `combat-raw/`. `capture.py --heat-commands` uses unchanged frozen53ac runtime
paid-module-overload-experiment-v7 / experimental-cycle-end-online-recipients-v1, not static projections.
The toggle scenario reuses the retained successful capture. Self/online-inactive neighbour controls use
native ThermalDamageTests identities gun1/gun2 and seeds4065/16503; authored initial0.1 HP is an input,
not a damage constant. The earlier eft-4 identity's45 misses remain preserved negative evidence, not a
burnout success or diagnosed rule failure. Identity changes random-stream keys; no seed search was used.
Three cases compare461/412/1623 numeric observations: live cycle/damage/cost/range, requested/applied
overload, paid shots, rack fractions, durability, thermal sample/probability and postburn command codes.
All pass through unchanged provenance/tolerance checks; old scalar corpus counts and answers stay intact.
The collector alone projects actual outputs, stable shot identities and command codes; it adds no formulas.
Native active is compared to desiredActive (not the paid-cycle cycling flag); an unavailable burnt native
ability retains its admitted range, not a live capability. Kernel snapshots and public/script replay tests
are separate deterministic regressions, not independent reference claims. Module temperature remains
unavailable. Conventional turret sources and high/mid/low recipients are supported; other source adapters,
including #93's owner-decided repair-amount exception to legacy, are bounded by #719 under #535.
Re-export retained raw without execution using `--heat-commands --offline-stage export --work <root>`;
fresh capture/validation is only useful when the input or the experiment has a new discriminating purpose.

#719 schema21 adds only discriminating non-turret source and passive-neighbour experiments.
`capture.py --source-heat` captures live source values, actual hull consumers and paid toggles;
`--source-burnout` uses fixed native gun1/seed4065 identity and authored0.1HP for each source family,
requiring actual burnout and subsequent activate/overload-on/off rejection. No roll is forced or searched.
Raw frames retain native capabilities, anchors, events and misses. Projection reads those observations;
`--offline-stage export --work <root> --case <id> --cli <pinned-cli> --output .` reprojects without native calls.
The two passive controls start at0.35/full resources and burn actual resistance, extender, battery and
recharge neighbours; postburn damage/recharge distinguish absolute-retain/clamp from invented fraction scaling.
The source matrix includes missiles, local/remote shield/armor repair, neut/nos/remote capacitor and six EWAR
families. Injector overload reuses the shared paid-cycle heat lifecycle under #725's bounded
Pyfa/SDE eligibility decision; no injector-specific frozen heat reference is claimed. Ordinary
armor/hull-capacity rack transitions are implemented under the separate #726 decision: armor clamps absolute
remaining HP; ordinary hull preserves absolute damage and destroys on depletion. Retained native armor controls,
stale ordinary-hull output and original negatives are byte-preserved in `cases/diagnostics/726` from bb6bee4a.
The ordinary native hull consumer remains a reference gap; derived8373.75 and authored regressions are not captures
or additional reference/pass credit. The original #727 no-stop local-shield request/reference/raw remain historical
negative evidence under `diagnostics/719/no-stop`, byte-for-byte unchanged. After normal main integration
of #753, `SourceThermalTests` compares that full source control and snapshot restoration in place, with
unchanged provenance/tolerances and no additional corpus/pass/public-replay credit. The paid-stop/recharge
control stays separate. Native missile target HP/timing is retained raw but excluded from
schema21 reference projection because owner #147 supersedes frozen flight/contact; paid source/heat remains applicable.
Repair controls have no amount-penalty competitors: they do not import the known-bad frozen #93 exemption.
Existing schema20 cases, references, miss evidence, thresholds and tolerances are unchanged.

总体设计见 `docs/ARCHITECTURE.md` 第 9 节。本页规定各类文件的格式，采集脚本和 `ne check` 都按这里读写。

#724 binds the five existing warp audits through the shared `CombatProvenance` source/input boundary.
`combat-raw/warp-audit-*.json` retains the original generator/config/request/setup and raw byte hash;
`warp-travel/raw/*.json.gz` losslessly retains original native output bytes (including original line endings).
The collector recovered these from the preserved #635 audits: all five original raw hashes and both DLL
fingerprints matched the existing references. Only provenance hashes were added to those references;
their observations, authority, medium-confidence decision and target-offset projection are unchanged.
The checker verifies all five before comparing the counted local-endpoint case; audits add no pass credit.
`python tools/capture/combat/capture.py --warp-travel --validate` checks retained evidence without writes.
Add `--native --work <new-absolute-directory>` to archive/rebuild frozen53ac and execute the exact retained
requests/setup with the current adapter and pinned SDE; `--legacy-root` / `--data` select their locations.
Every fresh raw output must match the retained full native output, not just selected snapshots/events.
Original fingerprints stay frozen; only path-dependent rebuilt DLL bytes may differ, as for C1 validation.
Existing work directories are rejected. Neither route rewrites answers or infers new warp mechanics.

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
- `skills`：`all5`（全部技能 5 级），或 `{ "default": 5, "levels": { "3328": 0 } }`。
  `levels` 以技能类型 ID 为键覆盖默认等级；默认和显式等级均为 0–5。三方读取同一档案，
  零级不代表省略该技能的每级加成缩放；技能不足仍照常警告和计算。不改变公共 CLI/MCP 输入协议。
- `states`：可选；未写的模块默认 online，能激活的不自动激活。键是物品路径（见下）。
- `droneActive`：可选；`{ "drone:0": 2 }` 指定该 EFT 无人机组中已放出的数量，默认 0。
  数量须在 0 到该组总数之间；超出最终角色放出上限或舰体带宽时报告装配问题，输出按 EFT 组顺序取可放出数量。
- 深渊变异使用 Pyfa EFT 尾块（基础类型、mutaplasmid、完整绝对 roll）；格式见 ARCHITECTURE 第 5 节。
- 货舱数量行保留为 `FitInput.Cargo`（类型、数量、输入顺序和重复项），不创建 Dogma 物品。
  空行分隔的混合数量段是货舱；首个纯无人机/铁骑数量段仍是对应舱，后续同类段或角色段后的数量段是货舱。
  植入体/增效剂带 `xN` 是货物，不带数量才安装。仅有无人机/铁骑的货舱、没有对应舱可区分时，
  使用 `[Cargo]` 标记；EFT 导出显式写此标记，货物不分配专用舱、不计算占用体积。
- 需要 EFT 表达不了的输入（增效剂副作用、舰队加成）时，再加字段，先改本页。

## 战斗案例 `cases/combat/<id>.json`（C1）

Navigation schema 18 (#630) is a two-ship, module-free motion slice. Both `motionEft` fits compile
with All 5; `motionThrust` expresses the frozen runtime's initial coasting velocity as fitted throttle.
`input.navigationCommands` contains `{timeUs,ship,mode,target,range}` with `orbit` or `keepAtRange`,
positive range in metres, and whole-second command times starting at 1s. Observations start at 0s.
The adapter submits real legacy `Navigate` intents (orbit axis +Z, speed fraction 1); it does not
implement guidance. The unchanged frozen runtime samples guidance every 100ms. Stats at each observation
are `<timeUs>/ships/<id>/motion/{x,y,z,vx,vy,vz,speed,range}`, in metres and metres/second.
The four `combat-navigation-*` scenarios cover stationary and transversely moving orbit targets,
out-of-plane correction, and keep-range approach/retreat with target velocity feed-forward.
Each runs for 60s, retaining the full request/setup/command and navigation-event evidence under
`cases/ref/legacy/combat-raw/`; existing provenance hashes and tolerance checks apply unchanged.
Reproduce only this batch by repeating `--case <id>` for the four ids with
`python tools/capture/combat/capture.py --validate`. Earlier captures are not rewritten.
Align-to has **no native reference**: legacy accepts only approach/keep_range/orbit, and SetVelocity
clears guidance rather than steering at preserved speed. Pyfa only supplies a static align-time readout.
The #630 owner ruling is tested separately in `NavigationEvidenceTests`: stationary rotation, transverse
target tracking, passing/turning back, and constant speed. These are rule regressions, not captured
trajectory agreement; neither self-replay, legacy approach nor synthetic SetVelocity is an align-to oracle.

C9 `combat-station-resupply.json` is the sole `c9-station-rules-340-v1` exception approved by the
[user decision #340](https://github.com/TDGOTT-K/NewFitlab/issues/340#issuecomment-6106920619).
It has no oracle file and claims no oracle agreement. `StationCombatCase` compiles the All 5 EFT,
admits cargo capacity38, charge volume161 and docking prevention2354, then drives actual World commands,
inventory and timed service jobs. Case assertions are explicit rule tests for quantities/deadlines and
fitted capacity clipping, not captured or formula-generated answers. Unknown fields/versions and any other
case identity using this exception are rejected. All existing legacy/formula scenarios retain their provenance.
Commands apply one microsecond after submission via existing future-input admission; service completion is
that accepted time plus `serviceDurationUs`. Dock/undock start 10s session timers; undock protection is 30s
or ends on actual movement, successful module activation or a valid target-acquisition request. The boundary
tests also verify compiled2354, failed/duplicate/full requests, snapshot/replay and zero-allocation kernel ticks.
This is not an authorization for a new reference source, other scenarios, reload or ammunition changes.

`schemaVersion: 1`，`id` 与文件名相同，`group` 为场景报告分组；`ruleset` 固定为
`eve-sde-3503375-combat-slice-v1`，`partition: 0` 表示当前单星系分区。
`input` 是 `{ "seed": 17, "ships": [...] }`；`observeAtUs` 为从 0 开始严格递增的整数微秒时间。
舰船稳定外部 `id` 和 `team` 在输入中保留；准入映射为分区内密集实体索引，不用索引作外部身份。
本格式是已编译场景切片，不包含脚本、控制器或 World 身份/归属绑定；这些可经独立宿主投影接入，
不改战斗参数。尚不声明跨分区、动态配装或完整 EVE 战斗支持。

每艘舰包含位置/速度（`{x,y,z}`）、签名半径、锁定距离、受伤乘数、电容容量/回充秒数/初值、
护盾回充秒数、三层防御 `{capacity,hitpoints,resonances}`、已完成的 `lockedTargets` 和 `modules`。
抗性及伤害权重通道具名为 `em,explosive,kinetic,thermal`。模块采用现有 `CombatModuleInput`：
`turret` 的伤害、周期微秒、射程、耗电、追踪、签名分辨率、失准、弹药/装填参数，或
`localRepair` 的维修层、量及周期结束交付标记。不新增或推断机制，未知字段/版本拒绝。
C1 仅静止舰船、预先完成锁定、常规炮台和本地装甲维修，观察在毁灭前结束。

采集：`python tools/capture/combat/capture.py`；重现验证：加 `--validate`（不写既有文件）。
可用 `--legacy-root` / `--data` 指定冻结仓库和 SDE 索引；使用同一 SDE 3503375。
`tools/capture/combat/scenarios.json` 定义 EFT 和初始条件；脚本从固定提交
`53ac75391ce1673a2fb591e676a351d10ef51c26` 构建未修改的旧引擎，调用实际 EFT 导入、
`EveBattleAssembler`、`Simulation`，同时生成场景输入和 `cases/ref/legacy/<id>.json`。
适配器只设置场景已完成锁定和激活状态，不实现公式。每例保留完整 all5 配装请求、设置、
捕获输入、每次观察的数值和完整原始事件流于 `cases/ref/legacy/combat-raw/<id>.json`。
生成器记录提交、SDE 与 DLL 指纹、适配器路径及场景/原始证据的规范 JSON SHA256；
规范形式按对象键排序、紧凑分隔、保持数组顺序。`ne check` 校验证据与场景/参考值一致。
旧引擎 DLL 带构建目录信息，跨目录重建指纹会变；`--validate` 输出新指纹，保留原始指纹，
要求提交/SDE、全部场景、数值和原始证据一致，既有答案不被验证流程重写。

战斗参考沿用 legacy 的 `items: {}` / `stats`；本批不需要公开公式参考，不改变 #134 的来源契约。
`stats` 键为 `<timeUs>/ships/<id>/{shield,armor,hull,capacitor}`、
`<timeUs>/modules/<ship>/<module>/{activations,readyAtUs,ammo,pendingDueUs}`（按模块种类），
以及 `<timeUs>/events/<kind>` 的累计事件数。`schemaVersion: 1` 的事件种类由
`src/NEngine.Host/CombatEventObservations.cs` 的固定列表声明，runner 和冻结采集适配器共享该契约。
仅声明的种类输出（未发生时为 0）；新增 `EveEvent` 成员不会扩展既有观察，扩展必须使用新格式版本。
完整原始事件流仍保留；既有场景、参考及来源哈希无需因集中声明而重采。
每个观测值经现有容差与参考判定逻辑比对；缺失任一观测值不能算通过。
`ne check` 保留总计，同时分别报告 static 和三个 combat 分组；`--case ID` 可单独执行，
`--json` 保留 `verdicts/cases` 并增加 `staticVerdicts/combatGroups`。
单船打靶是单艘开火舰加惰性靶舰；双船对射双向开火；维修对抗为两艘受伤舰同时本地维修和开火。

C2 使用 `schemaVersion: 2`，保留版本 1 的全部观测，增加实际每次炮台事件的
`<eventTimeUs>/shots/<ship>/<module>/<activation>/{chance,sample,hit,wrecking,multiplier,damage}`。
采集直接读取冻结旧引擎 `TurretResolved.turret`，不在采集器中计算公式。
runner 的 chance/sample 使用现有炮台机制，hit/wrecking/damage 来自实际模拟事件，
multiplier 为实际伤害与标称伤害之比；所有值仍经 `JudgeStats` / `JudgeValue` 比对。
版本 2 的观察时间固定为 `[0]`，验证初始几何的首次齐射和防御层结算；
旧引擎公开检查点要求整秒边界，0 秒观察保留高横向速度且不推进后续运动。
非零速度舰的可选 `motionEft` 来自采集设置，以同一 SDE、All 5 编译真实配装，沿用现有运动准入。
不修改准入规则，也不声明后续运动、毁灭或完整战斗支持。
`combat-turret-near`（500 m、零横向速度）、`combat-turret-far`（12693.75 m、1.5 倍失准）、
`combat-turret-transversal`（500 m、200 m/s 横向速度）分别分组。
三例同配装、同种子 839、三门炮台：自然随机样本覆盖 wrecking、普通质量，以及远/高速档 miss；
受伤靶舰让每例的真实伤害穿过护盾、装甲并损伤结构，观察结束时目标仍存活。
`--case ID` 可重复指定，只采集指定场景；新增 C2 时不重写既有 C1 输入、参考或原始证据。
重采所有场景可用 `python tools/capture/combat/capture.py --validate`。

C5 uses `schemaVersion: 5` for one stationary three-hull conventional turret scenario.
`input.commands` contains explicit `{timeUs,ship,module,target}` ActivateAbility intents at integer decision
seconds, in input order. The collector controller submits these through existing frozen-engine APIs;
it supplies no cleanup or numerical results. These inputs are a scripted switch, not autonomous targeting.
The captured alpha/zeta attackers initially lock beta and each other. Beta fires back until hull destruction
at 2.7 seconds: its ability stops and its outgoing/incoming locks disappear. Surviving weapons complete their
paid cycle, fail at 4.05 seconds with TARGET_UNAVAILABLE, and stop; the six 8-second intents switch them to
each other. Collection retains actual CommandAccepted responses and all raw events.
Version 5 preserves base observations and adds ShipDestroyed/LockLost/CommandAccepted/CommandRejected counts,
`ships/<id>/destroyed`, `ships/<id>/locks/<target>` and `modules/<ship>/<module>/active` plus
`modules/<ship>/<module>/target/<target>` (1 only for an active reference, 0 otherwise).
Legacy stopped abilities can retain a historical target string; this is not an active target observation.
Runtime cancels the destroyed hull's queued weapon event, clears its target and locks, and stops passive
recharge at death; surviving weapons retain the captured paid-cycle failure timing. Admission precompiles
target-specific samples and intent events, with no allocation during destruction or switching.
Capture only this case with `python tools/capture/combat/capture.py --case combat-destruction-retarget`;
add `--validate` to reproduce without overwriting references. C1-C4 inputs, references and hashes stay fixed.
This slice requires conventional turrets without automatic reload and excludes motion, repairs, drones,
missiles and other gameplay. Public CLI/MCP and Kernel API contracts are unchanged.

C6 uses `schemaVersion: 6` for `combat-neutralizer`, a stationary Arbitrator/Rifter experiment.
The source fits Medium Energy Neutralizer II and Small Energy Neutralizer II; both start active with
completed locks at 12,500 m. Initial capacitor fractions are 0.08/0.4. The genuine frozen capture observes
112.5 GJ payment, 12-second paid cycles, independent capacitor-failure retries, medium-neut falloff,
small-neut range rejection, recipient resource-limited depletion to zero and analytic recharge afterward.
The unchanged engine's post-payment energy phase and center-distance falloff/cutoff are adopted under
ARCHITECTURE 12.1(3), confidence medium (automatic decision #260); this is a reference experiment.
Each hull carries `neutralizerEft`, and modules bind `fitPath` to a fitted high-slot item. Admission consumes
compiled Dogma 6/73/54/97/2044 for payment/cycle/optimal/amount/falloff, hull 482/55 for capacitor capacity
and recharge, and recipient 2045 for energy resistance. Captured numerical capability fields are evidence;
they cannot override fitted capabilities. Only default effect 6187, group 71 modules are admitted here.
Version 6 retains base event counters and adds `EnergyResolved`. Module observations add `active`,
`retryAtUs` and `energy/{timeUs,requested,applied,sourceBefore,sourceAfter,targetBefore,targetAfter,rangeMultiplier}`
for the last actual resolved outcome (time -1 and zero values before any outcome). Raw events retain every
delivery, activation and failure, including events between observation times. All payments settle before
delivery; deliveries settle serially through capacitor-owner commands in the existing post-activation phase.
Capture with `python tools/capture/combat/capture.py --case combat-neutralizer`; add `--validate` to reproduce
without rewriting answers. C1-C5 cases, references and hashes are preserved. NOS, injection, EWAR, remote
capacitor, motion, destruction and mixed-mechanism scenarios remain outside this slice.

C7 uses `schemaVersion: 9` for `combat-ecm`, one stationary fitted Griffin/Rifter experiment.
The source fits Ladar ECM II; the recipient fits an online Signal Amplifier II and already locks the source.
Capture runs actual unchanged frozen activation/payment and effects: insufficient capacitor at 0 seconds,
paid misses at 20/40 seconds, a success at 60 seconds, continuous successes, and expiry after a 100-second miss.
The 20-second paid cycle consumes 21.75 GJ even when the random attempt fails. The recipient retains its
jammer lock throughout successes (the captured ECM source exception); no other target acquisition is claimed.
The sole unchanged runtime implementation is adopted under ARCHITECTURE 12.1(3), confidence medium (#268).
Each hull carries `ecmEft`; the single ability binds `fitPath` to a fitted medium-slot item. Admission consumes
compiled module 6/73/54/2044/241/239/240/238 and hull 208..211/872/2253/482/55/76, including requested SDE
default receiver roots in the same Dogma program. Captured numbers cannot replace those fitted capabilities.
Version 9 preserves base event counters and adds `EffectAttempted`, `EffectStarted`, `EffectEnded`, `LockLost`.
Ship observations add `destroyed`, completed `locks/<target>`, `ecm/sources` and `ecm/sourceLockAllowed`.
Module observations add `active`, `retryAtUs` and last-attempt `ecm/{timeUs,chance,sample,applied,jamStrength,
sensorStrength,rangeMultiplier,expiresAtUs,active}`; before the first attempt times are -1 and values zero.
Expiry is -1 for failed attempts; successful effect expiry remains visible after it ends. Full raw events
retain every activation and attempt. Collector `onlineOnly` item ids set passive module state through the
existing fitting API; no engine modification or collector-side chance calculation is used.
Capture with `python tools/capture/combat/capture.py --case combat-ecm`; add `--validate` to reproduce without
rewriting answers. Other EWAR, mixed mechanisms, moving hulls, destruction and targeting automation are excluded.

C7 uses `schemaVersion: 10` for `combat-sensor-damp`, one stationary fitted Maulus/Rifter experiment
at 30 km. Each hull carries `dampEft`; one unscripted Remote Sensor Dampener II binds `fitPath`, and
`dampStopAtUs` submits the captured stop intent. Capture selects the frozen engine's existing
`scan-signature-community-v1` targeting policy. Initial payment fails; paid cycles at 10/20 s reduce
the recipient's fitted range and scan resolution and invalidate its completed lock. The 25 s stop restores
attributes without reacquiring that lock. The reference is adopted at medium confidence under
ARCHITECTURE12.1(3), automatic decision #274. Registered fitted attribute programs own live 76/564;
dynamic percentage modifiers use incremental settlement, preserving the recipient's Signal Amplifier II.
Version 10 adds command counters to version 9, live `lockRange`, `scanResolution`, `lockDurationSeconds`,
`lockAllowed`, `dampMultiplier`, and per-channel `damp/{LockRange,ScanResolution}/{sourcePercent,percent,
startedAtUs,expiresAtUs,active}` observations. Effect times are -1 before the first paid activation and
remain visible after stop. `lockAllowed` observes eligibility independently of completed locks.
Capture with `python tools/capture/combat/capture.py --case combat-sensor-damp`; add `--validate` to
reproduce without rewriting answers. Scripts, falloff, immunity/resistance, other EWAR, mixed mechanisms,
motion, destruction and autonomous targeting are outside this experiment.

C3 uses `schemaVersion: 3`, with the #147 user/operator decisions cited in each case's `sources`.
It preserves existing observations and adds missile event counts and launcher `missile/` observations:
position x/y/z, speed, deterministic lifetime sample and selected lifetimeUs, sampled impact signature/speed,
application factor/damage, impacts/expiries/flying totals, and Pyfa rangeLower/rangeHigher/rangeHigherChance.
`missile` module parameters are final fitted maxVelocity, flightSeconds (281/1000), mass, agility,
explosionRadius, explosionVelocity, direct modern reductionFactor and launchRadius (static range only).
Launchers share existing cycle, ammunition, reload, lock and capacitor admission; live missiles use Kernel
entities with one queued one-second flight tick each. Ship motion runs before flight, contact uses target
signature radius, and final-interval contact resolves before expiry. Runtime lifetime has no radius bonus.
Optional `motionThrust` supplies the existing admitted motion control, only with `motionEft` in version 3.

The user explicitly replaced frozen legacy flight references for C3 with cited independent formula cases.
Run `.tools/pyfa-venv/Scripts/python.exe tools/capture/combat/missile_cases.py` after Pyfa setup;
`--sde PATH` / `--pyfa PATH` select the pinned sources and `--validate` reproduces without writing answers.
Inputs, formula references and worksheets are generated into `cases/combat/`, `cases/ref/formula/` and
`cases/ref/formula/missile-raw/`; the generator never calls NEngine or uses legacy synthetic flight.
Fitted torpedo and light missile cases retain actual unchanged Pyfa `Module.missileMaxRangeData` API tuples
and final charge parameters for the same EFT/All 5 fits. Static range uses Pyfa's seven-significant-digit
`floatUnerr` before floor/ceil and its launching-radius bonus; these are separate from runtime lifetime.
Small/large x fast/slow scenarios use real fitted charge parameters, with a constant-speed fitted Rifter
target for fast cases and explicit test signatures. One light missile case expires outside contact range.
Additional labelled synthetic fixtures cover multi-tick acceleration, exact-expiry contact, one-meter-beyond
expiry, and both deterministic fractional-lifetime branches. Formula worksheets use hull-only defense to
avoid timing-dependent passive recharge; existing layer settlement is reused. All cases have separate C3
groups, provenance validation, fixed-tolerance comparison and pinned snapshot/replay hashes in tests.
Version 1/2 scenarios, event observations and genuine legacy captures are preserved byte for byte.

C4 uses `schemaVersion: 4` for one fitted Hobgoblin II on a stationary Tristan, with a fixed Rifter target.
The unchanged frozen engine supplies deploy, pursuit, attack, recall and docking observations; its
`scripted-two-speed-live-carrier-v2` policy is adopted under section 12.1(3), confidence medium (#235).
It is an explicit reference experiment, not server AI certification. `droneEft` compiles the carrier fit
with All 5; `drone` identifies owner/target, fit path and recall time. Admission checks bandwidth against the
fit and reads motion/weapon capabilities from the compiled fit. Supplied motion and docking fields remain
non-authoritative capture evidence for wire compatibility. The admitted C4 lifecycle policy fixes docking
at 100 m and 100 m/s relative to the carrier, matching the captured experiment (#254), not Dogma slots or
universal server rules. All admitted drones launch and engage at time zero, acquire for one second, then recall
at their declared whole-second time. Returning drones occupy bandwidth until docking. Admission sums the
launch roster against fitted group quantities, final fitted hull bandwidth and character count;
only group 100 combat drones apply.
Motion-backed carriers are rejected: docking while the carrier moves needs a separate captured scenario.
Version 4 retains version 1 counters and adds `DroneStateChanged`, plus each drone's status (0 bay, 1 deployed,
2 returning), x position and x velocity at each observation. Attack cycles expose the usual module counters.
Capture/validation use `tools/capture/combat/capture.py --case combat-drone-lifecycle [--validate]` and preserve
the complete actual event stream. No existing scenario or reference is regenerated. Other drone families,
dynamic deployment orders, drone damage/destruction, carrier loss and target switching remain outside this slice.

C6 NOS uses `schemaVersion: 7` for one stationary two-hull fitted transfer scenario, `combat-nos`.
`nosEft` compiles each hull with All 5; each `nos` module binds its distinct `fitPath` to a real group68
default effect6197 module. Final fitted90/73/6/54/2044 provide amount/cycle/payment/optimal/falloff;
hull482/55/2045 provide capacitor capacity/recharge/received multiplier. Admission requires the compiled
1945 NOS override to be zero and2138 to name2045. Missing1945 is compiled from the declared SDE default.
No caller numeric capability overrides are authoritative. Blood Raider override behavior, injection,
mixed mechanisms, motion, EWAR and destruction require separate captured experiments.
The unchanged frozen engine supplies 528 observations and complete requests/setup/events before runtime
implementation (#262, section12.1(3), confidence medium). At12500m, Arbitrator Medium Energy Nosferatu II
transfers30.272270949133723 GJ at0/5s, with cost0 and fitted5s cycles; its Small Energy Nosferatu II stops
at0s outside optimal+3*falloff. From10s, ordinary NOS rejects transfer because source **amount** is no
longer below target amount, despite its lower capacitor fraction. The module still activates and advances
its paid cycle. Delivery conserves capacitor, limits transfer by target amount/source headroom, and both
hulls recharge between deliveries. Version7 retains version6 observation names and adds per-module
`energy/conditionSatisfied` (0 before any delivery or when the captured amount condition rejects, 1 otherwise).
Capture/validation: `python tools/capture/combat/capture.py --case combat-nos [--validate]`.
All earlier scenarios, reference values/hashes, tolerances and performance gates are retained.

C6 injection uses `schemaVersion: 8` for `combat-injection`: one stationary All-5 Rifter with a
Small Capacitor Booster II and Cap Booster 100, three loaded charges, zero reserve and automatic reload off.
`injectionEft` compiles the fit; the single `injection` module binds its `fitPath` to group76/default effect48
and its installed group87 charge. Final charge67 supplies GJ; module73/38/56/1795 and charge161 supply
cycle, magazine size, consumption and reload metadata; hull482/55 supply capacitor capacity and recharge.
Effect48 has no discharge attribute, so activation costs zero GJ. Supplied numerical capability fields
are capture evidence only. The finite loaded count is explicit state; reload and other mechanisms are rejected.
The unchanged frozen assembler/simulation supplies 320 observations before implementation (#265,
section12.1(3), confidence medium). Deliveries at0/12/24s apply100/100/2.7573363984715797 GJ;
the last consumes its charge despite clipped headroom. Recharge is observed between cycles; at36s NO_AMMO
stops the injector and retains its paid-cycle deadline. Version8 retains base/EnergyResolved counters,
cycle/active/retry and last energy observations, omits remote range/condition fields, and adds ammo/reserve/consumed.
Capture/validation: `python tools/capture/combat/capture.py --case combat-injection [--validate]`.
No earlier references, hashes, tolerances or allocation/performance gates change.

C9 uses `schemaVersion: 17` for `combat-ammo-reload`, one stationary fitted Rifter turret and a Rifter target.
`reloadEft` compiles both All-5 fits with pinned SDE3503375; `fitPath` binds the consuming conventional
projectile/hybrid turret and installed charge. Dogma supplies damage/profile, cycle, payment, tracking,
optimal/falloff, magazine capacity, charge volume/identity and reload duration, plus hull capabilities.
Initial loaded and private reserve counts are explicit finite inventory, owned exclusively by the existing
turret table. No World inventory copy or independent Host stock is created. Automatic reload is disabled.
`input.reloadCommands` carries ordered `{timeUs,ship,module,kind,target?}` intents at whole decision seconds;
`kind` is `reload` or `activate`, and only activation has a target. The frozen controller submits actual
`ReloadAbility`/`ActivateAbility` commands; it calculates no answers. The generated reference preserves
494 observations and every raw event: three initial shots exhaust the magazine, 5 s reserves seven charges,
15 s completes loading without activation, 16 s explicitly resumes firing, and the finite stock is exhausted.
Paid-cycle reload, duplicate reload, activation during reload and empty-reserve requests are rejected.
Version17 preserves base counters and adds command/destruction/lock counters, plus per-module `active`,
`chargeTypeId`, `reserve`, `reserved`, `reloadStartedAtUs`, `reloadDueUs`, `consumed`, `capacity`,
`reloadDurationUs` and `lastShotAtUs`. Charge identity comes from the actual frozen runtime fitting graph;
stock/clocks come from AbilityState/ReloadState, consumption from AmmunitionSystem, shot time from events.
Inactive clocks and no-shot time are -1. Runtime snapshots include reservations and pending commands;
earlier table layouts and fixed hashes remain unchanged. Capture or reproduce with
`python tools/capture/combat/capture.py --case combat-ammo-reload [--validate]`.
The sole unchanged runtime reference is adopted at medium confidence under ARCHITECTURE12.1(3), #343.
Same-charge reload only: no charge exchange, shared cargo, station supply, scripts, motion, destruction,
other fitted modules or mixed mechanisms. No Kernel public API or CLI/MCP protocol change is made.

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

增效剂槽位占用只检查 SDE 显式声明：category 20 / group 303、属性 1087 `boosterness` 为整数 1–3。
包括显式声明这些槽位的活动类型，不按名称推断；槽位 4 及以上保持原行为，不在 #100 范围内。
同槽按 `FitInput.Boosters` 顺序保留首个，后续项（包括相同类型）报 Error `BOOSTER_SLOT_OCCUPIED`，
在创建实例和修饰边前排除。路径仍为原输入位置，实例索引保持密集；植入体占用独立计算。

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
- Pyfa 的角色没有独立属性字典，`items.char` 输出空对象；`all5` 用内置 All 5 角色，
  显式档案用独立 `Character` 和原生 `getSkill(...).setLevel(..., ignoreRestrict=True)`，
  不改写内置角色或上游效果，不因先修要求连带改写其他技能等级。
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

#310 技能档案对照由 `tools/capture/zero_skill_cases.py --capture` 生成；加 `--validate`
只重采到临时目录并与已提交输入和双参考比对，不重写答案。可用 `--pyfa` / `--db` / `--sde`
指定锁定环境。十例涵盖 Ishkur 和普通 Rifter 的 0/1/2/5 级，以及默认 0 的显式 0/5 覆盖；
Pyfa 原样源码归档及解压树均经校验，legacy CLI 从冻结提交重新构建，原始 CLI 输出保留在
采集器打印的 `artifacts/s2-legacy-*` 目录。既有 All5 输入和参考不重采。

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
| `cap.recharge_peak_gj_s` | 电容自然回充峰值 GJ/s：最终舰体 482 `capacitorCapacity`（GJ）× 2.5 ÷（最终 55 `rechargeRate`（ms）/1000）。峰值位于容量的 25%；含技能和当前状态启用的容量/回充修饰，不减激活模块耗电，不含注电、电容稳定性、持续坦度或运行期回充 |
| `shield.recharge_peak_hp_s` | 被动护盾峰值回充 HP/s：最终舰体 263 `shieldCapacity`（HP）× 2.5 ÷（最终 479 `shieldRechargeRate`（毫秒）/1000）。峰值在护盾比例 25%，含技能、舰体及当前状态启用的容量与回充时间修饰；不含当前护盾比例的瞬时回充、抗性换算、持续坦度或主动护盾回充器维修量 |
| `speed.max` | 最大速度（m/s），按当前模块状态 |
| `lock.time_40m_s` / `lock.time_400m_s` | 固定 40 m / 400 m 签名目标的未取整锁定时间（秒）；公式、共同范围及排除项见下文 |
| `warp.speed_au_s` | 标称最大跃迁速度（AU/s）：最终舰体 1281 `baseWarpSpeed`（单位 144，AU/s）× 最终 600 `warpSpeedMultiplier`（单位 104，无量纲乘数）。含技能、舰体及配装的跃迁速度修饰，与亚光速 `speed.max`、起跳时间 `align_s` 分开；不含加速/减速、航行时间、跃迁准入、拦截泡或运行期状态 |
| `align_s` | 起跳时间（秒），未取整 |
| `signature` | 信号半径（m） |
| `lock.range` / `lock.scanres` / `lock.max_targets` | 锁定距离 / 扫描分辨率 / 最大锁定数 |
| `sensor.radar` / `sensor.ladar` / `sensor.magnetometric` / `sensor.gravimetric` | 舰体最终雷达 / 光雷达 / 磁力 / 引力传感器强度，分别直接读取 SDE 3503375 的 208 `scanRadarStrength` / 209 `scanLadarStrength` / 210 `scanMagnetometricStrength` / 211 `scanGravimetricStrength`（单位 120，默认 0）。保留全部四通道，不按种族推断，也不取最大值；含技能及当前状态启用的配装修饰，不含 ECM 或运行期应用 |
| `dps.turret` / `volley.turret` | active/overload 的已装填常规能量/射弹/混合炮台输出：各炮最终模块 64 × 弹药 114/116/117/118 之和为该炮齐射 HP；累加各炮齐射为 volley，累加各炮齐射 ÷ 最终模块 51/1000 秒为 DPS。online/offline/未装填为 0。不含装填时间、命中应用、导弹/无人机/铁骑、熵增或 Vorton |
| `dps.missile` / `volley.missile` | active/overload 的已装填常规导弹发射器（含火箭、快速及 XL）输出：弹药最终 114/116/117/118 之和 × 角色最终 212 为单发齐射 HP；累加齐射为 volley，累加各齐射 ÷ 对应发射器最终 51/1000 秒为 DPS。online/offline/未装填为 0。不含装填时间、爆炸速度/半径应用、飞行时间、炸弹、反导或持续伤害弹头。参考已将角色乘数折入弹药通道，不重复相乘 |

| `dps.drone` / `volley.drone` | 仅已放出的常规战斗无人机（含岗哨）：各组可放出数量 × 最终 64 × 最终 114/116/117/118 之和为齐射；各组齐射 ÷ 最终 51/1000 秒为 DPS。不含追踪、飞行、应用或铁骑；非伤害无人机也占用放出数量和带宽 |
| `drone.bay_m3` | 最终舰体 283 `droneCapacity`：常规无人机舱总容量（m³），含当前状态启用的配装修饰；不是已占用体积、无人机数量或铁骑舱容量。无无人机舱为 0，与无人机是否放出无关 |
| `drone.bandwidth_total_mbit_s` | 最终舰体 1271 `droneBandwidth`：常规无人机总带宽容量（Mbit/s），含当前状态启用的配装修饰；不是请求或已接受放出无人机的带宽用量、最大放出数量或铁骑容量。无带宽为 0，与无人机是否放出无关 |
| `drone.active_limit` / `drone.active_requested` / `drone.active_remaining` | 角色最终属性 352 给出的放出上限、请求放出的总数、按配装顺序实际分配后剩余的名额。有带宽或已装入常规无人机组时显示这三项及下列两项。辅助无人机参与分配，收回的无人机、被拒组和铁骑不参与。 |
| `drone.bandwidth_requested_mbit_s` / `drone.bandwidth_remaining_mbit_s` | 各组请求放出数乘以该组最终属性 1272 后求和、实际分配后剩余的带宽（Mbit/s）。请求量保留超限部分；余量只扣除实际获分配的无人机用量。 |
| `drone.control_range_m` | 角色最终属性 458 `droneControlDistance`（米），对照 Pyfa `extraAttributes['droneControlRange']`。舰船和建筑均可显示，包括没有无人机舱的舰船。来源缺失或出错时省略。只表示潜在控制距离，不表示可放出或指挥无人机。 |
| `cargo.capacity_m3` | 最终舰体 38 `capacity`：普通货舱总容量（m³），含技能、舰体与当前状态启用的扩容装备和改装件修饰；不是占用量或剩余空间。仅舰船（category 6），不含无人机舱、专用舱、舰队机库、舰船维护舱或建筑存储；不表示库存准入或操作支持 |
| `hold.<kind>_m3` | 专用舱最终总容量（m³），仅舰船基础属性显式为正时输出；无该舱则无键。种类及属性见下表 |
| `dps.total` / `volley.total` | 炮台、导弹和无人机三个分量之和，始终存在（无输出时 0）。Pyfa 参考使用 getTotalDps()/getTotalVolley()；装有未支持伤害组件（如智能炸弹、Vorton、熵增、铁骑）时不比对总输出并记录原因 |
| `repair.armor_hp_s` / `repair.shield_hp_s` | 常规非旗舰本地装甲维修器 / 护盾回充增量器的初始周期输出 HP/s：逐模块累加最终 84 `armorDamageAmount` / 68 `shieldBonus` ÷ 最终 73 `duration`/1000 秒。只有 active/overload 贡献输出，online/offline 为 0；未指定状态仍默认 online。两项始终存在，无受支持输出时为 0 |

电容稳定性、持续坦度这类有多种口径的统计量，等第一批属性比对跑通后再定义，避免口径争论。

跃迁速度参考直接读取 Pyfa v2.68.0（`075d5c4585b48de6401cb52f74c679c6f994cf19`）
`eos/saveddata/fit.py` 的 `Fit.warpSpeed`，其属性读取最终 `baseWarpSpeed` 与 `warpSpeedMultiplier`。
冻结旧引擎 `53ac75391ce1673a2fb591e676a351d10ef51c26` 没有 `sde-fit` 跃迁速度 metric readout；
其 `EveWarpTravel.Compile` 明确读取最终 `ship/1281`（单位 144）、`ship/600`（单位 104），
将乘积输出为 `WarpTravelInput.MaximumWarpAuPerSecond`。采集调用原有 CLI
`sde-warp-time --distance-au 10`，只读取 `parameters.maximumWarpAuPerSecond`，保留原始输出；
不读取短跃迁可变的 `timing.peakMetersPerSecond` 或航行时间，不在采集脚本里推算乘积。
10 AU 仅满足上游命令必填距离，不参与标称最大速度定义，也不表示本引擎支持航行模型。
两采集脚本用 `--warp-speed` 显式开启此有界采集；旧引擎 API 要求完整、有效且不带增效剂的固定配装。
SDE 3503375 的 1281 默认 0、`stackable=true`，600 默认 3、`stackable=false`；
六例舰体均显式声明这两个属性，无需默认值或 Pyfa 的缺值回退。
此统计量仅用于 SDE 舰船（category 6）；结构没有标称跃迁速度，不输出此项。
跃迁速度改装件和 WS-615 均由效果 856 `warpSkillSpeed` 将 624 百分比修饰施加到 600；
重复改装件依现有叠加规则惩罚，植入体不受惩罚，不更改叠加机制。
#94 只新增六个完整双参考输入：`warp-rifter-online` / `warp-rifter-active`（同一加力燃烧器的
默认 online / 显式 active 对照）、`warp-raven`（不同舰体速度）、`warp-prowler-skills`
（Transport Ships V 与舰体角色加成）、`warp-rig`（单 T2 改装件）、`warp-stacking-implant`
（三个 T1 改装件与 WS-615）。旧输入及全部既有参考字段保持不变，不做无关重采集。

无人机容量参考：SDE 3503375 的 283 `droneCapacity` 单位为 9 `Volume`（m³），
1271 `droneBandwidth` 单位为 128 `Drone bandwidth`（Mbit/s）；两者默认 0、`stackable=true`。
Pyfa v2.68.0 的 `fit.ship.getModifiedItemAttr("droneCapacity"/"droneBandwidth")` 读取最终舰体总容量；
`eos/saveddata/fit.py` 的 `getStoreLimitForDrone` / `getReleaseLimitForDrone` 也使用这些属性，
但采集不取其取整后的数量上限，也不读取 `droneBayUsed` / `droneBandwidthUsed`。
冻结旧引擎 `53ac75391ce1673a2fb591e676a351d10ef51c26` 的 `EveFitting.cs` 将
最终 `ship/283`、`ship/1271` 投影为资源容量；`EveMetricReadouts.cs` 的实际读数
`resources.droneBay.capacity`（`m3`）和 `resources.droneBandwidth.capacity`（`Mbit/s`）
均标注 `fitted_capacity_attribute`，采集直接读取这两项，不从放出结果推算容量。
#95 仅新增六个完整双参考输入：`drone-capacity-kestrel`（0/0）、`drone-capacity-tristan`（40/25）、
`drone-capacity-dominix`（375/125）、`drone-capacity-inactive` / `drone-capacity-active`
（同一 Vexor、五架 Hobgoblin II，默认收回 / 显式放出；总容量均 125/75），
`drone-capacity-modified`（Vexor + 默认 online 的 Warp Core Stabilizer I；125/37.5）。
修饰来自已发布类型 10998 的 SDE 效果 8123 `droneBandWidthPenaltyOnline`，
以属性 3124 对最终舰体 1271 作百分比修饰；283 不变。SDE 还包含进攻子系统的容量加法效果
3797 / 3799；本批采用常规模块的单一带宽修饰，不涉及叠加争议、准入、放出或伤害行为。
既有输入、参考字段与数值不重生成，未指定模块状态仍默认 online，无人机仍默认收回。
合入 #94 后，仅此六例双参考用 `--warp-speed` 重新采集以加入 `warp.speed_au_s`；
与原 #95 参考逐字段精确比对，物品属性、生成器信息与全部既有统计量保持不变。

普通货舱参考：SDE 3503375 的 38 `capacity` 单位为 9 `Volume`（m³），默认 0、`stackable=true`。
舰体基础容量来自 `types.jsonl` 的 `capacity`，由数据导入器并入属性 38；读取最终舰体属性而非基础值。
Pyfa v2.68.0（`075d5c4585b48de6401cb52f74c679c6f994cf19`）实际总容量 API 为
`fit.ship.getModifiedItemAttr("capacity")`，`gui/builtinStatsViews/resourcesViewFull.py` 的
`TotalCargoBay` 同样读取此项，不使用 `Fit.cargoBayUsed` 或剩余空间。
冻结旧引擎 `53ac75391ce1673a2fb591e676a351d10ef51c26` 的 `EveStaticInventory.Project`
读取最终 `ship/38` 并检查单位 9；`EveFitting.cs` 将 `inventory.Capacity.Value` 投影为 cargo 资源容量，
`EveMetricReadouts.cs` 提供 `resources.cargo.capacity`（`m3`，`fitted_capacity_attribute`）。
两采集脚本用 `--cargo-capacity` 显式开启；旧引擎提交空 `inventory` 请求使该真实读数可用，
直接采集其总容量，保留原始 CLI 输出，不从占用量、剩余量或修饰公式推算。
#102 仅新增六个完整双参考输入：`cargo-rifter-online` / `cargo-rifter-active`（同一加力燃烧器
默认 online / 显式 active 对照）、`cargo-raven`（不同舰体及独立无人机舱）、`cargo-expander`
（单 T2 扩容）、`cargo-rig`（单 T1 改装件）、`cargo-stacking`（两个扩容与三个改装件）。
扩容效果 59 `cargoCapacityMultiply` 和改装件效果 836 `skillFreightBonus` 分别用属性 149 乘数和
614 百分比修饰最终 38；重复修饰按现有规则不惩罚，不改变模块、叠加、库存准入或运行期行为。
旧输入、既有参考字段与数值均不重生成，所有现有统计量保留，未指定模块状态仍默认 online。

专用舱使用 SDE 3503375 的以下 25 个属性，全部单位为 9 `Volume`（m³）。
`kind` 是 `hold.<kind>_m3` 的固定名称；1556 已是合并后的通用采矿舱，不输出旧名 ore。
仅检查舰体显式基础值是否为正，容量取最终属性，包含上游定义的技能、舰体和已启用配装修饰。

| kind | 属性 ID / SDE 名称 |
|---|---|
| `ship_maintenance_bay` | 908 `shipMaintenanceBayCapacity` |
| `fleet_hangar` | 912 `fleetHangarCapacity` |
| `fuel_bay` | 1549 `specialFuelBayCapacity` |
| `general_mining` | 1556 `generalMiningHoldCapacity` |
| `gas` | 1557 `specialGasHoldCapacity` |
| `mineral` | 1558 `specialMineralHoldCapacity` |
| `salvage` | 1559 `specialSalvageHoldCapacity` |
| `ship` | 1560 `specialShipHoldCapacity` |
| `small_ship` | 1561 `specialSmallShipHoldCapacity` |
| `medium_ship` | 1562 `specialMediumShipHoldCapacity` |
| `large_ship` | 1563 `specialLargeShipHoldCapacity` |
| `industrial_ship` | 1564 `specialIndustrialShipHoldCapacity` |
| `ammo` | 1573 `specialAmmoHoldCapacity` |
| `command_center` | 1646 `specialCommandCenterHoldCapacity` |
| `planetary_commodities` | 1653 `specialPlanetaryCommoditiesHoldCapacity` |
| `material_bay` | 1770 `specialMaterialBayCapacity` |
| `quafe` | 1804 `specialQuafeHoldCapacity` |
| `corpse` | 2467 `specialCorpseHoldCapacity` |
| `booster` | 2657 `specialBoosterHoldCapacity` |
| `subsystem` | 2675 `specialSubsystemHoldCapacity` |
| `ice` | 3136 `specialIceHoldCapacity` |
| `asteroid` | 3227 `specialAsteroidHoldCapacity` |
| `mobile_depot` | 5325 `specialMobileDepotHoldCapacity` |
| `colony_resources` | 5646 `specialColonyResourcesHoldCapacity` |
| `expedition` | 5944 `specialExpeditionHoldCapacity` |

两采集脚本用 `--holds` 显式开启；共享助手校验固定 SDE 的属性名称与单位。
Pyfa v2.68.0 直接调用 `fit.ship.getModifiedItemAttr(name)`；冻结旧引擎
`53ac75391ce1673a2fb591e676a351d10ef51c26` 的 `sde-fit` 经 `DogmaGraph.EvaluateAll`
输出声明属性的最终 `ship/<id>` trace，采集其 `value` 并校验 `unitId`。
这些是真实总容量读数，不是已占用或剩余空间，不在采集器中实现加成公式。
#321 仅新增八个完整双参考：`hold-retriever-skills` / `hold-retriever-skills-iii`
（Mining Barge V / III）、`hold-kryos`（矿物与冰）、`hold-hoarder`（气体与弹药）、
`hold-epithal`（行星产物与指挥中心）、`hold-impel`（含 Transport Ships 技能的舰队机库）、
`hold-rorqual`（通用采矿、燃料、舰队机库和舰船维护舱）、`hold-rifter-control`（无专用舱）。
完整 SDE 中修饰上述容量的效果没有已发布模块/改装件来源；Rifter 的默认 online 普通货舱改装件
仅用于无专用舱对照，不据此推断专用舱加成。新参考同时开启
`--cargo-capacity --warp-speed --lock-times`，保留普通货舱、无人机舱及全部现有统计量。

电容峰值参考直接读取 Pyfa v2.68.0 `Fit.calculateCapRecharge()` 的默认峰值输出；
`eos/saveddata/fit.py` 的 `Fit.PEAK_RECHARGE=0.25`，公式为
`10 / recharge_seconds × sqrt(fraction) × (1 - sqrt(fraction)) × capacity`。
不用包含额外注电的 `capRecharge` 或扣耗电的 `capDelta`。
冻结旧引擎 `53ac75391ce1673a2fb591e676a351d10ef51c26` 的 `RechargeMath.Describe`
在 0.25 容量比例读取 `Rate`，`EveDefenseRechargeReadouts` 将该值绑定为
`capacitorRecharge.peakRecharge`（`gj/s`），来源为 `ship/482` 和 `ship/55`。
两参考使用 SDE 3503375：482 单位 114（Giga Joule），55 单位 101（Milliseconds）；
两属性均 `stackable=true`，重复容量/回充修饰不受叠加惩罚。
#91 仅新增六个完整双参考输入：`cap-peak-skills`、`cap-peak-capacity`、`cap-peak-recharge`、
`cap-peak-stacking`、`cap-peak-online`、`cap-peak-active`。全部使用 All 5，覆盖容量电池、
回充模块/改装件、多模块叠加（按 SDE 叠加规则），以及同配装维修器 online/active 的耗电对照。
默认模块状态仍为 online；旧输入及已有参考数值不重生成，电容峰值与护盾被动回充分别输出。

被动护盾峰值参考：SDE 3503375 的 263 单位为 113 `Hitpoints`，479 单位为 101 `Milliseconds`。
Pyfa v2.68.0（`075d5c4585b48de6401cb52f74c679c6f994cf19`）`eos/saveddata/fit.py` 的
`calculateShieldRecharge(percent=PEAK_RECHARGE)` 默认 `PEAK_RECHARGE=0.25`，直接用最终容量与毫秒转秒的
回充时间计算 `10/T * sqrt(percent) * (1-sqrt(percent)) * C`；采集直接调用此 API。
冻结旧引擎 `53ac75391ce1673a2fb591e676a351d10ef51c26` 的 `ShipMetrics.Analyze` 将
`ship/263`、`ship/479 / 1000` 传入 `RechargeMath.Describe`，其 `PeakRecharge` 取比例 0.25 的速率。
采集直接读取 `EveDefenseRechargeReadouts.cs` 的 `shieldRecharge.peakRecharge`（`hp/s`，
`recharge_peak_at_quarter_fraction`），不读取 `instantaneousRecharge` 或维修输出。
#89 的双参考批次仅六例：`shield-peak-rifter`、`shield-peak-drake`（all5 裸船技能/舰体对照）、
`shield-peak-capacity`（扩展器与容量改装件）、`shield-peak-recharge`（回充模块与改装件）、
`shield-peak-stacking`（重复容量与回充修饰；263、479 的 SDE `stackable=true`，无叠加惩罚）、
`shield-peak-booster`（主动回充器对照，被动峰值与裸 Drake 相同，主动维修单独输出）。
此批次只新增完整参考，不刷新任何既有参考文件。

本地维修切片采用 SDE 3503375 的默认效果 27 `armorRepair`（组 62）与
4 `shieldBoosting`（组 40），模块须显式声明维修量与周期属性，并直接要求
3393 `Repair Systems` / 3416 `Shield Operation` 技能。只统计此边界内的常规模块，
含技能、舰体、改装件、增量放大器及过载对最终量和周期的修饰；不含 ancillary/装填型维修器
（效果 5275/4936）、远程维修、结构维修、被动护盾再生、旗舰维修与特殊机制、未绑定的深渊类型，
也不计算有效抗性坦度、电容可持续性、实际交付、周期开始/结束时点或装填时间。
旗舰要求 21803 `Capital Repair Systems` / 21802 `Capital Shield Operation`，不满足本切片直接技能边界。
这些数值是常规本地维修分量，不表示含排除组件的全量坦度。

维修参考读取实际上游输出：Pyfa v2.68.0 `eos/effects.py` 的 `Effect27.handler` /
`Effect4.handler` 在 late active pass 将最终量 ÷ 最终秒数累加进
`fit.extraAttributes["armorRepair"/"shieldRepair"]`；不使用含被动回充/投射的 `fit.tank`
或 `sustainableTank`。常规模块无装填周期，采集仍沿用排除 reload 的初始周期设置；
存在受排除的激活本地组件时，不将 Pyfa 的全量读数冒充常规分量，记录 `comparisonExclusions`。
冻结旧引擎 `53ac75391ce1673a2fb591e676a351d10ef51c26` 的
`EveRepairs.Project` / `EveRepairParameterReadouts.Add` 提供每模块
`repairs/<id>/activeHpPerSecond`，采集按同一 SDE 边界累加其实际读数。
#86 仅新增六个完整双参考输入：`repair-armor-active`、`repair-armor-overload`、
`repair-shield-active`、`repair-shield-overload`、`repair-inactive`、`repair-control`。
它们覆盖双模块求和、All 5 技能、舰体维修加成、维修量/周期改装件、护盾增量放大器、
双层过载、默认 online / 显式 offline，以及激活远程/结构维修和被动护盾的零输出对照。
既有输入与参考字段不重生成或改写。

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

C7 schema 14 `combat-target-painter` captures one stationary fitted Rifter pair at 5 km.
All 5 `painterEft` fits bind one Target Painter II through `fitPath`; the recipient has an online
Small Shield Extender II, giving a fitted signature of 37 m. Initial payment fails; paid five-second
cycles consume 9 GJ and apply +37.5%, producing a live 50.875 m signature. Explicit `stopAtUs` at
21 seconds restores the fitted signature and cancels refresh/expiry timers. The unchanged frozen
runtime is adopted at medium confidence under ARCHITECTURE 12.1(3), automatic decision #293.
Compiled Dogma supplies source 554/6/73/54 and hull 552/482/55/76; receiver 872/2114 excludes
immunity/resistance. A registered dynamic percentage modifier owns live hull 552 via incremental settlement.
The schema preserves earlier counters and uses effect and command counters. Module `painter/` observations
include sourcePercent/cycleUs/capacitorCost/range, last percent/startedAtUs/expiresAtUs and active.
Ship `painter/` observes fittedSignature and live signature/nativeSignature through actual frozen APIs.
Times are -1 before a paid activation; historical effect fields remain after stop. All answers and raw
events are generated by `python tools/capture/combat/capture.py --case combat-target-painter`;
`--validate` reproduces without rewriting answers. Falloff, resistance, motion, destruction, other EWAR,
mixed mechanisms and targeting acquisition are outside this experiment. Earlier hashes/tolerances stay fixed.

C7 schema 13 `combat-stasis-web` captures one stationary fitted Rifter pair at 5 km.
All 5 `webEft` fits bind one Stasis Webifier II through `fitPath`; the recipient has an online
Overdrive Injector System II. Initial payment fails, paid 5-second cycles consume 4.5 GJ and apply
-60% to the recipient's native speed, and the explicit 21-second `stopAtUs` intent restores speed.
The unchanged frozen runtime is the reference at medium confidence under ARCHITECTURE 12.1(3), #287.
Compiled Dogma supplies source 20/6/73/54 and hull 37/482/55/76/552; receiver 872/2115 excludes
immunity/resistance. A registered dynamic percentage modifier owns live hull 37 with incremental settlement.
The schema preserves base counters and adds effect and command counters. Module `web/` observations
include sourcePercent/cycleUs/capacitorCost/range, last percent/startedAtUs/expiresAtUs, and active.
Ship `web/` observes fittedMaxSpeed and live maxSpeed/nativeMaxSpeed through actual frozen APIs.
Times are -1 before a paid activation; historical effect fields remain after stop.
Capture with `python tools/capture/combat/capture.py --case combat-stasis-web`; `--validate` reproduces
without writing answers. This experiment needs no motion; other EWAR, falloff, grapplers, scripts,
resistance, destruction and mixed mechanisms are excluded. Earlier answers, hashes and tolerances stay fixed.

Effect 6422 fitted-source controls (#184): `tools/capture/sensor_damp_actions.py --capture`
uses the unchanged Pyfa v2.68.0 and frozen legacy collectors for nine online/active pairs:
all six published ship modules on Rifter, range-scripted T2 on Maulus, scan-scripted T2 on Celestis,
and unscripted T2 on Lachesis. Pass `--sde`, `--pyfa` and `--db` with the pinned local paths;
omit `--capture` to verify retained receipts and repeat actual Pyfa dispatch without rewriting answers.
`cases/ref/{pyfa,legacy}/sensor-damp-source/` retains actual handler calls, admitted legacy requests,
source projections and attribute traces; its audit records all 12 official bearers, full effect metadata,
independent source modifiers, absence of applicable official mutation mappings and pinned handler sources.
Auto-decision #184 / 6072302729 classifies only static fitted-source coverage. The three published
Starbase batteries remain unsupported by both unchanged fitting APIs; no battery fitted values or paired
controls are claimed. Script/skill/hull bonuses are independent effects, and recipient sensor reduction
remains separate runtime behavior. Existing references and comparison rules are preserved.

固定签名锁定时间：`lock.time_40m_s` / `lock.time_400m_s` 是对假想目标恰好 40 m / 400 m
签名半径的未取整持续时间（秒），公式 `40000 / scan / asinh(radius)^2`。
`scan` 读取最终舰体 564 `scanResolution` 的原生毫米值；目标签名用米，不能把扫描分辨率换算成米。
本引擎使用 `DetMath.Log(r + DetMath.Sqrt(r*r + 1))` 计算这两个固定正半径的 asinh。
仅对舰船（category 6）且最终 `0 < scan <= 1e9` mm、两个未取整时长均在 `[0.001, 1800]` s
的共同范围内输出整对字段。其余只省略这两个新键，保留所有既有统计量；不回退到 scanSpeed、不夹紧。
这不是目标舰种推断；不含距离、射程、服务器 tick 取整、获取调度、传感器强度、目标数量、
锁定恢复、隐形后延迟或运行期目标状态。

Pyfa v2.68.0（`075d5c4585b48de6401cb52f74c679c6f994cf19`）实际 API 是
`eos/saveddata/fit.py` 的 `Fit.calculateLockTime(radius)`，调用 `eos/calc.py.calculateLockTime`。
正扫描分辨率路径在 1800 s 夹紧；无扫描分辨率时采用 scanSpeed 回退，均不扩展本切片范围。
冻结旧引擎 `53ac75391ce1673a2fb591e676a351d10ef51c26` 的实际公开 API
`TargetLocking.Duration(scan, signature, multiplier=1)` 无夹紧，接受 `[0.001, 3600]` s。
共同边界由 #110 的批准决定限定，不选择两参考在边界外的不同语义。
旧引擎先读取 `EveMetricReadouts` 的最终 `scanResolution`（`ship/564`，`native_unit_102`），
再由 `tools/capture/legacy-lock-times` 反射调用未修改的冻结 `NEngine.Core.dll`，保留 API 原始输出。
采集器不重写持续时间公式；Pyfa 仅用原始 40 m 上界的扫描分辨率不等式选域，答案仍取实际 API。
SDE 3503375 的 564 单位为 102 `Millimeters`，默认 0、`stackable=false`；重复增效沿用既有叠加规则。
两脚本用 `--lock-times` 显式开启；本批同时开启 `--warp-speed --cargo-capacity` 采集全部既有数值。
#110 仅新增六个完整双参考：`lock-rifter-skills`、`lock-raven-skills`（快慢舰体与 All 5），
`lock-booster-online` / `lock-booster-active`（同一 Scan Resolution Script、默认 online / 显式 active），
`lock-stacking`（两个 active 脚本增效器）、`lock-amplifier`（online Signal Amplifier II）。
不刷新任何既有输入或参考；默认状态、既有锁定统计量、运行期锁定模块均不变。

Schema 11 的 `combat-tracking-disruption` 是单个静止、无脚本 Tracking Disruptor II 来源与
未激活炮台接收者的 C7 实验。双方 `disruptionEft` 用 All 5 编译，模块 `fitPath` 绑定真实槽位；
来源强度、耗电、周期、射程和接收炮台 tracking/optimal/falloff 来自编译 Dogma。
接收者必须在最佳射程内，且无免疫/抗性；不接受运动、其他 EWAR、主动炮台或混合机制。
`stopAtUs` 是采集控制器显式 `DeactivateAbility` 意图的输入投影，准入为一个停用事件；
运行期取消后续激活及到期计时器，恢复三项炮台属性。观测保留历史 effect 百分比/到期时间，
同时报告当前 activeChannels 和实际炮台属性。参考与 raw evidence 仅由冻结采集器生成。

Schema 12 的 `combat-warp-disruption` 是单个静止 Warp Disruptor II 与无装备 Rifter 接收者。
双方 `warpEft` 用 All 5 编译，来源 `fitPath` 绑定真实槽位。effect 39 的拟合强度（105）、
耗电（6）、周期（73）与射程（54）均来自编译 Dogma；接收者在射程内且无免疫/初始扰断。
`stopAtUs` 是显式 `DeactivateAbility` 输入，取消激活/到期计时器并移除对 104 的加法修饰。
观测来自实际接收者 `warp/status` 和来源 effect 状态，保留历史强度/到期时间。
仅支持采集的单来源、静止、普通 disruptor；不接受 scrambler、稳定器、混合机制或实际跃迁。
参考与 raw evidence 仅由 unchanged 冻结采集器生成。

Schema 16 的 `combat-remote-capacitor` 是静止友军 Rifter 后勤场景。所有舰船的
`remoteCapacitorEft` 用锁定 SDE3503375 和 All 5 编译，来源 `fitPath` 绑定真实高槽。
group67/default6184 的 amount90、cycle73、cost6、range54 槽位在共享舰体 AttributeState 中读取。
捕获仅覆盖常规零失准、允许且未修饰的接收者；不接受运动、混合机制、弹药或其他后勤模块。
捕获覆盖已锁定来源、未锁定来源的无支付重试，以及锁定距离内但传输射程外的来源停止。
每次激活先支付，随后即时传输；接收者满容量时仍支付，交付限制为剩余容量。
观测包括容量/锁定、来源拟合参数/距离、循环/重试以及实际 EnergyResolved 前后电量。
参考及完整事件证据仅由 unchanged 冻结旧引擎采集器生成；schema16 不扩展公共 CLI/MCP 协议。

#613 按 #549 用户裁决扩展有界交付，不重采或改写以上参考：远程护盾6186、装甲6188和电容6184
在实际交付时读取接收舰共享已结算程序的2116，先乘倍率再由原 HP/电容所有者裁剪；原支付、
开始/结束时序、重试及本地维修不变。接收舰854必须为0，2116不是禁止激活的标志。
`RepairFit` / `RemoteCapacitorFit` 可携带仅接收援助的固定 active6063程序（已发布Entosis模块）；
资本舰x0.00001、非资本舰x1由Dogma提供，后续属性变化也经同一程序读取，不冻结初始常数。
这是 owner-rule 回归而不是新参考源；远程结构维修模块和维修无人机仍无准入/runtime支持。
不模拟Entosis动作、预热、捕获、燃料/支付、周期或运动/跃迁/隐形/停靠限制；live scenario
对6063激活保持明确的UNSUPPORTED_MECHANISM诊断，不把接收端交付支持冒充完整Entosis战斗支持。

Schema 19 的五个 `combat-drone-runtime-*` 案例由
`python tools/capture/combat/capture.py --drone-commands` 实际调用 unchanged 冻结运行期生成；
另加 `--validate` 可重新采集并核对，不覆盖已有答案。输入全体成员最初在舱，
`droneGroups` 绑定拟合路径和原生成员，`droneCommands` 显式逐秒 launch/engage/returnToBay。
观测含完整 HP、成员生命周期/任务/目标/锁定/运动/攻击、组计数和舱资源、逐成员命令结果及事件计数。
它是原生成员命令的观察聚合，不证明原生原子组语义；不含 #636 returnAndOrbit。
来源、SDE、DLL、输入与 raw 指纹沿用既有 provenance 校验，旧 schema 和参考不变。

Schema 21 的三个 `combat-drone-carrier-{deployed,returning,acquiring}` 控制由
`python tools/capture/combat/capture.py --carrier-loss` 调用 unchanged53ac 运行期实际捕获。
这三个原始未标记文件按有限 ID 和绑定的 `sourceConfig`/droneCommands/commands 分派，保留原压缩格式；
不改写为 orbit 的 `captureFamily`，也不将 schema21 的 `sourceHeat` 送入无人机采集器。
原 All 5 Tristan 的 Hobgoblin II 与 Warrior II 最初均在舱；1 s 放出前者，后者始终在舱。
存活目标 eta 位于 6000 m，敌方 Rifter 三门 200mm AutoCannon II/EMP S 位于 500 m；
三门炮最初停用，8 s 显式激活并实际击毁仅有 0.001 hullFraction 的载舰。
deployed/returning 在 2 s engage，后者另于 7 s returnToBay；acquiring 在 8 s engage 后同边界失去载舰。
796/799/559 项原生数值保留 HP、运动/任务/攻击/锁定、舱资源、事件计数和逐成员命令结果。
状态数值 0/1/2/3/4 分别为 in_bay/deployed/returning/destroyed/abandoned。
完整原生事件、ShipState 快照、request/setup 及逐项 sourceConfig 无损压缩存于
`cases/ref/legacy/combat-raw/<id>.json.gz`；确定性 gzip（mtime=0），语义哈希不受压缩影响。
参考生成器绑定 scenario/evidence、冻结提交/SDE/Core DLL SHA256，校验另约束原始源配置。
原始捕获为 legacy artifacts/c1-combat-gg7coh6h；导出源自已保留 raw，不用新引擎自回放生成答案。
`--validate` 重采核对不覆盖已有参考；file-only `--offline-stage export --work ... --case ...`
仅从该目录已存在 request/setup/raw/Core DLL 重新导出到其 export/ 子目录，不执行冻结引擎。
按未改 ARCHITECTURE12.1(3) / #691 自动判定，以唯一适用且非已知错误的冻结实现为中置信度参考。
载舰损失：在舱成员 HP 清零、destroyed；空间幸存成员 abandoned，清任务/锁/期望速度后减速漂移，
不瞬停、不 destroyed despawn、不释放或复用身份；registeredVolume 仍保留，带宽/活动占用清零。
公开 replay 保留原 EFT/All5、分数、位置、枪弹/目标、全套命令及最初全在舱状态；
abandoned 子实体继续可见（遵循既有可见性），历史 owner/parent 不变；只新增 droneState 状态事实。
公开槽位 `high:0` / 成员 `alpha/drone:0/0` 不等于原生随机身份 `eft-2` / `alpha.drone.eft-2-0`；
公开协议无原生随机别名入口，故这些公开测试只验证物理输入与生命周期/回放后果，
不冒充原实验的全原生数值忠实回放或额外参考；原生逐项数值比对使用未改身份的离线输入。
没有新服务器认证、独立成员受伤或夺回捕获；组计数仅聚合原生成员，不证明原子组语义。
#636 returnAndOrbit、#690 脚本接线、热机制、停靠和签名均不扩展。旧参考、负证据和容差不变。

#636 的四个 `combat-drone-orbit-*` 案例由 `capture.py --drone-orbit --work <fresh directory>`
实际调用同一 unchanged 冻结运行期，`--cli` 可复用既有冻结构建；不修改 schema19 或旧参考。
它们独立使用 `schemaVersion:21,captureFamily:"drone-return-orbit-v1"`，必须按 family 分派，
不将其他 schema21 当成环绕。source config、请求、setup、输入、raw、SDE 和 DLL 指纹绑定保留；
`--offline-stage export --work <owned capture> --case <id>` 只从已捕获输出生成文件，不重跑原生或自造答案。
ReturnDrone 是持续的原生任务，不是 RecallDrone；按 ARCH12.1(3) 采用唯一实现，置信度中，自动判定 #636。
成员 `task` 仍为原生0/1/2，另加 `returnAndOrbit` 旗标及 y/z/vy/vz，raw 含 Navigation；
运行期内部 task3 投影为原生 active1，生命周期仍 deployed，无虚构“已到环绕”状态。
journey1074、bay788、replacement828、owner-loss509项覆盖全程和带宽/数量、拒绝/替代/目标死亡、
母舰死亡后 abandoned4/任务清空/减速留空；此 owner-loss 只限定 orbit 任务，不代替一般 carrier-loss 机制。
前三例的公开 replay 对同实验成员位置/速度/状态/order/目标/资源比对；最后一例原生炮台随机身份不等于公开槽，
精确数值仅离线比对，公开 abandoned 生命周期控制另列，不宣称原生弹道等价。
四例均逐位检查 snapshot/restore；公开 export/verify 是确定性回归，不是独立参考。
C20/O15 脚本接线由有界 #535 后续 #733 跟踪；未接通前仍 ERR_UNSUPPORTED。

- `cases/DEVIATIONS.md`：一行一条，`| 机制或属性 | 采用 | 依据 |`。
- `cases/tolerance.json`：`{ "default": 1e-9, "overrides": { "<统计量或属性ID>": { "rel": 1e-6, "why": "..." } } }`。
