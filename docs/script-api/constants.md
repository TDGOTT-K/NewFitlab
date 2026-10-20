# 常量

返回码沿用 Screeps 的数值；`ERR_UNSUPPORTED` 是 NewFitlab 扩展。动作只返回登记结果，
不代表下一 tick 一定成功。

| 常量 | 值 | 含义 |
| --- | ---: | --- |
| `OK` | `0` | 意图已接受。 |
| `ERR_NOT_OWNER` | `-1` | 对象不属于当前 owner。 |
| `ERR_BUSY` | `-4` | 对象当前状态不能接受该意图。 |
| `ERR_NOT_FOUND` | `-5` | 找不到请求资源；当前注入但常规命令未使用，目标不可见统一是 `ERR_INVALID_TARGET`。 |
| `ERR_NOT_ENOUGH_RESOURCES` | `-6` | 运行期跃迁支付不足的后续 `warpFailed` 事件。 |
| `ERR_INVALID_TARGET` | `-7` | 目标不可见、失效或不适用。 |
| `ERR_FULL` | `-8` | 锁定与获取已占满本船真实拟合/技能上限。 |
| `ERR_NOT_IN_RANGE` | `-9` | 超出动作范围；当前注入但常规命令未同步返回，不保证 `OK` 就在射程内。 |
| `ERR_INVALID_ARGS` | `-10` | 参数类型或范围无效。 |
| `ERR_UNSUPPORTED` | `-100` | API 已注入，但对应机制尚未接通。 |

查询类型常量为 `FIND_SHIPS = 1`、`FIND_MY_SHIPS = 2`、`FIND_HOSTILE_SHIPS = 3`、
`FIND_STRUCTURES = 4`（已配置空间站）。

```js
const target = ship.system.find(FIND_HOSTILE_SHIPS)[0];
if (target && ship.lockTarget(target) === OK) console.log('lock intent accepted');
```

这里只列实际注入值。批准设计中的其他 Screeps 返回码及 -101..-106 扩展尚未全数注入；
不要引用不存在的全局常量，完整未来含义见 [设计](design.md)。
