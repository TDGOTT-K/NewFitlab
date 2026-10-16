# RawMemory

`RawMemory` 保存一个不透明字符串，不要求是 JSON。它适合脚本自行选择编码格式。

| 方法 | 返回值 | 说明 |
| --- | --- | --- |
| `get(): string` | 当前字符串 | 若本 tick 已 `set`，返回刚设置的值；否则是上次持久值，初始 `"{}"`。 |
| `set(value: string): void` | `undefined` | 设置本 tick 要提交的字符串；参数不是字符串时抛出 `TypeError`。 |

```js
const state = JSON.parse(RawMemory.get() || '{}');
state.lastTick = Game.time;
RawMemory.set(JSON.stringify(state));
```

同一 tick 多次 `set` 时以最后一次为准，并优先于 `Memory` 的自动序列化。
`set` 不让已经解析过的 `Memory` 重新解析；不要假设两者在 tick 中途同步。
持久化字符串 UTF-8 上限 2 MiB，超限保留旧内存。两方法不返回动作码。
