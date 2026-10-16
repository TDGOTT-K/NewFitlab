# Module（当前兼容对象）

`ship.modules` 是己方只读模块数组，模块按 `path`（例如 `high:0`）标识。
这是 #535 迁移前的形状，不是长期 HUD 槽位寻址；不得把数组索引视为 `H1`。

## 属性

| 字段 | 类型/单位 | 说明 |
| --- | --- | --- |
| `path`, `typeId`, `state` | 字符串、整数、字符串 | 拟合路径、SDE 类型、`offline/online/active/overload` 等状态。 |
| `active`, `target`, `overload` | 布尔、ID/`null`、布尔 | 观察到的运行/目标/过载状态；目标受可见性过滤。 |
| `charge`, `charges` | 整数/`null` | 弹种 ID 与装填数量；不可用为 `null`。 |
| `cycleStartUs`, `cycleUs` | 微秒/`null` | 周期开始时刻与周期长度。 |
| `heat`, `damaged` | `number \| null` | 当前未模拟热量/热损伤，为 `null`；不是 `false` 或 0。 |
| `blocked` | 字符串/`null` | 最近机制阻塞原因，不是同步动作返回码的完整替代。 |

兼容包装器把 `reload` 位置用作命令方法，因此底层 `ReplayReload` 状态对象不以同名属性公开；
完整装填观察形状随 #535 迁移。当前也没有单独的 `desiredActive/cycling/deactivating` 字段。

## `activate(target?: Ship | string): number`

登记模块运行意图。给目标时必须已经在 tick 开始的 `ship.locks` 中且仍可见；
本 tick 的 `lockTarget()` 不会让紧接着的激活立即通过。无目标模块省略参数。
返回 `OK`、`ERR_NOT_OWNER`、`ERR_INVALID_TARGET`、`ERR_BUSY` 或 `ERR_UNSUPPORTED`。
实际支付、射程、弹药、命中等机制可能在提交后拒绝，不能自行预扣资源。

```js
const gun = ship.modules?.[0];
if (gun) console.log(gun.activate(target));
```

## `deactivate(): number`

登记停用意图。返回 `OK`、`ERR_NOT_OWNER`、`ERR_BUSY` 或 `ERR_UNSUPPORTED`。
当前底层停用并非所有模块都满足批准设计的“周期末停止”语义，不能承诺保留完整已支付周期。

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
