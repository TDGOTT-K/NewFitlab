# Game.cpu

所有字段只读；所有者的多艘舰船共用同一额度。

| 属性 | 单位 | 当前值/语义 |
| --- | --- | --- |
| `limit` | 校准毫秒 | 基础额度 `20`。 |
| `tickLimit` | 校准毫秒 | tick 开始计算 `min(100, 20 + bucket)`。 |
| `bucket` | 校准毫秒 | tick 开始桶余额；初始 `0`，上限 `10000`。 |

## `getUsed(): number`

返回本 tick 已用墙钟乘机器速度系数，包含模块初始化、`loop()` 和 Memory 序列化。
普通数值查询，不返回动作码。结束时桶更新为 `clamp(bucket + limit - used, 0, 10000)`。
这不是可跨机器逐位相同的指令计数器。

```js
console.log(Game.cpu.getUsed(), Game.cpu.tickLimit, Game.cpu.bucket);
```

超时/堆栈资源中止会丢弃本 tick 全部意图与内存提交，按 `tickLimit` 计量；已有动作继续。
普通未捕获异常会记录日志，异常之前的意图和 Memory 仍正常提交；Memory 序列化失败
只保留旧内存，不撤销意图。不要依赖全局对象一定跨 tick 留存。
