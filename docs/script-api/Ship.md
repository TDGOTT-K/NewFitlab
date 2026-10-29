# Ship（当前兼容对象）

从 `Game.ships[name]` 取得自己的存活、跃迁中或已停靠舰船；从查询或 `getObjectById` 还可以取得敌船与
可见子实体。这些对象共用当前兼容形状，但 `kind !== 'ship'` 的实体命令返回 `ERR_UNSUPPORTED`。
动作登记意图，快照不变；只有 `memory` 是持久数据入口。

## 观察字段

| 字段 | 类型/单位 | 当前含义 |
| --- | --- | --- |
| `id`, `name`, `owner`, `typeId` | 字符串、字符串、字符串、整数 | 稳定 ID、场景名称、team/owner ID、SDE 类型。 |
| `my`, `kind`, `state` | 布尔、字符串、字符串 | 是否我的对象、实体种类、`alive`/`destroyed` 等状态。 |
| `system`, `pos`, `vel` | System、位置 m、速度向量 m/s | 当前星系和三维几何。 |
| `relative[ownShipId]` | `{distance, transversal, angular, availability}` | 相对指定己方船的 m、m/s、rad/s；零距离时角速度/横向速度为 `null`。 |
| `hp`, `hpPercent` | `[shield, armor, hull]` 或 `null` | HP 精确值只给己方；百分比 0..100 给己方或已被己方完成锁定的目标，无法计算的层为 `null`。 |
| `cap`, `signatureRadius` | GJ、m 或 `null` | 当前电容和签名，仅己方。容量可从 `attributes.capacitor` 读。 |
| `attributes` | 数值/`null` 的键表或 `null` | 己方已编译属性，包括防御容量、电容、速度、锁定距离等；不是整个 SDE。 |
| `maneuver` | `{action, target, range}` 或 `null` | 己方当前机动；`range` 为米，目标不可见时 ID 清为 `null`。 |
| `locks`, `locking` | ID 数组、获取记录数组或 `null` | 己方可见已锁定目标；获取记录为 `{targetId,startUs,completeUs}`，各自独立计时。 |
| `maxLockedTargets`, `lockSlotsUsed` | 整数或 `null` | 己方拟合/技能真实上限、实际已占用槽数（含被隐藏引用），不泄露隐藏目标 ID。 |
| `modules` | 槽名 → Module 或 `null` | 己方拟合模块只读表，例如 `modules.H1`；无数组/模块命令别名。 |
| `drones` | ID 数组 | 此对象拥有且当前可见的太空无人机。 |
| `droneGroups` | 路径 → DroneGroup 或 `null` | 己方常规战斗无人机组，例如 `droneGroups['drone:0']`；敌方为 `null`。 |
| `heat`, `weaponGroups` | 架热对象/`null`、`null` | 己方架热按支持情况读取 high/mid/low；武器组未接通。 |
| `availability` | 原因键表 | `notObserved` 是无观察权限，`unsupported` 是机制/投影不支持；不可用不是 0。 |
| `index` | 整数 | 当前观察的兼容排序字段，不是稳定身份，不能作为模块或舰船地址。 |

快照由 owner 可见集合过滤，敌方私有字段为 `null`；不能通过位置 helper 取得不可见实体。

## `memory: Record<string, unknown>`

`Memory.ships[name]` 的快捷入口，首次访问会触发 JSON 解析并懒创建对象。船死亡或名称复用
不会清理它，脚本自行清理。当前兼容对象也安装了此 getter；它只映射**本 owner 的 Memory**，
不是访问对手内存的渠道。请只在己方船使用；批准设计要求仅己方可控对象提供快捷入口。

```js
ship.memory.lastTick = Game.time;
```

## 锁定

两方法签名是 `(target: Ship | string): number`，返回 `OK`、`ERR_NOT_OWNER`、
`ERR_UNSUPPORTED`（非船实体）、`ERR_INVALID_TARGET` 或 `ERR_BUSY`。
目标必须在当前观察中、存活且不是自身。`OK` 是本地登记，不保证锁定已完成或机制最终接受。
已完成与获取中目标共同占用真实上限；每个获取有独立计时器，没有固定四目标或单获取限制。
本 tick 逐成功调用预留槽位，实际已满返回 `ERR_FULL`；取消只释放指定目标，不重置其他计时。
提交后实际 `LOCK_LIMIT` 拒绝在己方可见 `commandRejected` 事件给出 `code=ERR_FULL`。

| 方法 | 行为 | 示例 |
| --- | --- | --- |
| `lockTarget(target)` | 请求/保持该目标锁定。 | `ship.lockTarget(enemy)` |
| `unlockTarget(target)` | 解锁或取消该目标的获取。 | `ship.unlockTarget(enemy.id)` |

## 机动

`target` 为 `Ship | string`，`range` 为有限正数（米）。支持的动作返回
`OK`、`ERR_NOT_OWNER`、`ERR_UNSUPPORTED`（非船实体）、`ERR_BUSY`；有目标的方法还会返回
`ERR_INVALID_TARGET`，有范围的方法还会返回 `ERR_INVALID_ARGS`。
当前兼容 `orbit`/`keepAtRange` 先检查范围，再检查权限；不要把它当作批准设计的错误优先级。
这些动作与 `dock` 共用舰船机动槽：最后一次成功调用覆盖前者，失败调用不覆盖；tick 末完整状态
与 tick 开始相同则不记录命令。例如原本停船时，`dock(station); stop()` 不会停靠，也不产生机动命令。
当前运动动作不接受空间站目标，返回 `ERR_INVALID_TARGET` 并保留此前成功登记的机动。

| 签名 | 当前行为 | 示例 |
| --- | --- | --- |
| `approach(target): number` | 持续接近。 | `ship.approach(enemy)` |
| `orbit(target, range): number` | 已接通持续环绕。 | `ship.orbit(enemy, 1000)` |
| `keepAtRange(target, range): number` | 已接通保持距离。 | `ship.keepAtRange(enemy, 5000)` |
| `keepRange(target, range): number` | 兼容别名，将随 HUD API 迁移。 | `ship.keepRange(enemy, 5000)` |
| `alignTo(target): number` | 已接通朝向目标。 | `ship.alignTo(enemy)` |
| `warpTo(target, distance=0): number` | 准备、支付、在途并到达目标近侧指定距离；distance 为非负米数。 | `ship.warpTo(beacon, 10000)` |
| `stop(): number` | 停止推进，不瞬时清零速度。 | `ship.stop()` |
| `warp(target?: Ship \| string): -100` | 当前始终 `ERR_UNSUPPORTED`。 | `ship.warp(enemy)` |

`warpTo` 与其他机动共用持续槽，准备阶段可替换或 stop，已在途返回 `ERR_BUSY`，不能取消或瞬移。
出发时采样拟合质量、速度、耗电和目标位置；扰断生效时继续等待，不将等待伪装成拒绝。
支付不足、目标失效等后续失败从己方 `Game.events` 的 `warpFailed` 读取，支付不足 code 为 -6。
原生参考只提供在途出发坐标、零速度和定时到达，不提供连续轨迹；`state='warping'` 仅己方可见。
当前携带已部署无人机的船不支持该命令，不推断无人机跨跃迁行为。

## 空间站

| 签名 | 当前行为 | 示例 |
| --- | --- | --- |
| `dock(target: Station \| string): number` | 登记停靠意图；目标须是当前对象表中的存活空间站。 | `ship.dock(Game.structures.jita)` |
| `undock(): number` | 登记出站意图。 | `ship.undock()` |
| `resupply(quantity: number): number` | 登记正整数数量的弹药补给意图。 | `ship.resupply(100)` |

`dock` 使用上述舰船机动槽，停靠是机制执行后的结果状态；`undock` 与 `resupply` 保留独立于机动的
空间站生命周期/服务槽，两者之间最后一次成功调用覆盖前一次。返回 `OK`、`ERR_NOT_OWNER`、
`ERR_BUSY` 或 `ERR_UNSUPPORTED`（非船实体）；`dock` 另可返回 `ERR_INVALID_TARGET`，
`resupply` 先校验数量并可返回 `ERR_INVALID_ARGS`。`OK` 不保证实际停靠或补给成功；
已配置空间站、停靠状态、计时器、容量与补给弹种等由提交后的机制判定，不在脚本里预扣库存。

## 无人机组

`g = ship.droneGroups['drone:0']` 提供 `launch()`、`engage(target)`、`returnToBay()`、`returnAndOrbit()`。
只含准入的常规战斗无人机；其他无人机仍未接通。`engage` 当前要求显式可见、已锁定的存活舰船，
不隐式放出；`launch` 不隐式攻击。`returnAndOrbit()` 接通 #636 的独立 `droneReturnAndOrbit`
动作（wire 8），不是 `returnToBay`：清除攻击任务/目标，返回母舰并持续留空环绕，仍为 `deployed`，
没有新增“到达环绕”生命周期。环绕仍占用数量与带宽，可直接 `engage(target)`，无需再次放出。
在舱/返舱成员不能接受环绕（本地整组无 deployed 成员时 `ERR_BUSY`）；
已观察到的 deployed 成员全部超出控制距离时返回 `ERR_NOT_IN_RANGE`，其他逐成员条件由运行期判定。
组共享一个 `{order,target}` 槽，最后成功调用获胜，失败不覆盖；tick 末与初始同态则不记录。
同 tick 调用不会改变快照，不能用 `launch(); engage(t)` 顺序执行两条命令。

组观察含 `status`、`order`、`target`、`members[{id,status,target,availability}]`；成员回舱再放出保持 ID。
隐藏目标 ID 为 `null` 并标 `availability.target='notObserved'`，不是推断没有任务。
`occupiedActive`、`occupiedBandwidth` 是本组占用（返航至入舱仍占用）；
`activeLimit`、`bandwidthLimit` 是整舰上限，`controlRange` 为米，`memberBandwidth` 为单机带宽。
组成员可有不同结果，不承诺原生原子组执行，也不在脚本层为其他组预留资源。
`order='returnAndOrbit'`、成员 `status='deployed'`、`target=null` 同时表示返程与持续环绕；
重复相同声明不重开任务。环绕任务的母舰死亡后，存活成员 `abandoned` 留空减速，任务/目标清空，
释放数量与带宽且身份不变；这不定义其他母舰丢失行为。
本地拒绝使用 `ERR_BUSY`、`ERR_NOT_ENOUGH_RESOURCES`、`ERR_FULL`、`ERR_INVALID_TARGET`、
`ERR_TARGET_NOT_LOCKED=-102` 或 `ERR_NOT_IN_RANGE`；`OK` 仅表示意图登记。
实际逐成员结果在下一快照的己方 `Game.events` 中提供 `module` 组路径、`memberId`、`code`、原始 `reason`；
`sourceId` 为己方母舰，隐藏目标仍被清除。不转发全知详情、全局序号或敌方组内部状态。

证据沿用 #636 四个 `drone-return-orbit-v1` 真实采集案例的 3199 项原生观察及其来源判定，
不按 schema21 整体豁免、不改参考。journey/bay/replacement 的原生与定时公开控制保留完整数值比对。
脚本意图沿用 tick 开始后 +1μs 的准入，与同时间公开输入逐位比对帧（含运动/事件），
并在后续可比采样核对原生运动方向、状态/order/目标与资源；不把它说成原生精确时刻轨迹等价。
owner-loss 原生 `eft-4` 炮台与公开 `high:0` 随机身份不同，精确数值仅离线比对，
脚本/公开控制只验证 abandoned 生命周期、身份及 export/verify 确定性，不声称数值射击等价。

## 批准但尚未注入的 #535 HUD API

[批准设计](design.md) 是未来命名/语义依据，不把不存在的方法谎称为可调用 stub：

| 设计入口 | 当前兼容入口/状态 |
| --- | --- |
| `setActiveTarget(target \| null)`、省略目标时读取活动目标 | 未注入；当前模块激活必须显式传入目标（需要目标时）。 |
| 任意弹种切换 | 未注入；`reload(address, chargeType)` 仅接通当前准入弹种，见 [Module](Module.md)。 |
| 武器组 | 未注入；不把组调用拆成模块调用。 |
| `ship.overview`、`Game.overview({from,...})`、扩展 `system.find` | 未注入；当前查询签名见 [System](System.md)。 |

迁移时同步更新本页、示例和 `.d.ts`；不在 #536 中改动游戏机制或 API wiring。

`setOverload(address,bool)` 已在 #634 接通普通炮台，详见 [Module](Module.md)；其余热源/离线资格见 #719。
