# System

`System` 表示一个星系分区。脚本只能查询 owner 当前 tick 的可见实体；当前阶段只有一个
系统，键为 `"0"`。

### `find(type?)` / `overview(type?)`

返回只读 `Ship[]`。`type` 可为 `FIND_SHIPS`、`FIND_MY_SHIPS` 或 `FIND_HOSTILE_SHIPS`，
默认是 `FIND_SHIPS`。`overview` 与 `find` 使用相同可见集合。

```js
const hostiles = Game.ships.Alpha.system.find(FIND_HOSTILE_SHIPS);
for (const ship of hostiles) console.log(ship.name, ship.pos.x);
```
