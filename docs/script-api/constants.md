# 常量

返回码沿用 Screeps 的数值；`ERR_UNSUPPORTED` 是 NewFitlab 扩展。动作只返回登记结果，
不代表下一 tick 一定成功。

| 常量 | 值 | 含义 |
| --- | ---: | --- |
| `OK` | `0` | 意图已接受。 |
| `ERR_NOT_OWNER` | `-1` | 对象不属于当前 owner。 |
| `ERR_BUSY` | `-4` | 对象当前状态不能接受该意图。 |
| `ERR_NOT_FOUND` | `-5` | 目标或对象不存在。 |
| `ERR_INVALID_TARGET` | `-7` | 目标不可见、失效或不适用。 |
| `ERR_NOT_IN_RANGE` | `-9` | 目标超出动作范围。 |
| `ERR_INVALID_ARGS` | `-10` | 参数类型或范围无效。 |
| `ERR_UNSUPPORTED` | `-100` | API 已注入，但对应机制尚未接通。 |

查询类型常量为 `FIND_SHIPS = 1`、`FIND_MY_SHIPS = 2`、`FIND_HOSTILE_SHIPS = 3`。
