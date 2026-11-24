# Game

`Game` 是 owner 当前 tick 的只读观察快照；动作不在本 tick 改写它。

| 属性 | 类型 | 说明 |
| --- | --- | --- |
| `time` | `number` | 整数 tick 编号；每 tick 为 1 秒。 |
| `ships` | `Record<string, Ship>` | 按名称索引自己的存活或已停靠舰船；敌方/无人机不在此表。 |
| `structures` | `Record<string, Station>` | 按 ID 索引场景配置的空间站；未配置时为空。 |
| `systems` | `Record<string, System>` | 当前只有键 `"0"` 的星系。 |
| `events` | `ScriptEvent[]` | 最近完成 tick 发布的、owner 可见的事实；初始为空。 |
| `cpu` | `Cpu` | [CPU 配额与计量](CPU.md)。 |

## `getObjectById(id: string): Ship | Station | null`

返回当前可见对象（包括可见无人机和已配置空间站）；ID 不在当前观察集合时返回 `null`。
己方已摧毁船仍可能作为观察对象保留，必须另外检查 `state === 'alive'`；
`null` 不能用来区分隐藏和不存在。不要持有跨 tick 对象引用，应保存 ID 并重新查询。

```js
const target = Game.getObjectById(Game.ships.Alpha.memory.target);
if (target?.kind === 'ship' && target.state === 'alive') Game.ships.Alpha.approach(target);
```

`Station` 仅有 `id/name/kind/state/my/system`：`kind` 为 `station`，`state` 为 `alive`，
`my` 为 `false`。用 `kind === 'ship'` 将查 ID 的结果收窄为舰船；空间站没有位置、配装或动作方法。

查询不返回动作码，不访问隐藏对象。可见性目前按 owner 的己方舰船所在 grid 的并集过滤；
没有场景 grids 时是共同默认 grid，不代表已实现传感器、隐形和完整 EVE 探测。

## `directionalContacts(observerId, direction, rangeMetres, coneDegrees)`

从当前 tick 的己方观察快照查询。以己方舰船 ID `observerId` 的已发布位置为原点，
按世界坐标方向 `{x, y, z}`、米制距离与圆锥全角（度）筛选有位置的可见对象。
向量长度不影响结果。距离与角度都包含边界，原点处的其他对象也计入，观察舰自身排除。
成功时返回按观察顺序排列的新 ID 数组，无匹配时返回空数组。查询占用本 tick 的脚本 CPU 配额。

`ERR_INVALID_ARGS` (`-10`) 表示 ID 不是非空字符串、方向不含三个有限数值或为零向量、
距离不是有限非负数，或全角不是 `[0, 360]` 内的有限数值。参数检查先于观察舰检查。
`ERR_INVALID_TARGET` (`-7`) 表示该 ID 不对应快照中有位置的己方舰船。敌方、隐藏、
不存在和非舰船 ID 均使用同一错误码。

## `events`

元素为 `{timeUs, kind, sourceId, targetId}`；`timeUs` 是模拟微秒，端点可为 `null`。
只发布可见端点且来源为己方的事实，或可见的 `destroyed` 事实；不包含原始 replay 的
全局序号、完整机制 payload、精确伤害/电容等私密字段。
不是完整 #539 事件族的实现，也没有回调；不要假设每条命令都已有配对的接受/拒绝事件。

```js
for (const event of Game.events) console.log(event.timeUs, event.kind, event.targetId);
```
