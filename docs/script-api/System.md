# System

`System` 是星系分区的查询对象；`id: string` 当前为 `"0"`。
所有查询只读取 owner 当前 tick 的可见集合，不是全知查询。

## `find(type?: FindType): (Ship | Station)[]`

默认 `FIND_SHIPS`。按 [FIND 常量](constants.md) 筛选当前可见、存活且 `kind === 'ship'` 的对象。
`FIND_MY_SHIPS` 为 `my`，`FIND_HOSTILE_SHIPS` 只是 `!my`，没有额外友军/中立站队含义。
`FIND_STRUCTURES` 则返回场景已配置的空间站（`Station`），不是舰船；停靠舰船不在存活舰船查询中。
返回新数组；可以排序数组，但元素是只读快照。查询不返回动作码；不支持的 type 当前得到空数组。
声明按查询类型重载：默认及三个舰船常量返回 `Ship[]`，`FIND_STRUCTURES` 返回 `Station[]`；
仅在传入尚未收窄的 `FindType` 时返回联合数组。

```js
const enemies = Game.ships.Alpha.system.find(FIND_HOSTILE_SHIPS);
```

## `overview(type?: FindType): (Ship | Station)[]`

当前是 `find` 的兼容别名，集合/顺序/字段相同，**不会按距离排序**，也没有 `from/preset` 参数。
批准设计的相对观察原点、距离排序和预设过滤由 #535 后续接通，不能用旧名字宣称实现完成。

```js
for (const entity of Game.systems['0'].overview(FIND_MY_SHIPS)) console.log(entity.name);
```
