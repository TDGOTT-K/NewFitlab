# RoomPosition 等价物

脚本的 `ship.pos` 是冻结的连续三维位置对象，`x/y/z: number` 单位为米。
`RoomPosition` 仅是声明类型，不是注入的构造器，不能 `new RoomPosition()`。

## `getRangeTo(target: Vector3 | Ship): number`

返回三维欧氏中心距（米），不是船体表面距。`Vector3` 为 `{x,y,z}`；传 `Ship` 时读取其 `pos`。
只计算已知几何，不是查找 ID 的 API，也不验证目标是否在动作范围内；无效输入可能抛异常。
不返回动作错误码。

```js
const distance = ship.pos.getRangeTo({x: 1000, y: 0, z: 0});
```

## `findInRange(type: FindType, range: number): Ship[]`

从该船 `system.find(type)` 的可见集合筛选中心距 `<= range` 米的对象。
查询可能包含自身，不会暴露隐藏实体；不返回动作码，负范围返回空数组。
当前空间站没有位置；`FIND_STRUCTURES` 在此距离筛选中返回空数组，请用 `system.find` 查询空间站。

```js
const nearby = ship.pos.findInRange(FIND_HOSTILE_SHIPS, 10_000);
for (const other of nearby) console.log(other.name, ship.pos.getRangeTo(other));
```
