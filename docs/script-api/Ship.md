# Ship

`Ship` 是一个 tick 内的舰船观察对象。快照字段只读；动作方法登记意图，下一 tick 才能
观察到执行结果。`ship.memory` 仅对己方舰船可写。

## 常用属性

`id`、`name`、`owner`、`typeId`、`state`、`pos`、`vel`、`system`、`relative`、`drones` 和
`availability` 始终按可见性投影。`hp`、`cap`、`modules`、`locks`、`locking`、
`signatureRadius` 等敌方私有字段为 `null`，原因可在 `availability` 查看。己方的
`hpPercent` 是 `[shield, armor, hull]` 百分比；已锁定目标也可能得到该百分比。

## 锁定

### `lockTarget(target: Ship | string): number` / `unlockTarget(target: Ship | string): number`

`target` 可传 `Ship` 或稳定 `id` 字符串。返回 `OK`、`ERR_NOT_OWNER`、`ERR_BUSY` 或
`ERR_INVALID_TARGET`。锁定和解锁都是意图；`locks` 和 `locking` 在后续快照中反映结果。

```js
const enemy = Game.ships.Alpha.system.find(FIND_HOSTILE_SHIPS)[0];
if (enemy) ship.lockTarget(enemy);
```

## 机动

| 方法 | 参数 | 说明与返回码 |
| --- | --- | --- |
| `approach(target: Ship \| string): number` | 目标 | 接近目标；返回 `OK`、`ERR_NOT_OWNER`、`ERR_BUSY`、`ERR_INVALID_TARGET` 或 `ERR_UNSUPPORTED`。 |
| `stop(): number` | 无 | 停止推进；不会立即改写速度。返回 `OK`、`ERR_NOT_OWNER`、`ERR_BUSY` 或 `ERR_UNSUPPORTED`。 |
| `orbit(target: Ship \| string, range: number): number` | 目标、米 | 非有限或非正范围为 `ERR_INVALID_ARGS`；未接通机制时为 `ERR_UNSUPPORTED`。 |
| `keepAtRange(target: Ship \| string, range: number): number` | 目标、米 | 保持距离；错误集同 `orbit`。 |
| `keepRange(target: Ship \| string, range: number): number` | 目标、米 | `keepAtRange` 的兼容别名。 |
| `alignTo(target: Ship \| string): number` | 目标 | 朝向目标；未接通机制时为 `ERR_UNSUPPORTED`。 |
| `warp(target?: Ship \| string): -100` | 可选目标 | 已注入但当前始终返回 `ERR_UNSUPPORTED`。 |
| `dock(target?: Ship \| string): -100` | 可选目标 | 已注入但当前始终返回 `ERR_UNSUPPORTED`。 |
| `undock(): -100` | 无 | 已注入但当前始终返回 `ERR_UNSUPPORTED`。 |

## 其他

`modules` 是当前拟合模块数组；模块入口见 [Module](Module.md)。`drones` 只提供可见无人机
ID，运行期无人机命令尚未注入。活动目标、自动重复、过载开关和武器组 API 按批准设计保留，
待机制接通后再加入脚本表面。
