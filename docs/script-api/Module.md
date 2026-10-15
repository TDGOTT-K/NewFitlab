# Module

`ship.modules` 是只读模块快照数组。模块包含 `path`、`typeId`、`state`、`active`、`target`、
`charge`、`charges`、周期和阻塞字段；`heat`/`damaged` 在热量机制未实现时不可用。

| 方法 | 签名与返回值 | 说明 |
| --- | --- | --- |
| `activate(target?: Ship \| string): number` | `OK`、`ERR_NOT_OWNER`、`ERR_INVALID_TARGET`、`ERR_BUSY` 或 `ERR_UNSUPPORTED` | 登记激活意图；目标必须是已锁定且可见目标。无目标模块可省略参数。 |
| `deactivate(): number` | `OK`、`ERR_NOT_OWNER`、`ERR_BUSY` 或 `ERR_UNSUPPORTED` | 登记停用意图。 |
| `setOverload(): -100` | `ERR_UNSUPPORTED` | 入口已注入；过载热量和运行期开关尚未接通。 |
| `reload(): -100` | `ERR_UNSUPPORTED` | 入口已注入；脚本换弹尚未接通。 |

```js
const gun = ship.modules?.[0];
if (gun && gun.state !== 'offline') gun.activate(target);
```

同一模块同一 tick 的后一次成功意图覆盖前一次；返回错误的调用不会覆盖成功意图。
