# Module（当前兼容对象）

`ship.modules` 是己方只读模块数组，模块按 `path`（例如 `high:0`）标识。
这是 #535 迁移前的形状，不是长期 HUD 槽位寻址；不得把数组索引视为 `H1`。

## 属性

| 字段 | 类型/单位 | 说明 |
| --- | --- | --- |
| `path`, `typeId`, `state` | 字符串、整数、字符串 | 拟合路径、SDE 类型、`offline/online/active/overload` 等状态。 |
| `active`, `target`, `overload` | 布尔、ID/`null`、布尔 | 观察到的运行/目标/过载状态；目标受可见性过滤。 |
| `desiredActive` | 布尔 | 当前运行意图；停用请求立即清除此值，不等于已支付周期是否完成。 |
| `autoRepeat` | 布尔 | 独立的自动重复开关；初始为 `true`，激活不重置它。 |
| `cycling` | 布尔 | 当前存在尚未结束的已支付周期；资源不足的重试等待不算周期。 |
| `deactivating` | 布尔 | `cycling && (!desiredActive || !autoRepeat)`，当前周期结束后停止。 |
| `charge`, `charges` | 整数/`null` | 弹种 ID 与装填数量；不可用为 `null`。 |
| `cycleStartUs`, `cycleUs` | 微秒/`null` | 已支付周期的开始时刻与周期长度；非 `cycling` 时开始时刻为 `null`。 |
| `heat`, `damaged` | `number \| null` | 当前未模拟热量/热损伤，为 `null`；不是 `false` 或 0。 |
| `blocked` | 字符串/`null` | 最近机制阻塞原因，不是同步动作返回码的完整替代。 |

兼容包装器把 `reload` 位置用作命令方法，因此底层 `ReplayReload` 状态对象不以同名属性公开；
完整装填观察形状随 #535 迁移。以上运行字段只公开给己方；敌方 `modules` 仍为 `null`。

## `activate(target?: Ship | string): number`

登记模块运行意图。给目标时必须已经在 tick 开始的 `ship.locks` 中且仍可见；
本 tick 的 `lockTarget()` 不会让紧接着的激活立即通过。无目标模块省略参数。
返回 `OK`、`ERR_NOT_OWNER`、`ERR_INVALID_TARGET`、`ERR_BUSY` 或 `ERR_UNSUPPORTED`。
实际支付、射程、弹药、命中等机制可能在提交后拒绝，不能自行预扣资源。
激活可撤回尚未到周期末的停用意图，不重新支付或重启该周期，也不修改 `autoRepeat`。
`autoRepeat=false` 时，后续显式激活只运行一个新周期，不会把开关改回 `true`。

```js
const gun = ship.modules?.[0];
if (gun) console.log(gun.activate(target));
```

## `deactivate(): number`

登记停用意图。返回 `OK`、`ERR_NOT_OWNER`、`ERR_BUSY` 或 `ERR_UNSUPPORTED`。
在已准入的普通炮台/导弹、本地/远程装甲与护盾维修、中和/吸能/注电、ECM、感应抑阻、
追踪干扰、跃迁扰断、网子、标记与远程电容传输中，停用先清除 `desiredActive`，
保留当前已支付周期及目标，周期结束后停止，不再支付下一周期；周期末装甲维修仍交付。
恰好周期末收到的停用先于下一次激活生效；晚于该边界则保留已经开始的新周期。
没有已支付周期时立即停止。毁灭、停靠等实体清理仍立即生效，不等待周期末。

```js
ship.modules?.[0]?.deactivate();
```

## 未支持的已注入入口

| 当前签名 | 返回值 | 示例 |
| --- | --- | --- |
| `setOverload(): -100` | 恒为 `ERR_UNSUPPORTED`，尚不消费布尔参数。 | `console.log(gun.setOverload())` |
| `reload(): -100` | 恒为 `ERR_UNSUPPORTED`，尚不消费弹种参数。 | `console.log(gun.reload())` |

同模块运行槽最后一次成功调用覆盖前一次；失败调用不覆盖成功意图。
过载、弹药的批准接口不是运行槽别名，未来必须分别接通，见 [设计](design.md)。
独立重复配置已经由 Host `setAutoRepeat` 命令实现；本兼容模块对象尚无同名方法。
批准的 `ship.deactivate(address)` 与 `ship.setAutoRepeat(address, enabled)` 只返回
`ERR_UNSUPPORTED`，完整槽位/组寻址与独立意图槽接线由 #638 跟进，不把这些入口算作已接通。
