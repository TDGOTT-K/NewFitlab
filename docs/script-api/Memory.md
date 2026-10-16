# Memory

`Memory` 是跨 tick 持久化的 JSON 视图，初始为 `{}`。第一次读取时才解析 `RawMemory`；解析错误会在
访问处抛出。对象可以自由扩展，`ship.memory` 是 `Memory.ships[ship.name]` 的快捷方式。

```js
Memory.counter = (Memory.counter ?? 0) + 1;
const ship = Game.ships.Alpha;
ship.memory.lastSeen = Game.time;
```

脚本没有访问 `Memory` 时不会触发 JSON 解析。tick 结束时若没有调用 `RawMemory.set`，
已解析的 `Memory` 会用 `JSON.stringify` 提交；UTF-8 字符串超过 2 MiB 时本 tick 的内存改动不提交，
先前内存保留，意图仍可提交。脚本资源超时则内存与意图均丢弃。

这里没有方法或动作返回码。可重新赋值 `Memory`，但应保持 JSON 可序列化；循环引用、
不可序列化值和自定义 `toJSON` 抛错会导致提交失败。`Memory.ships[name]` 不随船销毁自动删除。
