# console

记录该 owner 当前 tick 的日志，不直接输出到系统终端。

| 签名 | 返回值 | 示例 |
| --- | --- | --- |
| `log(...args: unknown[]): void` | `undefined` | `console.log('tick', Game.time)` |
| `warn(...args: unknown[]): void` | `undefined` | `console.warn('target lost')` |
| `error(...args: unknown[]): void` | `undefined` | `console.error('activate', code)` |

三者当前行为相同：每个参数用 `String()` 转换，空格连接，登记为一条日志。
不是浏览器开发者工具 API；没有 `%s` 格式替换、对象检查器或额外日志等级。没有动作返回码。
