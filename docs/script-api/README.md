# 场景脚本 API

脚本是每个 owner 独立运行的 CommonJS 包。入口文件必须导出 `loop`：

```js
// main.js
module.exports.loop = () => {
  const ship = Game.ships.Alpha;
  const target = ship.system.find(FIND_HOSTILE_SHIPS)[0];
  if (!target) return;

  ship.memory.lastTarget = target.id;
  ship.lockTarget(target);
  ship.approach(target);
  for (const module of ship.modules ?? []) module.activate(target);
};
```

动作只登记下一次 tick 要执行的意图；返回 `OK` 不表示已经完成。下一 tick 从 `Game` 和
`Game.events` 读取结果。脚本代码可以放在同一 bundle 的其他 `.js` 文件中，并用
`require('./module')` 加载；不能读取 bundle 外的文件。

`Memory` 是持久 JSON 对象，`RawMemory` 是原始字符串。只需要自定义序列化时使用
`RawMemory`；同一 tick 同时写两者时，以最后一次 `RawMemory.set` 为准。

## 页面

- [Game](Game.md)：时钟、对象查询、星系和 CPU。
- [Memory](Memory.md)：跨 tick 的 JSON 状态。
- [RawMemory](RawMemory.md)：原始字符串存储。
- [Ship](Ship.md)：观察字段、锁定和机动。
- [Module](Module.md)：模块状态及激活。
- [System](System.md)：实体查询。
- [RoomPosition](RoomPosition.md)：三维位置和距离查询。
- [constants](constants.md)：返回码和 `FIND_*` 常量。
- [nengine.d.ts](nengine.d.ts)：TypeScript 声明。

未接通的 EVE 机制仍出现在已注入的入口中，并返回 `ERR_UNSUPPORTED`；不要把 `OK` 当作
机制已实现的证明。
