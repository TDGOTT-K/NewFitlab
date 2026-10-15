# RoomPosition 等价物

NewFitlab 使用连续三维米制坐标，而不是 Screeps 的房间格子。`x`、`y`、`z` 是只读米数。

### `getRangeTo(target)`

返回当前位置到 `RoomPosition` 或 `Ship` 的欧氏距离（米）。

### `findInRange(type, range)`

按 `System.find(type)` 的可见性过滤，并返回距离不超过 `range` 米的舰船。

```js
const nearby = ship.pos.findInRange(FIND_HOSTILE_SHIPS, 10_000);
const distance = ship.pos.getRangeTo(nearby[0]);
```
