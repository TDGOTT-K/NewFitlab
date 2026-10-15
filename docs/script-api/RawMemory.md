# RawMemory

`RawMemory` 保存一个不透明字符串，不要求是 JSON。它适合脚本自行选择编码格式。

| 方法 | 返回值 | 说明 |
| --- | --- | --- |
| `get()` | `string` | 返回本 tick 开始时的原始字符串，或上一次提交的字符串。 |
| `set(value)` | `void` | 设置本 tick 要提交的字符串；参数不是字符串时抛出 `TypeError`。 |

```js
const state = JSON.parse(RawMemory.get() || '{}');
state.lastTick = Game.time;
RawMemory.set(JSON.stringify(state));
```

同一 tick 多次 `set` 时以最后一次为准，并优先于 `Memory` 的自动序列化。
