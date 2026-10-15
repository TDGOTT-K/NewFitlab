# Game

`Game` 是当前 tick 的只读观察快照。对象状态不会因为本 tick 的脚本调用立即改变。

## 属性

| 属性 | 类型 | 说明 |
| --- | --- | --- |
| `time` | `number` | 当前 tick 编号。 |
| `ships` | `Record<string, Ship>` | 按名称索引、且在视野内的舰船；己方舰船可用于发命令。 |
| `structures` | `Record<string, unknown>` | 当前为空对象，结构体 API 尚未接通。 |
| `systems` | `Record<string, System>` | 当前场景的星系；阶段 2 使用键 `"0"`。 |
| `events` | `ScriptEvent[]` | 上一 tick 对 owner 可见的事件。 |
| `cpu` | `Cpu` | 本 tick CPU 配额，见下文。 |

## 方法

### `Game.getObjectById(id: string): Ship | null`

返回 `Ship | null`。对象不可见、已销毁或不存在时返回 `null`，不会暴露隐藏对象是否存在。

```js
const target = Game.getObjectById(Memory.targetId);
if (target) Game.ships.Alpha.approach(target);
```

## CPU

`Game.cpu.limit` 是基础额度，`tickLimit` 是本 tick 上限，`bucket` 是可积累额度，
`getUsed(): number` 返回当前已用量。脚本超时会丢弃本 tick 的 Memory 和命令。
