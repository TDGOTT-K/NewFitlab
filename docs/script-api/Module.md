# Module（只读槽位描述）

`ship.modules` 是己方只读槽位表，例如 `ship.modules.H1`。H/M/L 为 1..8，R 为 1..3；
空槽不补位、不压缩。命令在 ship 上调用，不保留模块对象方法或数组索引别名。

## 属性

| 字段 | 类型/单位 | 说明 |
| --- | --- | --- |
| `slot`, `typeId`, `state` | 字符串、整数、字符串 | HUD 槽名、SDE 类型、`offline/online/active/overload` 等状态。 |
| `active`, `target` | 布尔、ID/`null` | 观察到的运行/目标状态；目标受可见性过滤。 |
| `overload`, `overloadApplied` | 布尔/`null` | 请求过载与实际应用过载分开；无来源适配器时为 `null`。 |
| `burnedOut`, `hitpoints`, `capacity`, `canOverload` | 布尔/`null`、点数/`null`、布尔 | 耐久/烧毁与来源支持资格分开。 |
| `desiredActive` | 布尔 | 当前运行意图；停用请求立即清除此值，不等于已支付周期是否完成。 |
| `autoRepeat` | 布尔 | 独立的自动重复开关；初始为 `true`，激活不重置它。 |
| `cycling` | 布尔 | 当前存在尚未结束的已支付周期；资源不足的重试等待不算周期。 |
| `deactivating` | 布尔 | `cycling && (!desiredActive || !autoRepeat)`，当前周期结束后停止。 |
| `charge`, `charges` | 整数/`null` | 弹种 ID 与装填数量；不可用为 `null`。 |
| `canReload` | 布尔 | 当前槽有准入的常规炮台/导弹 reload owner；不表示库存足够或当前可执行。 |
| `cycleStartUs`, `cycleUs` | 微秒/`null` | 已支付周期的开始时刻与周期长度；非 `cycling` 时开始时刻为 `null`。 |
| `heat`, `damaged` | `number \| null` | 模块温度仍为 `null`；支持热机制时损坏比例为 `1-hitpoints/capacity`。 |
| `blocked` | 字符串/`null` | 最近机制阻塞原因，不是同步动作返回码的完整替代。 |

`reload` 是只读的 `{startUs,endUs,chargeTypeId}` 或 `null`，不是装填命令。
以上运行字段只公开给己方；敌方 `modules` 仍为 `null`。

## `ship.activate(address, target?): number`

登记模块运行意图。给目标时必须已经在 tick 开始的 `ship.locks` 中且仍可见；
本 tick 的 `lockTarget()` 不会让紧接着的激活立即通过。无目标模块省略参数。
返回 `OK`、`ERR_NOT_OWNER`、`ERR_INVALID_TARGET`、`ERR_BUSY` 或 `ERR_UNSUPPORTED`。
实际支付、射程、弹药、命中等机制可能在提交后拒绝，不能自行预扣资源。
激活可撤回尚未到周期末的停用意图，不重新支付或重启该周期，也不修改 `autoRepeat`。
`autoRepeat=false` 时，后续显式激活只运行一个新周期，不会把开关改回 `true`。

```js
if (ship.modules?.H1) console.log(ship.activate('H1', target));
```

## `ship.deactivate(address): number`

登记停用意图。返回 `OK`、`ERR_NOT_OWNER`、`ERR_BUSY` 或 `ERR_UNSUPPORTED`。
在已准入的普通炮台/导弹、本地/远程装甲与护盾维修、中和/吸能/注电、ECM、感应抑阻、
追踪干扰、跃迁扰断、网子、标记与远程电容传输中，停用先清除 `desiredActive`，
保留当前已支付周期及目标，周期结束后停止，不再支付下一周期；周期末装甲维修仍交付。
恰好周期末收到的停用先于下一次激活生效；晚于该边界则保留已经开始的新周期。
没有已支付周期时立即停止。毁灭、停靠等实体清理仍立即生效，不等待周期末。

```js
ship.deactivate('H1');
```

## `ship.setAutoRepeat(address, enabled): number`

只写独立自动重复配置槽。关闭后让当前已支付周期完成；激活不重置此开关。
返回 `OK`、`ERR_NOT_OWNER`、`ERR_BUSY`、`ERR_INVALID_ARGS` 或 `ERR_UNSUPPORTED`。
合法但无装备、无准入周期的槽位和 G 组地址返回 `ERR_UNSUPPORTED`，不伪造组命令。
非法槽名或非布尔 enabled 返回 `ERR_INVALID_ARGS`。

同模块运行槽最后一次成功调用覆盖前一次；失败调用不覆盖成功意图。
过载、弹药的批准接口不是运行槽别名，见 [设计](design.md)。

## `ship.reload(address, chargeType): number`

#940 仅接通已准入普通炮台/导弹的**当前弹种**，不切换弹种，不支持注电、无人机、武器组或新家族。
`chargeType` 是正整数 SDE type ID（最大 2147483647），必须等于 `ship.modules[address].charge`。
返回 `OK`、`ERR_NOT_OWNER`、`ERR_BUSY`、`ERR_INVALID_ARGS` 或 `ERR_UNSUPPORTED`。
非法槽名/弹种参数返回 `ERR_INVALID_ARGS`；G 组、空槽、无 reload owner 或不同弹种返回 `ERR_UNSUPPORTED`。
只写独立弹药槽，失败不覆盖此前成功意图；同 tick 重复声明合并，观察到同弹种正在装填时返回 `OK` 但不记录新命令，
不重置计时器。空闲且部分装填时仍登记当前弹种的 reload；完成后再次显式调用是新请求。
本地不预扣储备，不改运行、重复或过载意图；满弹仓、无储备、周期中与实际装填中的拒绝、支付、完成和恢复射击
仍由既有 Rules owner 判定，结果从下一快照的 `reload`、`charges` 与己方事件读取。
异步 `commandRejected` 的周期/装填中、满仓、无储备分别映射 `code=-4/-8/-6`；`OK` 不保证机制接受。

公开 `ReplayCommand` 增加可省略的整数 `chargeTypeId`：
`{ship:'a', action:'reload', module:'high:0', chargeTypeId:185}`。
该动作要求当前弹种；缺失/非正整数为 `INVALID_ARGS`，不同弹种/无支持槽为 `UNSUPPORTED_MECHANISM`。
其他动作的旧字段、计时与默认序列化不变；导出/验证重放记录的命令，不重新运行脚本。
保留 C9 #343/#344 的离线参考；本次公开/脚本/回放控制是接线与确定性回归，不冒充新原生参考。

```js
if (ship.modules?.H1?.canReload) ship.reload('H1', ship.modules.H1.charge);
```

## `ship.setOverload(address, enabled): number`

只写独立过载槽，同 tick 最后成功调用获胜；重复相同状态不重启周期。已准入普通炮台、导弹、
本地/远程盾甲维修、neut/nos/注电/远程电容及 EWAR 支持（注电由 #725/#761 接通）。
#726 已支持普通甲/结构容量邻居烧毁的同架热源：装甲保留绝对剩余量并裁剪，结构保留绝对损伤，耗尽则毁灭。
结构规则来自已发布自动判定，不是原生结构捕获；不扩展其他动作准入。受支持离线源（含注电）返回 `ERR_MODULE_OFFLINE=-103`。
非法地址/非布尔值返回 `ERR_INVALID_ARGS`；
权限优先，非己方返回 `ERR_NOT_OWNER`。已烧毁模块（含注电）的开/关过载及激活均返回 `ERR_MODULE_BURNED_OUT=-104`。
空闲时立即采用请求；已支付周期结束前保留应用状态、周期参数和热生成，周期末应用新请求。
`ship.heat.high/mid/low` 是架热比例，在线高/中/低槽邻居即使未激活也可能受热损伤。
模块温度没有受支持机制，保持 null；无热机制的架热和损伤保持不可用。敌方仍不可读模块和架热。
共享付费周期热生命周期沿用 #634/#719 已接受的冻结运行期证据，ARCH12.1(3) 中等置信度。
注电来源资格与拟合过载周期采用[既有 Pyfa/SDE 判定](https://github.com/TDGOTT-K/NewFitlab/issues/725#issuecomment-6333093467)，
并复用该共享生命周期，不声称注电专属原生捕获或服务器事件认证。冻结捕获来源 `combat-heat-source-injector`
仍未支持；编写的生命周期 fixture 不是原生证据，不新增原生 fixture、参考或通过信用。
