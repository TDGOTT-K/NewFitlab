# 场景脚本 API

这是**当前已注入的兼容 API**参考，不是 [#539 批准设计](design.md) 已全部实现的声明。
`Game` / `Memory` / `RawMemory` / CPU 框架不变；模块数组、`module.activate()`、`keepRange`
等旧入口将由 [#535](https://github.com/TDGOTT-K/NewFitlab/issues/535) 迁移到 HUD 槽位 API。
本参考和 `nengine.d.ts` 如实覆盖今天可调用的形状；不要把兼容入口当作长期稳定接口。
批准但尚未注入的接口与“已注入、返回 `ERR_UNSUPPORTED`”明确区分，见 [Ship](Ship.md)。

## 快速开始

每个 owner 有独立 CommonJS 包。创建场景时把下面文件的内容放在对应 owner 的
`scripts[owner]["main.js"]`；owner 必须是场景已声明的 team。为己方装配在线炮台及兼容弹药，
并把一艘目标船放在同一可见 grid。完整文件可下载为 [main.js](main.js)。

```js
// main.js -- 当前兼容 API；#535 接通 HUD API 后按 Ship.md 迁移。
module.exports.loop = () => {
  Memory.ticks = (Memory.ticks ?? 0) + 1;
  for (const ship of Object.values(Game.ships)) {
    const target = ship.system.find(FIND_HOSTILE_SHIPS)
      .sort((a, b) => ship.pos.getRangeTo(a) - ship.pos.getRangeTo(b))[0];
    if (!target) continue;
    ship.memory.target = target.id;
    ship.lockTarget(target);
    ship.approach(target);
    // 首次调用可能尚未锁定；后续 tick 锁定完成后才接受激活。
    for (const module of ship.modules ?? []) module.activate(target);
  }
};
```

同一 bundle 的辅助文件通过 `require('./helper')` 加载；不能加载包外文件。
`module`、`exports`、`require` 是每个模块的局部参数，不是全局注入对象。

动作返回 `OK` 只表示意图登记，快照不会立刻改变。命令是持续状态切换：相同请求不会重置
锁定计时、模块周期或机动；同槽最后一次成功调用获胜，失败调用不覆盖已有成功请求。
后续 tick 从 `Game` 和 `Game.events` 观察结果。全局变量/模块缓存可能随 isolate 重建而丢失；
持久状态放在 `Memory`。

## 参考页

- [Game](Game.md)：时钟、对象查询、事件。
- [Memory](Memory.md)、[RawMemory](RawMemory.md)：持久状态与提交规则。
- [Ship](Ship.md)、[Module](Module.md)：当前兼容命令与观察字段。
- [System](System.md)、[RoomPosition](RoomPosition.md)：可见实体、三维位置与距离。
- [CPU](CPU.md)、[console](console.md)、[constants](constants.md)。
- [nengine.d.ts](nengine.d.ts)：编辑器声明；TypeScript 项目使用 `lib: ["ES2022"]`，不引入 DOM/Node 宿主类型。

## 运行边界与维护

没有文件、网络、子进程或定时器。`performance`、`Atomics`、`WebAssembly` 为 `undefined`。
`Date.now()` 和无参数 `new Date()` 使用 `Game.time * 1000`；`Math.random()` 来自场景种子流。
标准 JavaScript 对象沿用 ECMAScript 声明，脚本专属全局见 `.d.ts`。
其中 `Atomics`/`WebAssembly` 是被禁用的标准全局，不是可用脚本接口；TypeScript 的标准库
可能仍识别它们，不能因为编辑器补全就使用被禁用的宿主能力。

`./ne.ps1 ci` 的 `Declarations_match_live_owner_globals_properties_and_observation_shapes` 测试
在真实 `ScenarioScript` isolate 内枚举全局和嵌套字段，并读取实际 owner 的观察快照。
比对包括键集合、方法/数据种类、可观察值类型、常量值和方法 arity；负向测试证明删字段、
改类型/常量、增删方法都会失败。类型检查只覆盖实际采样状态，不声称证明所有运行期返回值。
发布的 `main.js` 同样在场景中验证锁定、接近、开火、Memory 和回放。
API 增长时，必须在同一 PR 更新本参考、`.d.ts` 和必要的采样状态；不要更新预期来掩盖错误。
