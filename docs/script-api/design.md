# Script API 设计：Screeps 程序框架与 EVE 语义

本文是 GitHub issue [#539](https://github.com/TDGOTT-K/NewFitlab/issues/539) 的已批准设计转录。说明使用中文，API 标识符使用英文。它定义脚本表面和观察边界，不新增游戏规则；运行期机制是否已经接通按文中的状态和跟踪 issue 表示。

## 1. 总体约定

脚本采用 CommonJS `main.loop()`，并提供 `Game`、`Memory`、`RawMemory`、`console`、`Game.cpu`、`ERR_*`、`find` 及对象 `memory`。每个 owner 有隔离环境：每 tick 从快照开始，按确定顺序合并意图；Memory/RawMemory、CPU、超时和回放遵循 §7.1。旧的 action envelope、engine index、数组模块接口和低层推力/导航向量不是玩家 API。

命令是 §7.1 所说的持续状态切换，不是每 tick 的脉冲；状态持续到冲突命令替换或机制结束。一次 tick 内同一槽位最后一个成功调用获胜，失败调用不覆盖成功意图；跨槽位独立。与 tick 开始状态相同的请求不重置锁定倒计时、模块周期、机动或装填。运动、运行、过载、弹药、锁定和无人机组彼此独立。

### 1.1 HUD 槽位、目标与分组

模块只按 HUD 槽名寻址：`H1..H8`、`M1..M8`、`L1..L8`、`R1..R3`，均为 1-based；`H1` 仅在边界映射到内部 `high:0`，依此类推。空槽不补位、不压缩，也不按装备类型或数组索引寻址。`ship.modules` 是只读槽位键表，例如 `ship.modules.H1`，描述包含 `slot`、`typeId` 和状态。已批准的形态不保留 `module.activate()` 或 `ship.modules[i]` 兼容别名。

活动目标是每船独立的 `targetId | null` 槽：`ship.setActiveTarget(t)` 只接受已锁定且可见目标，不自动锁定或改写正在运行的模块；目标失去锁定/可见性时清除。`ship.activate('H1')` 在调用时使用活动目标，`ship.activate('H1', t)` 使用显式目标且不改变活动目标。同一 tick 的顺序可观察：先 `setActiveTarget(A); activate('H1')` 再切换到 B，H1 仍指向 A；不接受目标的自用模块传入 `t` 应报错。

武器组在场景准备阶段固定，使用 `G1` 等地址（`ship.weaponGroups.G1`）；成员资格由真实机制决定而非仅比较 `typeId`。本版没有 `groupWeapons`/`ungroup` 运行时 API，但动态分组是计划能力。组命令是互斥动作单元，不静默展开为多个槽；成员直接操作返回 `ERR_GROUPED`。组定义及运行/过载/弹药状态需保持单组语义，原子支付和成员不同步行为待机制实现后按证据确定。

对象 `memory` 是 owner 的 `Memory` 快捷引用（`ship.memory` 对应 `Memory.ships[name]`）；模块、组和无人机组可按稳定槽/组键分区。只对己方可控对象提供快捷入口，敌方内部状态不得写入 memory。

## 2. 返回码与结果

沿用 §7.1：`OK=0`、`ERR_NOT_OWNER=-1`、`ERR_NAME_EXISTS=-3`、`ERR_BUSY=-4`、`ERR_NOT_FOUND=-5`、`ERR_NOT_ENOUGH_RESOURCES=-6`、`ERR_INVALID_TARGET=-7`、`ERR_FULL=-8`、`ERR_NOT_IN_RANGE=-9`、`ERR_INVALID_ARGS=-10`、`ERR_TIRED=-11`。EVE 扩展为 `ERR_UNSUPPORTED=-100`、`ERR_NOT_ENOUGH_CAPACITOR=-101`、`ERR_TARGET_NOT_LOCKED=-102`、`ERR_MODULE_OFFLINE=-103`、`ERR_MODULE_BURNED_OUT=-104`、`ERR_GROUPED=-105`、`ERR_INCOMPATIBLE_GROUP=-106`。

错误优先级固定为：权限 → 参数 → 支持性 → 可观察状态。`ERR_INVALID_TARGET` 统一表示不可见、失效或不适用目标，不能用于探测隐藏对象。`OK` 只表示意图登记，不表示已经支付、命中或交付；快照可判定的电容不足可同步返回 `ERR_NOT_ENOUGH_CAPACITOR`，提交后竞争或中和造成的失败在下一 tick 通过事件和模块状态报告，脚本不得预扣电容或改写过去的返回值。

## 3. D 条目：框架与意图

| ID | 已批准设计 | 当前实现/边界 |
|---|---|---|
| D01 | owner 隔离环境、`main.loop`、tick 快照、确定性合并、Memory/RawMemory 优先级、CPU/超时/回放；不暴露旧 action envelope。 | Screeps 框架已有；EVE API 不是全部已实现。 |
| D02 | `ship.modules.H1` 等槽位只读表；槽名边界映射到 `high:0`/`med:0`/`low:0`/`rig:0`；无空槽压缩、类型寻址或数组兼容别名。 | 设计已定；实现随 #535。 |
| D03 | 每船活动目标槽；仅已锁定且可见；不自动锁定或追改运行中模块；同 tick 成功意图可供随后调用解析。 | 活动目标机制/投影未接通，随 #535。 |
| D04 | 缺省激活在调用时固定解析活动目标；显式目标不改活动目标；无目标模块不读取活动目标。 | 依赖 D03；目标丢失时清除。 |
| D05 | 场景设置固定武器组、`G1` 地址；动态分组延期；组命令不展开，成员独立操作报 `ERR_GROUPED`。 | 组运行机制未接通；未实现时合法组操作为 `ERR_UNSUPPORTED`。 |
| D06 | 同槽最后成功意图获胜；失败不覆盖；同态请求不重置计时；跨状态槽独立。 | 意图合并规则；机制结果由 Rules 处理。 |
| D07 | `ship.setAutoRepeat(address, bool)` 为独立配置槽；关闭后当前周期完成再停用，`activate` 不隐式改重复开关。 | #632/#638 已接通已准入模块；未准入组保持 `ERR_UNSUPPORTED`。 |
| D08 | `ship.memory` 及模块/组/无人机组稳定键分区；仅己方可控对象。 | `ship.memory` 已有；其余投影随 #535。 |
| D09 | §7.1 与 -100..-106 完整错误码、统一目标错误、固定优先级、晚失败事件和无脚本电容预留。 | 错误码投影和事件接线随 #535/#608；不能把局部现状当完整契约。 |

## 4. C 条目：命令、槽位和机制状态

所有命令还隐含通用返回集 `OK`、`ERR_NOT_OWNER`、`ERR_INVALID_ARGS`、`ERR_BUSY`、`ERR_UNSUPPORTED`；表中列出附加码。`s` 是槽名或 `G1`，`g` 是无人机组。状态列明确区分“今日已实现”与“未支持/跟踪”，未实现机制必须返回 `ERR_UNSUPPORTED`，不能用成功包装器代替。

| ID / API | 游戏等价物与 §7.1 槽 | 附加返回码 | 今日状态 |
|---|---|---|---|
| C01 `approach(t)` | 接近；舰船机动 | `ERR_INVALID_TARGET` | 机制和脚本已实现。 |
| C02 `orbit(t, range)` | 环绕；舰船机动 | `ERR_INVALID_TARGET` | 运行机制缺失，#607；返回 `ERR_UNSUPPORTED`。 |
| C03 `keepAtRange(t, range)` | 保持距离；舰船机动 | `ERR_INVALID_TARGET` | 旧 `keepRange` 仅 stub，新名和机制由 #607 接通。 |
| C04 `alignTo(t)` | 朝向；舰船机动 | `ERR_INVALID_TARGET` | 无入口/机制，#607；`ERR_UNSUPPORTED`。 |
| C05 `warpTo(t, distance=0)` | 跃迁至指定距离；舰船机动 | `ERR_INVALID_TARGET`、`ERR_NOT_ENOUGH_CAPACITOR`、适用时 `ERR_NOT_IN_RANGE` | 跃迁运动缺失，#607；`WarpModule` 只是扰断效果，不能冒充跃迁。 |
| C06 `stop()` | 停船；舰船机动 | — | 已实现；停止推进意图，不瞬时写零速度。 |
| C07 `dock(station)` | 停靠；舰船机动，停靠是结果状态 | `ERR_INVALID_TARGET`、`ERR_NOT_IN_RANGE` | 已接入配置空间站的普通场景；未配置空间站返回 `ERR_UNSUPPORTED`。 |
| C08 `undock()` | 出站；停靠状态专用 | 规则需要时 `ERR_TIRED` | 已接入配置空间站的普通场景；未配置空间站返回 `ERR_UNSUPPORTED`。 |
| C09 `lockTarget(t)` | 锁定；每目标锁定槽 | `ERR_INVALID_TARGET`、`ERR_NOT_IN_RANGE`、`ERR_FULL`、`ERR_BUSY` | #632/#638 已接通真实拟合/技能上限及独立并发获取；已锁定与获取中目标共同占用上限。 |
| C10 `unlockTarget(t)` | 解锁/取消获取；每目标锁定槽 | `ERR_INVALID_TARGET` | 已实现；只取消该目标。 |
| C11 `setActiveTarget(t|null)` | 选/清活动目标；新增活动目标槽 | `ERR_INVALID_TARGET`、`ERR_TARGET_NOT_LOCKED` | 机制和投影缺失，依 D03/#535。 |
| C12 `activate(s, t?)` | 激活模块/武器组；模块运行槽/组运行槽 | `ERR_NOT_FOUND`、`ERR_GROUPED`、`ERR_INVALID_TARGET`、`ERR_TARGET_NOT_LOCKED`、`ERR_MODULE_OFFLINE`、`ERR_MODULE_BURNED_OUT`、`ERR_NOT_ENOUGH_CAPACITOR`、`ERR_NOT_ENOUGH_RESOURCES`、适用时 `ERR_NOT_IN_RANGE` | #638 已接通单模块槽寻址，以 desiredActive 去重；需要目标时显式传入。活动目标、组和完整错误码仍随 #535。 |
| C13 `deactivate(s)` | 周期末停止；模块/组运行槽 | `ERR_NOT_FOUND`、`ERR_GROUPED` | #632/#638 已接通已准入模块的周期末停用；缺少模块/机制及未准入组保持 `ERR_UNSUPPORTED`。 |
| C14 `setAutoRepeat(s, bool)` | 自动重复开关；新增模块/组重复槽 | `ERR_NOT_FOUND`、`ERR_GROUPED` | #632/#638 已接通独立配置槽，激活不改此开关；未准入组保持 `ERR_UNSUPPORTED`。 |
| C15 `setOverload(s, bool)` | 过载开关；模块/组过载槽 | `ERR_NOT_FOUND`、`ERR_GROUPED`、`ERR_MODULE_OFFLINE`、`ERR_MODULE_BURNED_OUT` | #634/#719/#725（#761）支持普通炮台、导弹、盾甲维修、neut/nos/注电/远程电容和已准入 EWAR；含注电的受支持源离线为 `ERR_MODULE_OFFLINE=-103`，烧毁后开/关过载及激活为 `ERR_MODULE_BURNED_OUT=-104`；普通甲/结构容量烧毁同架 #726 保持 `ERR_UNSUPPORTED`。 |
| C16 `reload(s, chargeType)` | 装填/换弹；模块/组弹药槽 | `ERR_NOT_FOUND`、`ERR_GROUPED`、`ERR_NOT_ENOUGH_RESOURCES`、`ERR_FULL`、不兼容时 `ERR_INVALID_ARGS`、忙时 `ERR_BUSY` | 同准入弹药的武器装填机制存在；脚本换弹和其他物品种类未接通，#607；装填应暂停运行槽而非额外 deactivate。 |
| C17 `g.launch()` | 无人机组放出；无人机组槽 | `ERR_FULL`、`ERR_NOT_ENOUGH_RESOURCES` | #690 已接通运行期放出，不隐式攻击。 |
| C18 `g.engage(t?)` | 无人机组攻击；无人机组槽 | `ERR_INVALID_TARGET`、`ERR_TARGET_NOT_LOCKED`、`ERR_NOT_IN_RANGE` | #690 已接通显式目标；省略目标仍未接通，不自动放出。 |
| C19 `g.returnToBay()` | 返回无人机舱；无人机组槽 | `ERR_BUSY` | #690 已接通返回入舱。 |
| C20 `g.returnAndOrbit()` | 返回并在本船周围环绕；无人机组槽 | `ERR_BUSY`、`ERR_NOT_IN_RANGE` | #733 接通 #636 独立 wire 8；仍 deployed，不入舱，无新增到达状态。 |

注电来源资格与拟合过载周期遵循[已接受的 Pyfa/SDE 判定](https://github.com/TDGOTT-K/NewFitlab/issues/725#issuecomment-6333093467)，
与复用 #634/#719 共享付费周期热生命周期分开。冻结 assembler 仍拒绝 `combat-heat-source-injector` 捕获来源；
编写的生命周期 fixture 不构成原生捕获证据，不新增原生 fixture、参考或通过信用。

模块还必须分别观察 `desiredActive`、实际 `active/cycling`、`deactivating/blocked`；停用不撤回已支付周期的已发生伤害，也不能一概取消待交付维修。过载意图、实际过载、架热和模块热损伤分开；未模拟热量为不可用而非 0。装填槽记录弹种和数量、开始/完成，运行槽暂停/恢复；同一请求不得每 tick 重开计时器。无人机组使用一条完整 order/target 状态：同 tick 的 `launch` 与 `engage` 最终只保留后者，不视为顺序执行。

## 5. O 条目：查询、可见性与 HUD 字段

每 tick 先按规则产生 owner 的可见实体集合和字段投影 `V(owner,tick)`。`system.find(FIND_*)`、`Game.overview(preset)`、`ship.overview`、`getObjectById`、`pos.findInRange`、目标引用和事件对象都只读该投影；Host 的全知 replay/manifest 不得注入脚本。`find` 与 overview 在相同 owner/tick/system/from/type/preset 下返回完全相同的实体 ID、字段和值；仅 overview 按 `distance` 升序、公开稳定 ID 作 tie-break。`from` 必须是同 owner 在该 system 的本船；多船 owner 不隐式选第一艘。overview 预设只过滤，不增加权限；`find` 不是全知查询。

Owner 已批准的可见性规则是：实体须在“我的某一艘船”的可见范围内且未隐形；范围值依 §12.1 后续裁决。阵营只分 `mine` / `not mine`，不区分 friendly/neutral；`FIND_HOSTILE_SHIPS` 表示可见且不属于我的船。离开视野后 `getObjectById` 返回 `null`，Memory 中的历史信息不得自动刷新。该字段级权限是 #608 的前置工作；完整传感器/隐形规则由 #537 后续补齐。

| ID / 字段 | 已批准语义与权限 | 今日实现/跟踪 |
|---|---|---|
| O01 | 统一可见集合 `V(owner,tick)`，所有查询/引用/事件同源。 | 现有 ReplayWorld/Observation 仍可能全知；#608。 |
| O02 | `system.find(type,{from,preset})`、`Game.overview({from,preset,type})`、`ship.overview`；`from` 显式且属己方。 | 新表面随 #535；可见性 #608。 |
| O03 | 两查询面集合/字段完全相同；overview 距离排序及稳定 tie-break；预设不扩权。 | #608。 |
| O04 | affiliation 仅 mine/not-mine；隐藏或未知不伪装 hostile；失去可见性返回 null。 | 当前 `!my` 不是完整许可；#608/#537。 |
| O05 | `id/name/typeId/system/owner/my/pos`；位置米制三维；只投影真实可知身份。 | 部分 id/name/owner/pos 已有；typeId/许可待 #608。 |
| O06 | `shieldPct/armorPct/hullPct` 0..100；己方可读，非己方仅锁定后可读百分比，不给精确 HP。 | 百分比/权限投影待 #608。 |
| O07 | 己方 `capacitor {current,capacity,pct}`（GJ）；敌方不暴露电容。 | 己方 Cap 有；权限过滤 #608。 |
| O08 | `velocity/speed/distance`（m/s、m/s、m），distance 相对 from；不得用几何 helper 绕过权限。 | pos/vel/range 有；正式 HUD 距离几何仍需核验。 |
| O09 | `angularVelocity/transversalVelocity`（rad/s、m/s）相对 from；零距离/无原点为 unavailable，不伪造 0/NaN。 | 计算内核有，命名投影待 #608。 |
| O10 | `signatureRadius`（m）己方当前值；非己方默认未知，不能因被发现暴露配装签名。 | Dogma/Host 有，脚本过滤待 #608。 |
| O11 | `locks/locking/maxLockedTargets/maxConcurrentLocks/activeTarget` 分开；锁定含 startedAt/completeAt；己方可读。 | #638 提供可见 locks、带 startUs/completeUs 的 locking、真实 maxLockedTargets 和占用数；活动目标仍待 #535。 |
| O12 | `modules[slot].state/active/target/desiredActive/deactivating/autoRepeat`；目标受可见性限制。 | #632/#638 已接通模块运行/重复观察；目标仍经 #608 过滤。 |
| O13 | `cycle/charge/reload/blocked` 含周期、弹种/数量、装填时间和最近 `ERR_*`；模拟秒字段显式命名，`Game.time` 仍为 tick。 | Host 原始字段部分有；统一投影 #535/#608。 |
| O14 | `modules[slot].overload/heat/damage` 与 `ship.heat` 分开；热量未实现为 `null`/不可用而非 0。 | #634/#719/#725（#761）提供含注电的己方 requested/applied、损坏比例及高/中/低槽热量；不支持的源过载保持 `null`，模块温度保持 `null`，敌方不观测。普通甲/结构容量烧毁同架余项 #726。 |
| O15 | `droneGroups/group.members/status/order/target`；己方详细，敌方仅获准可见字段。 | #690/#733 接通己方组详情与独立 returnAndOrbit；敌方组为 null/notObserved，隐藏目标仍清除。 |
| O16 | `weaponGroups/members/state/memory`；成员可诊断但不能绕过组动作。 | 组语义未接通，#607。 |
| O17 | 不可用字段稳定为 `null`，附 `availability`（如 `unsupported`/`notObserved`）；0 只表示真实 0，不泄露隐藏对象存在。 | 类型/投影待 #535/#608。 |

## 6. E 条目：事件与执行反馈

`Game.events` 是 owner 上一 tick 的可见事实只读列表，并经过与观察集合完全相同的可见性/字段过滤；全知 replay 事件绝不直接转发。允许的事件族包括 `commandApplied`、`commandRejected`、`activated`、`deactivated`、`activationFailed`、`lockStarted`、`lockCompleted`、`lockLost`、`reloadStarted`、`reloadCompleted`、`ammoConsumed`、无人机状态变化、可见伤害/维修/能量/EWAR/销毁。事件保留顺序和模拟时刻；自己的命令可用关联标识和 `ERR_*`，不得暴露对方 private commandSeq、整局事件计数或隐藏来源 ID。

| ID | 已批准条目 | 当前边界 |
|---|---|---|
| E01 | 上一 tick 可见事实列表，统一过滤，含命令、模块、锁定、装填、无人机和可见战斗结果。 | Host 有 replay facts，脚本事件窗口未接通；#535/#608。 |
| E02 | 不加回调/异步调度；每 tick 读快照和上一 tick 事件；晚失败由事件/blocked 表示，不回写快照或重跑脚本。 | 事件窗口和保留规则待实现。 |
| E03 | legacy row 必须映射到来源/符号/行、新名称/字段、§7.1 槽、返回码/可见性、底层机制、场景准入、脚本入口和 owner 决定；缺项不得标完整。 | 见 [#537 第一条 inventory 评论](https://github.com/TDGOTT-K/NewFitlab/issues/537#issuecomment-6150721234) 与 [第二条](https://github.com/TDGOTT-K/NewFitlab/issues/537#issuecomment-6150753772)。 |
| E04 | 旧 envelope/index/低层导航归 Host/setup 或改造为高层 maneuver；不存在的机制记录 unsupported/研究缺口，不伪装包装完成。 | #537 清单作为逐行依据。 |
| E05 | 停靠/出站/补给及事件逐行挂 #538；库存转移、服务、跨星系、隐形探测、热损伤、特殊武器模式等按 #537 逐行补入或明确暂缓，不扩展 #535 范围。 | 普通场景通过显式单站配置接入 C9；跨星系及其他未实现生命周期仍不支持。 |

## 7. A 条目：验收要求

| ID | 必须验证 |
|---|---|
| A01 | 每个 C 命令的重复同态不重置计时；同槽覆盖、跨槽独立、失败不覆盖有效意图、快照不变、下一 tick 结果和回放；D03/D04 活动目标顺序精确验证。 |
| A02 | 敌方私有字段、隐藏实体、失去可见性、锁定丢失、友军非本人、多己方观察原点、等距目标；对相同参数逐项断言 find/overview 集合和字段相等，`getObjectById`/事件/位置 helper 不旁路。 |
| A03 | 周期末停用、关闭 auto-repeat、电容支付竞争、换弹暂停、热量 unsupported、组成员冲突、无人机返舱与 return-and-orbit 分开验证；缺机制项必须是阻塞测试而非 mock 成功。 |
| A04 | #537 每一 legacy 行都有本设计条目和 owner 结论；#536 的中文文档与 `.d.ts` 从已批准、已接通或显式 unsupported 形状生成/检查。路径许可和设计批准分别记录。 |

## 8. 实现状态与依据

当前已接通的范围包括机动、锁定/解锁、#632/#638 周期末停用、独立 auto-repeat、真实锁定上限和并发获取、#634/#719/#725（#761）的有界过载热量，以及 #608 字段过滤。模块按槽位表观察，由 ship 级命令写入运行/重复/过载槽。其他设计形状不代表今天可运行：运行期无人机放出/改目标、跃迁、return-and-orbit、组运行等分别按 #607/#535 的边界推进；静态 Dogma 属性或局部字段不等于完整 runtime 机制。

这份设计消费 #537 已接受的两条研究评论（42 个旧动作映射、观察/机制/事件/约束审计），不另建 inventory 文档；#537 的研究交付已由 owner 接受，缺口分别跟踪在 #607（机制）、#608（可见性/字段）、#538（C9 停靠会话）和 #535（接线）。
