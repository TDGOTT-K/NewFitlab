# NewFitlab 引擎架构

本文是引擎的唯一设计文档。工作方式和硬规则见 `AGENTS.md`；历史规格和任务记录只在 `main-old` 分支里。

## 1. 目标与范围

- 阶段 1：静态配装。给定配装，算出全部属性、派生数值（DPS、EHP、电容、速度、锁定……）、
  装配问题清单和每个数值的来源解释。
- 阶段 2：单星系战斗，含停靠/出站/补给弹药。100 艘舰船、每个 1 秒 tick 墙钟不超过 1 秒；
  同版本跨机器结果逐位相同。
- 阶段 3：星门、玩家建筑，空间站服务逐步扩展。
- 阶段 4：跨星系战斗，包括拓扑、迁移、感知隔离、到达调度和恢复。
- 阶段 4 之后：脚本对战竞技场优先；更远是持久世界或单机玩家模拟，只有大方向。

阶段 3、4 的玩法细节现在不定，但它们对骨架的要求现在就要落实，见第 7 节。

完成的定义只有一个：`ne check` 的案例通过数（第 9 节）加上性能门槛（第 8 节）。
不用任务卡数、测试数或文档数衡量进度。

## 2. 什么算"对"

参考答案分层，按可信度使用：

| 范围 | 标准答案 | 说明 |
|---|---|---|
| 静态属性和派生数值 | Pyfa（eos）与旧引擎一致的结果 | 两者不一致的案例记为"待判定"，不计通过也不计失败 |
| 战斗机制 | 旧引擎捕获结果，公开公式抽查 | 已知有问题的机制不进标准答案 |
| 确定性 | 本引擎自己的输出哈希 | 同一提交、不同机器必须逐位相同 |

规则：

- 参考只提供"答案"，不提供"写法"。不复刻参考实现的报错顺序、运算结合顺序或内部结构。
- 正确性比较用容差，默认相对误差 1e-9；个别统计量可在 `cases/tolerance.json` 单独放宽并写理由。
- 判定参考谁对，写进 `cases/DEVIATIONS.md`，一行一条：机制、采用哪边、依据。
  真正改变游戏规则理解的条目统一按第 12.1 节：研究证据充分则 `auto-decided` → `ready`，
  可先实施，再交用户复查确认或推翻；用户复查不是实施前的确认门槛，`needs-user` 只用于研究后仍缺证据或输入。
- 旧引擎已知错误的行为，不作为标准答案。
- `ne check` 的参考来源只支持采集生成的 `pyfa` / `legacy`（第 9 节与 `cases/README.md`）。
  公开公式只用于独立抽查和研究证据，不是第三种参考来源，也不能用手算填补参考缺口。

## 3. 分层与依赖

```
NEngine.Data      SDE jsonl → 二进制静态库；JSON 仅用于 Data 导入及 Host/Cli/Mcp 序列化边界
NEngine.Kernel    属性程序、DetMath、事件内核、通用模拟输入准入；不含任何 EVE 名词
NEngine.Dogma     EVE 配装管线（`Dogma/Fit`）：配装 → 实例 → 效果 → 修饰 → 属性程序 → 派生数值
NEngine.World     世界骨架：分区、全局身份、归属与控制、命令、观察、库存、服务作业；与规则无关
NEngine.Rules.Eve 战斗场景准入与战斗模块：电容、防御、运动、锁定、武器、维修、EWAR……
NEngine.Host      EngineSession、CLI、MCP；只做输入输出投影
```

依赖只向下。Kernel 不引用 Data/Dogma/World/Rules；World 只引用 Kernel，规则通过 `IPartitionRules` 接入；
Host 直接引用 Data、Dogma、Kernel 和 Rules.Eve；Rules.Eve 通过 Dogma 的编译结果拿属性，
不自己从静态数据算属性。`NEngine.Admission` 已移除：静态数据归 Data，配装管线归 Dogma，
战斗场景准入归 Rules.Eve，通用模拟输入准入归 Kernel（见第 10 节）。
拟合回放经 Rules.Eve 的 typed `CompileFitted` 准入：机制覆盖、初态、模块/舰体/无人机参数、补给与接收者检查
均在规则层；Host 仅转换协议与投影结果。捕获场景保留各自实验边界，共用拟合参数投影及最终 Ship/Module/Kernel 检查。
## 4. 静态数据（NEngine.Data）

- 来源：官方 SDE jsonl zip，当前锁定 build 3503375，URL 和 sha256 见 `data/source-lock.json`。
- `ne data import` 把 zip 转成一个二进制文件 `.cache/static/<build>.bin`，不进 Git，CI 从 zip 生成。
- 运行时只读这个文件。内容是扁平数组：类型（组、分类、质量、体积、容量、是否发布）、
  类型属性值（CSR）、类型效果（CSR，含 isDefault）、属性定义（默认值、可叠加、单位、上下限）、
  效果（类别、各类属性 ID、已解析成结构体的 modifierInfo）、技能需求、深渊变异范围。
- 只有一个对外接口 `StaticData`：按 ID 取值、按组枚举，零分配。
- 静态库是规则集（第 7 节）的一部分：规则集 = 静态库 + 机制参数 + 覆盖项，引擎只经规则集取数据。
- 测试和运行用同一份完整数据。不再手工维护 SDE 子集夹具，也不做逐文件哈希准入；
  完整性只核 zip 的 sha256 一次。

## 5. 静态配装管线（NEngine.Dogma）

实测（SDE 3503375）：已发布的舰船、装备、弹药、技能、无人机、植入体、子系统、铁骑共 7511 种，
用到 2719 个效果，其中 2595 个（95%）带 `modifierInfo`，由通用编译器处理。
没有 `modifierInfo` 的 124 个里，大部分是槽位标记、`online` 和武器/维修的运行期行为；
真正影响静态数值、需要手写的特殊效果预计只有几十个。

管线：

1. **输入** `FitInput`：舰船；模块（槽位、类型、状态 offline/online/active/overload、弹药）；
   无人机（数量、状态）；植入体；增效剂；技能档案；深渊变异（基础类型 + 变异属性）；
   舰队加成；投射效果（阶段 2）。另提供 EFT 文本导入。
2. **实例**：每个物品一个密集整数索引。舰船、角色固定索引；记录弹药所属模块、物品所属舰船。
3. **效果启用**：只有一条通用规则，按 `effectCategoryID` 和物品状态决定效果是否生效
   （passive 恒生效；online 需在线；active 需激活；overload 需过载；target/area 属阶段 2）。
   技能、植入体、舰船按 passive 处理；已装填弹药的 passive 效果需父模块在线（用户裁决 #349）。
   不为单个效果写启用判断。
4. **修饰编译**：`modifierInfo` 的 (func, domain, 过滤条件) 解析成目标物品集合：
   `ItemModifier`（单个物品）、`LocationModifier`（某位置下全部物品）、`LocationGroupModifier`（按组）、
   `LocationRequiredSkillModifier`/`OwnerRequiredSkillModifier`（按所需技能）。
   domain 取 shipID/charID/itemID/otherID/targetID/structureID。`EffectStopper` 只在运行期起作用。
   每条修饰生成 (来源槽, 目标槽, 运算) 一条边，交给 Kernel 的属性程序。
   运算顺序和叠加惩罚由 Kernel 统一实现；哪些来源受叠加惩罚、属于哪个惩罚组，
   集中在一张 `StackingRules` 表里，由案例校准，不散落在各处。
5. **特殊效果注册表**：`effectId → handler`，每个 handler 只负责往属性程序里加边或公式，
   通常 5～20 行，不做输入校验（SDE 数据的完整性由 Data 层保证）。
   `ne data coverage` 自动生成 `effects-coverage.json`，把每个用到的效果归为：
   通用、已有 handler、运行期行为、标记、缺口。"缺口"列表就是阶段 1 剩余的工作清单。
6. **装配问题** `FitIssues`：槽位/硬点数、CPU/PG/校准、同组同类型上限、改装件尺寸、弹药兼容、
   技能需求、舰船限制。每条带代码、物品、数值和严重性：
   - Error：物理上装不上（没有该槽位、超过同类上限），该物品不参与计算；
   - Warning：资源超限、技能不足，照常计算。
   一次列出全部问题，没有"首个错误"的先后顺序。
   舰体兼容仅采用 SDE 显式 `canFitShipGroup01..20`、`canFitShipType1..12`、`fitsToShipType` 声明，
   类型与组是独立的允许列表，任一匹配即可；离线模块也检查，不兼容子系统不贡献槽位或硬点。
   无显式声明时不从描述、技能或装备类别推断舰体限制；这不是对未声明限制的完整验证。
   同组/同类型拟合上限只采用保留模块显式原始 1544 `maxGroupFitted` /
   2431 `maxTypeFitted` 正值，不用默认值或舰体修饰后的限制。组内声明取最小值；
   同组不同类型（含未声明类型）共享额度，同类型额度独立。按输入顺序保留，离线也计数；
   候选模块检查此前保留模块与自身的声明，接纳后才提交声明和计数；任一上限拒绝时两者均不提交，
   模块及其弹药在创建实例前排除。被拒声明者不限制后续同组类型，此前未声明的同组模块仍计数。
   数量检查紧随物理准入，在占用槽位之前进行；数量拒绝不占槽，后续有效模块可用同一位置。
   锁定 SDE 中数量受限类型均无硬点使用标记，子系统均无数量限制，保留既有硬点与容量准入。
7. **派生数值** `FitStats`：读最终属性的纯函数，算 DPS/齐射、EHP（各伤害类型和全向）、
   维修量与持续坦度、电容稳定性、速度/起跳时间、锁定时间、传感器强度、无人机带宽等。
   每个数值对应案例库里的一个统计量名称。
8. **解释**：属性程序本来就知道每个槽有哪些修饰；解释由它直接导出
   （来源物品、效果、运算、是否受惩罚及惩罚位次），不另写一套解释计算器。
9. **编辑**：改配装就整体重编译，目标 10 ms 以内；暂不做跨编辑增量。

EFT 深渊输入沿用 Pyfa v2.68.0：装备行 `Damage Control II [1]`（也可写结果名
`Abyssal Damage Control [1]`），无人机行 `Hobgoblin II x5 [1]`；尾块三行依次为
`[1] Damage Control II`、`Unstable Damage Control Mutaplasmid`、`cpu 28, ...`。
属性名是 SDE dogma 名，值为未应用技能的原生绝对值；必须完整列出该 mutaplasmid 的属性集。
准入核对 SDE 基础类型/变异质体映射及含端点的 roll 区间，拒绝重复、非有限和越界值，不夹紧。
实例使用结果类型的效果与属性覆盖基础属性，再用 roll 覆盖，最后执行 Dogma。
`mut-*` 案例明确标为 synthetic mutation；缺少真实 roll 的 `kb-*` 不绑定合成数据。
## 6. 战斗运行期（NEngine.Rules.Eve）

- 保留现有事件内核（`Kernel/Runtime`）：模块拥有自己的表，读别人只能经发布的只读 API，
  改别人只能发命令；每个模块自己排定下一次事件，不扫描全部实体。现有六个模块是样板。
- 每艘船带一份由 Dogma 编译好的属性程序和 `AttributeState`。战斗中的属性变化
  （模块激活、过载、EWAR、投射效果）一律表达为 guard 开关或动态修饰，由 `Settle()` 增量重算；
  战斗模块不自己重新推导属性。
- 运动：连续位置/速度，1 秒服务器 tick；按结构数组批量更新，空间查询用网格。
- 无人机、铁骑、导弹是独立实体，不计入"100 舰"。
- 运行时只产出数值和事件；战斗中的解释轨迹按需通过确定性重放生成，不在热路径记录。
- 确定性：超越函数只用 `DetMath`；迭代顺序只用实体索引；不依赖字典或哈希的枚举顺序；
  随机数用场景种子派生的独立流；每个模拟单线程写入，多个模拟之间可以并行。
- 废止旧契约中"算术顺序照抄冻结代码""事件序号按字符串序比较"等规定。
  算术顺序由本引擎自己决定并保持稳定，与旧引擎只做容差比较。

## 7. 后续阶段对骨架的要求

下面这些事后改动代价大，所以现在就按最终形态定；阶段 2 只实现最小版本。

| 决定 | 为什么现在定 | 阶段 2 做到什么程度 |
|---|---|---|
| **世界按星系分区**：每个星系是一个独立模拟，单线程写入；跨星系只在 tick 边界通过消息交接，按固定顺序合并 | 决定实体、时间、快照的组织方式；也是阶段 4 并行和确定性的基础 | 只有一个分区，但 API 都带分区参数 |
| **实体有全局身份**：全局 `GlobalId` 跨分区迁移不变；分区内用现有的 `EntityId`（密集索引 + 代数）存储 | 阶段 4 舰船跨星门迁移；回放和检查点要能认出同一实体 | 分配 `GlobalId`，迭代顺序仍用分区内索引 |
| **"装配体"不只是舰船**：建筑也走同一条配装管线（SDE 里建筑和建筑装备有自己的分类）；星系效果、舰队加成、主权升级等统一作为"修饰来源"实体挂到分区或舰队上 | 阶段 3 的建筑；否则 Dogma 会被写死成"一条船" | `FitInput` 的主体字段叫 hull，不叫 ship；舰队加成按修饰来源实现 |
| **身份、归属、控制分开**：所有者（阵营/角色）、当前控制者（脚本/玩家接管）、关系是三个独立字段 | 阶段 2 已要求手动接管（P01）；阶段 4 感知隔离；竞技场的对战双方 | 三个字段都有；关系先只有敌/友 |
| **命令与观察边界**：脚本和玩家只能发"命令"（意图），只能读"观察"（按阵营视野过滤的快照）；内核不知道脚本存在 | 阶段 2 脚本、阶段 4 感知隔离、竞技场、持久世界都复用同一个边界 | 定义命令和观察接口；视野先只有全知和阵营两种 |
| **物品与库存是一等状态**：库存（物品堆叠）由模块拥有；空间站服务（补给、维修、装配）是带耗时的作业 | 阶段 2 就要停靠补给；阶段 3 服务扩展；远期经济 | 无限供给 + 可配置服务耗时，作为规则集参数 |
| **模拟时间与墙钟分离**：时间是整数微秒；事件驱动，没有事件的分区不推进 | 持久世界里闲置星系不耗算力 | 现有事件内核已满足 |
| **快照按分区和模块组织，带格式版本** | 长期存档跨引擎升级；阶段 4 分区恢复 | 每个模块表带版本号 |
| **规则集是带版本的数据包**：SDE 版本 + 机制参数 + 覆盖项；剧本绑定规则集身份 | 竞技赛季、派生规则、单机玩法；10-01 已定 | 默认 EVE 规则集一个；机制参数集中声明 |

现在明确不做：真实星图拓扑、跨星系寻路 AI、经济/工业/市场、匹配与排名、组织 AI。
它们将来只通过上面这些边界接入，不改战斗公式和配装管线。

检验标准（来自 10-01 讨论）：接入竞技宿主不应重写战斗公式；更换操舰控制来源不应改伤害系统；
增加军团/主权不应让每次属性查询加载整个组织世界；新增机制是单个模块目录内的局部改动。

### 7.1 脚本 API（参照 Screeps）

用户决定（10-10）：脚本系统参照 Screeps，API 风格尽量与 Screeps 一致。只在 EVE 机制或确定性要求
不允许时偏离，偏离项在本节逐条写明；本节没写的细节，默认按 Screeps 文档的行为做。
脚本执行性能优先：脚本 CPU 计量不要求跨机器逐位一致，只要求大致性质跨机器成立（见"CPU 与安全"）。
旧引擎的脚本调度（`docs/specs/mechanisms.json` 的 `script-decisions`）只作调度参考，API 形状以本节为准。

运行模型：

- 语言 JavaScript。玩家代码是一组 CommonJS 模块，`main` 导出 `loop`；`require` 只能加载同一代码包内的模块。
- 每个脚本所有者（第 7 节的"控制者"）一个隔离运行环境。全局变量可以跨 tick 留存但不保证，
  环境随时可能重建（同 Screeps 的 global reset）；持久状态只放 `Memory`。
- 每个 tick：在 tick 边界为每个所有者生成观察快照 → 调用 `loop()` → 提交 `Memory`（规则见下）→ 收集意图。
  所有所有者都基于同一时刻的状态；本 tick 内对象状态不因自己的调用而变化。
  全部脚本结束后，意图按固定顺序（所有者索引、实体索引、调用顺序）交给 World 的命令接口。
- 运行环境在 `NEngine.Scripting`，Kernel 和 Rules 不知道脚本存在（第 7 节边界）。
  各所有者的环境相互独立，可以并行执行；合并顺序固定，所以并行不影响结果。

与 Screeps 一致的部分：

- 全局对象：`Game`、`Memory`、`RawMemory`、`console`，以及 `OK`、`ERR_*`、`FIND_*` 等常量。
- `Game.time`、`Game.getObjectById(id)`、`Game.cpu`；`Game.ships` 按名字索引自己的舰船（对应 `Game.creeps`），
  `Game.structures` 同名。`Game` 里只有该所有者视野内的对象（第 7 节阵营视野），全知只给 Host 调试用。
- 舰船名在同一所有者的存活舰船中必须唯一（同 Screeps 的 creep 名）：场景准入时重名直接拒绝，
  运行中生成舰船时重名返回 `ERR_NAME_EXISTS`（-3）。舰船被摧毁后名字可以复用；
  `Memory.ships[name]` 不会自动清除，和 Screeps 一样由脚本自己清理。
  `ship.id` 是引擎分配的稳定唯一标识，整局不复用，`Game.getObjectById` 用它。
- 动作方法只登记意图，不立即生效：当场只做本地可判断的检查，返回 `OK` 或 `ERR_*`；
  同一对象同类意图在一个 tick 内后调用覆盖前者。执行结果从下一 tick 的观察里读。
  意图的持续语义见下面的"指令是状态切换"（与 Screeps 不同）。
- 返回码沿用 Screeps 的数值（`OK` 0、`ERR_NOT_OWNER` -1、`ERR_BUSY` -4、`ERR_NOT_FOUND` -5、
  `ERR_NOT_ENOUGH_RESOURCES` -6、`ERR_INVALID_TARGET` -7、`ERR_FULL` -8、`ERR_NOT_IN_RANGE` -9、
  `ERR_INVALID_ARGS` -10、`ERR_TIRED` -11）；EVE 特有的错误码从 -100 往下编。
- `RawMemory` 保存原始字符串，内容不限于 JSON（脚本可以自定义序列化）。`Memory` 是它的 JSON 视图：
  - 按需解析：本 tick 第一次读取全局 `Memory` 时才执行 `JSON.parse(RawMemory.get())`，耗时计入脚本 CPU。
    不碰 `Memory` 的脚本不解析，所以 `RawMemory` 里放非 JSON 字符串不会出错；解析失败在访问处抛给脚本。
  - 提交：本 tick 调用过 `RawMemory.set(s)` 时，以最后一次 `set` 的值为准，不再序列化 `Memory`；
    否则若本 tick 解析过 `Memory`，提交 `JSON.stringify(Memory)`；两者都没有则原样保留。
  - `ship.memory` 是 `Memory.ships[name]` 的快捷方式，访问它同样触发解析。
  - 提交的字符串上限 2 MB；超限时本 tick 的改动不提交，保留上一 tick 的值。
- `Game.cpu` 的 `limit`、`tickLimit`、`bucket`、`getUsed()` 语义同 Screeps。默认 `limit` 20、`bucket` 上限 10000、
  单 tick 上限 `burstLimit`（Screeps 为 500；本引擎随规则集设，见下面"性能"），都是规则集参数（第 7 节）。每 tick 的顺序：
  1. tick 开始时 `tickLimit = min(burstLimit, limit + bucket)`，所以总是 `tickLimit >= limit`；桶空时仍有基础额度 `limit`。
  2. 脚本运行，`getUsed()` 为本 tick 已用量（超时中止时记为 `tickLimit`）。
  3. tick 结束时 `bucket = clamp(bucket + limit - used, 0, 10000)`：没用完的额度存入桶，超出 `limit` 的部分从桶里扣。
  新所有者的初始 `bucket` 是规则集参数（默认 0）。

偏离 Screeps 的部分：

| 项 | Screeps | 本引擎 | 原因 |
|---|---|---|---|
| 空间 | 房间网格，`pos` 是格子 | 连续三维，`pos` 是 `{x, y, z}` 米；`getRangeTo` 返回米；`findInRange(type, 米)` | EVE 机制 |
| 区域 | `Game.rooms`、`creep.room` | `Game.systems`、`ship.system`，`system.find(FIND_*)`；阶段 2 只有一个 | 第 7 节按星系分区 |
| 动作 | 采集、建造、`moveTo` 寻路 | 锁定/解锁、模块激活/停用/过载/换弹、接近、环绕、保持距离、停船、无人机放出/攻击/回收、停靠/出站；具体随 C2–C9 加 | EVE 机制 |
| 模块 | 身体部件 `body` | `ship.modules.H1` 等只读槽位表，`ship.activate('H1',target)` | EVE 有装配和逐模块循环 |
| 指令持续性 | 动作只对当前 tick 有效，移动要每 tick 重发 | 指令切换舰船的持续状态，直到被冲突指令替换（见下） | EVE 机制；性能；可读性 |
| CPU 计量 | 墙钟毫秒 | 同为墙钟，乘以机器速度系数归一（见下） | 跨机器可比 |
| 随机与时间 | `Math.random`、`Date` 是真实的 | `Math.random` 用场景种子派生的每所有者独立流；`Date` 返回模拟时间 | 确定性、可回放 |

指令是状态切换（用户决定 10-10）：

- 接近、环绕、保持距离、停船、跃迁、锁定、模块激活、无人机攻击等指令设置舰船或模块的持续状态。
  下令一次后一直生效，直到同一槽位的冲突指令替换它，或者游戏机制结束它（目标消失、锁定丢失、电容不足、跃迁完成等）。
- 每个指令属于一个槽位，同槽位互斥，不同槽位互不影响，同一 tick 可以各自改变：
  | 槽位 | 状态 | 写入它的指令（同槽位后调用覆盖前者） |
  |---|---|---|
  | 舰船机动 | `{action, target, range}` 或停船 | 接近、环绕、保持距离、朝向目标、停船；跃迁待实现 |
  | 每个模块：运行 | `{active, target}` | `activate(target)`、`deactivate()` |
  | 每个模块：自动重复 | `autoRepeat` 开/关 | `ship.setAutoRepeat(address,bool)`，不由 activate 改写 |
  | 每个模块：过载 | `overload` 开/关 | `setOverload(bool)` |
  | 每个模块：弹药 | 目标弹药类型 | `reload(chargeType)`（换弹期间运行状态按 EVE 机制暂停） |
  | 每个锁定目标 | 锁定/不锁定 | `lockTarget(t)`、`unlockTarget(t)` |
  | 无人机组 | `{order, target}` | 放出、攻击、回收 |

  #690 将己方 `ship.droneGroups['drone:N']` 的 `launch/engage(target)/returnToBay` 接到 #633
  同名公开运行命令；成员身份、组状态/任务/目标、计数与带宽均来自实际运行期并经过所有者过滤。
  组调用按已准入成员顺序执行，保留逐成员结果，不承诺原生原子组语义；脚本不预扣资源。
  当前 `engage` 显式指定目标，活动目标选择仍属 #535 其余切片；`returnAndOrbit` 仍不支持（#636）。

  例如同一 tick 内 `setOverload(true)` 加 `activate(target)` 是两个槽位，都生效。
  新增指令时先归入已有槽位或新增一行；一个指令不能同时写两个槽位。
- 重复下达与当前状态相同的指令是语法糖：返回 `OK`，不产生意图、不进意图流，不改变任何计时
  （例如不会重置环绕相位或模块循环）。判断在 tick 末逐槽位进行：取该槽位本 tick 最后一次调用得到的完整状态，
  与 tick 开始时观察到的该槽位状态比较，相同则丢弃（例如环绕同一目标但距离不同，算不同状态，会产生意图）。脚本作者可以每 tick 声明"想要的状态"，不需要先判断是否已下过令。
- 当前状态在观察里可读：`ship.maneuver`（`{action, target, range}` 或 `null`）、`module.active` / `module.target`、
  `module.overload`、`module.charge`、`ship.locks`、`ship.drones`。机制结束状态时，下一 tick 的观察反映出来，脚本据此决定是否重新下令。
- 超时或异常丢弃意图时，舰船沿用已有状态，这与"死循环只会让该所有者没有新命令"一致。

设计重点：脚本 API 在三者之间平衡，任何新增指令或观察字段都按这三条评审：

1. 性能：意图流只记录状态变化，重复声明在 Scripting 层直接过滤，不跨到 World；观察快照按需构造。
2. 脚本编写难度：允许"每 tick 声明想要的状态"的写法，返回码和观察足以让脚本不必自己记账。
3. 从代码还原策略的难度：一个指令对应一个可读的战术状态（"环绕 X 于 20 km"），不暴露每 tick 推力之类的底层控制；
   回放里的意图流是一串状态变化，能直接读出谁在什么时候改了什么决定。

CPU 与安全：

- 计量用墙钟（同 Screeps），不为确定性牺牲执行速度。`getUsed()` 是本 tick 已用的脚本线程时间，
  乘以机器速度系数：Host 启动时跑固定的 JS 校准负载，得到本机相对参考机的速度比，规则集参数里记参考机。
- 要求的性质是大致的：同一脚本在不同机器上 `getUsed()` 相近（目标 ±20%）；
  明显更重的脚本在任何机器上都用得更多。耗时接近的两个脚本，排序可能随机器和噪声变化，这是接受的。
- 计时与看门狗覆盖该所有者本 tick 执行的全部脚本代码：环境重建后的模块初始化（`require` 顶层代码）、
  `loop()`、以及提交阶段的 `JSON.stringify(Memory)`（它会调用脚本定义的 `toJSON` 和 getter），直到提交完成。
- 本 tick 用量超过 `tickLimit`（含在序列化阶段超时）：中止执行，丢弃本 tick 全部意图，
  `Memory` 和 `RawMemory` 都不提交，按 `tickLimit` 计用量。
  死循环因此只会让该所有者这个 tick 没有新命令，舰船保持上一状态；tick 照常完成。
  中止由看门狗线程在超时后打断脚本（V8 的 `TerminateExecution`），不在脚本里插计数。
- `loop()` 或模块初始化抛出未捕获异常：记录到该所有者的日志，异常前已登记的意图照常生效，`Memory` 按上面的提交规则照常提交。
- 提交阶段异常（例如 `Memory` 有循环引用，`toJSON` 抛错）：记录错误，保留上一 tick 的 `RawMemory`，
  本 tick 已登记的意图照常生效（`loop()` 已正常结束，意图与内存提交互不依赖）。
- 以上任何情况，该所有者的结果都在本 tick 内确定，World 的 tick 照常完成。
- 每个运行环境有堆上限（默认 256 MB）和栈上限；超限按超时处理。
- 没有网络、文件、子进程、定时器；不能从包外加载代码。

执行引擎：V8 嵌入（ClearScript），带 JIT，每个所有者一个 isolate，有堆/栈上限和外部打断。
不用 Jint 这类纯解释器：它们能确定地计数，但慢一到两个数量级。C10 的第一个 issue 用基准确认选型，确认前不定死。

确定性范围：CPU 用墙钟后，同一脚本重跑可能得到不同意图（脚本读 `getUsed()` 分支、或在一台机器上超时）。
所以第 1 节的逐位一致指"给定相同的意图流"：内核和规则层仍逐位一致，脚本层的输出是记录下来的输入。
回放和对局复核读意图流，不重跑脚本；意图流和 `Memory` 每 tick 随回放保存（格式见 8.2：意图流即 `TickRecord.commands`，
`Memory` 按 8.2.7.2 记变更加检查点）。
`Math.random` 仍用场景种子、`Date` 仍返回模拟时间：不影响速度，让不读 CPU 的脚本重跑也一致，便于调试。

性能：100 舰战斗内核的设计目标 0.2 s/tick 不变（第 8 节），剩余约 0.8 s 是所有脚本合计的墙钟目标。
单个所有者的配额（`limit`、`tickLimit`）和这 0.8 s 是两件事，必须由 Host 衔接：

- 预算关系：在 W 个工作线程上并行执行时，一个 tick 的脚本墙钟约为 Σ`used` / W（取决于分配是否均衡），
  且不低于单个所有者的 `used`。所以每 tick 的总耗时受"所有者数 × `tickLimit`"和单个最大 `tickLimit` 两者限制。
- 支持的规格（C10 的设计目标，规则集参数可改）：参考机 8 个工作线程；
  - 竞技场：最多 10 个所有者、每所有者 `limit` 20 → 合计基础额度 200 ms，8 线程下约 25–40 ms；
  - 大战（用户决定 10-10）：同 Screeps，一个所有者控制一个舰队（多舰共享一个环境和一份配额），不是每艘舰一个所有者。
    100 艘舰分属少量所有者时，基础额度合计仍在 0.8 s 内。
  - 每舰一个所有者的玩法（例如 100 个所有者）不在 1 s/tick 目标内；Host 必须降低 `limit` 或放慢 tick 节奏，并在规则集里写明。
- 突发上限：最坏情况是所有所有者同一 tick 都打满 `burstLimit`，脚本墙钟约为 所有者数 × `burstLimit` / W。
  Screeps 的 500 在 10 个所有者、8 线程下约 625 ms，接近 0.8 s 上限；100 个所有者时约 6 s。
  开 1 s/tick 目标的规则集默认取 `burstLimit` 100（用户决定 10-10）；500 只用于不限 tick 节奏的离线/沙盒规则集。
- Host 在规则集加载时检查：`burstLimit` ≤ 脚本预算，且 所有者数 × `burstLimit` / W ≤ 脚本预算（它也覆盖了只用基础额度的情况）。
  不满足时拒绝启动并说明哪一项超了；规则集可以明确声明"不保证 tick 节奏"来跳过检查。
- 运行中的兜底：某个 tick 的脚本墙钟超出预算时（例如机器比参考机慢）不中止脚本，只把该 tick 记为超预算并在基准/日志里报告；
  配额由 `tickLimit` 保证，tick 节奏由上面的加载检查保证。

基准分开报告内核耗时和脚本耗时，并包含满负载场景：每个所有者都用满 `limit`、以及一个所有者打满单 tick 上限，
在参考机上测 tick 墙钟，不只测调用开销和观察快照构造开销。`NEngine.Scripting` 不受 `HotPathAnalyzer` 约束，但观察快照的构造放在 Scripting 层，
内核 tick 零分配不变。

## 8. Host 与性能

- `EngineSession`：`LoadStatic(build)`、`EvaluateFit(FitInput) → FitResult`
  （属性、FitStats、FitIssues、解释）；战斗会话与回放见 8.2（`scenario.*`、combat-replay-v1）。
  CLI 和 MCP 只负责序列化；输出 JSON 的 schema 由 Host 定义，供 EVE-FitLab 使用。
- 性能门槛（CI 每晚跑，超限即失败）：

| 项目 | 门槛 | 设计目标 |
|---|---|---|
| 加载静态库 | 1 s | 0.3 s |
| 稳态单个配装编译 + 求值 | 严格 <10 ms | 2 ms |
| 默认运行时首次配装编译 + 求值 | 严格 <170 ms | — |
| 100 舰战斗，每个 1 s tick | 场景回归墙钟 3 s / 脚本合计 2.4 s | 0.2 s（1 s/tick 目标不变） |
| 战斗热路径每 tick 分配 | 0 | 0 |

按 [#846 的 owner decision](https://github.com/TDGOTT-K/NewFitlab/issues/846)，场景墙钟/脚本合计采用
3000/2400 ms 宽松回归上限，仍保留每个原始值和 median/p95/max，超限仍失败；不再把偶发冷尾延迟当作 1 s 硬门槛。
这是场景回归策略，不改变 native 基准、逐位/确定性检查或玩家 20 ms、watchdog 与 CPU/bucket 记账规则。
准入/所有者上限/舰名功能夹具使用私有 speed=0.01 墙钟余量（初始 20 单位配额对应 2 s），不增加 Step，
不改变首 Step 状态、Memory/回放断言或无限循环的真实超时覆盖；默认 CLI 校准和公共协议不提供该选项。

配装性能按 [#454 的 operator decision](https://github.com/TDGOTT-K/NewFitlab/issues/454) 分为两个硬门槛。
两者都完整计时 `FitCompiler.Compile(...).Evaluate()`；静态库加载、EFT 解析和进程启动不在计时内。
`CompilingAFitIsFast` 连续执行至少 512 次且至少 2000 ms 的真实编译/求值后，单独计时 21 次；
仅丢弃最慢一次，保留均值和最大值都必须严格小于 10 ms，第二个超限样本仍失败，包括周期性 GC。
预热停止条件只看固定工作量与墙钟时间，不看样本是否达标；不延长预热直到通过、不重试测量。
512 次覆盖重复调用，2000 ms 给默认 tiered JIT 后台优化时间；12 个全新默认运行时进程的预定校准批次
在此条件后保留最大值为 0.953–1.541 ms。该经验条件适用于这个固定 All 5 Rifter 工作负载，
不是所有运行时/机器已停止 JIT 的证明；后续测量中的 JIT、GC 与调度延迟仍计入且照常判失败。
无 sleep、强制 GC/清理、tiering/GC 配置变更或保留 runner 窗口。

`FirstFitCompilationMeetsStartupLimit` 无论测试顺序都启动独立 `NEngine.FitBench` 默认运行时进程，
探针固定为 Release 构建；测试项目引用显式构建 Release，Debug/IDE 测试也不复用陈旧 Release 输出。
不预热编译器，计时第一次完整编译/求值；一个超限就失败，没有样本丢弃、均值掩盖或 warn-only。
阈值公式在测量前写入 issue：12 个连续新进程的首次延迟全部保留，最大值乘 1.5，再向上取整到 10 ms。
2026-10-13，TDGOTT Windows / SDK 10.0.401 / runtime 10.0.12 / SDE 3503375 校准首次延迟（ms）：
106.8269, 55.4409, 51.2559, 61.5403, 65.2190, 58.0740, 61.1539, 59.7877, 54.0103, 57.5855, 53.8649, 55.1860。
`ceil(106.8269 * 1.5 / 10) * 10 = 170 ms`，含 50% 预定余量及取整，冻结后另做独立新进程验证。
这是首次编译延迟门槛，不包含 static-load 的独立 1 s 门槛，也不改变稳态 10 ms 或战斗门槛。

`ne ci/test/bench/script-bench/check` 在任何构建、测试或诊断写入前检查工作区、测试结果、系统临时目录
所处分区的可用空间：每卷至少 1 GiB；启用流式诊断的卷另加 2 GiB（合计 3 GiB），同卷角色不重复累加。
2 GiB 是针对 #653 中 1.3 GB 诊断批次的预检余量，不是诊断大小上限或空间预留，不能保证并发写入时不耗尽。
CI 在各项目构建前、测试前后与基准阶段边界复查；命令失败时报告当时容量但保留原失败退出码。
低容量或无法检查时明确失败，打印阶段、目标绝对路径、可用和要求字节数；预检拒绝时不启动诊断采集。
可显式设置 `NENGINE_DIAGNOSTICS_DIR` 将完整诊断放在另一卷；测试结果用 `-Results`，临时目录用系统配置选择。
不自动清理任何数据，不截断/轮转完整流式 trace，不因容量或计时失败重试样本；TRX 解析仍是必过门槛，
空或损坏文件报告其路径、大小与当前容量，不能因 VSTest 控制台显示通过而接受。

### 8.1 UI 静态配装协议 `fit-eval-v1`

Host 的机器可读 JSON Schema 位于 `src/NEngine.Host/Fitting/fit-eval-v1.schema.json`，
使用 JSON Schema 2020-12；`$defs/request` / `$defs/response` 是 `fit.evaluate` 的参数与结果，
不含 JSON-RPC 外壳；`catalogSearchRequest` / `catalogTypeRequest` / `catalogPage` / `catalogTypeInfo`
定义对应目录参数与结果。这是独立于 Dogma 内部类型的 UI 契约，不影响 Kernel API。

启动：`./ne.ps1 serve --stdio`（或已构建的 `NEngine.Cli serve --stdio`）。
仅 stdio，无网络端口。UTF-8，每行一个 JSON-RPC 2.0 消息；stdout 只写响应，构建诊断走 stderr。
进程只加载一次 StaticData（沿用 `NENGINE_STATIC`），每次调用重编译整个配装；`fit.*` 无会话、修订号或 fit hash（`scenario.*` 有会话，见 8.2）。
EOF 正常退出；通知不响应；非空 batch 在一行内处理，全部为通知的 batch 不响应。
请求 ID 为字符串、数字或 null，原样回显。不提供脚本或解释方法；战斗方法见 8.2。

| 方法 | named params | result |
|---|---|---|
| `fit.evaluate` | 下述完整配装对象 | 下述属性、统计量、问题和版本 |
| `catalog.search` | `query=""`, `prefix=true`, 可选 `groupId` / `categoryId`, `publishedOnly=true`, `offset=0`, `limit=50` | `{total,offset,types:[TypeSummary]}` |
| `catalog.type` | `typeId` | `{type:TypeSummary,groupName,rack,attributes,requiredSkills,attributeInfo,slots,hardpoints,metadataStates,acceptedStates,unsupported}` |
| `catalog.charges` | `moduleTypeId`, `publishedOnly=true`, `offset=0`, `limit=50` | 同 search 的分页形状 |
| `engine.info` | 省略或 `{}` | `{schemaVersion,engineVersion,dataBuild,dataSourceSha256,unsupported,categories}` |
| `skills.describe` | `character-skills-v1` 下述等级查询 | 等级、直接先修满足情况；不推导技能点 |
| `skills.admitSnapshot` | `character-skills-v1` 下述完整外部快照 | 调用方来源、原始技能行和可直接作为 `fit.evaluate.skills` 的 `profile` |

`TypeSummary` 为 `{typeId,name,groupId,categoryId,published,names,groupNames,categoryNames}`。
#379 的 additive v1 决定保留 `schemaVersion="fit-eval-v1"` 与所有既有字段；新增字段不替换英文
`name` / `groupName` 或原生数值。三个语言映射分别来自 SDE types/groups/categories 的 `name`，
仅含官方 `en/zh/ja/de/ru/fr`，文本原样保留；缺语言就省略键，不跨语言回退，不合成 zh-TW。
没有 `locale` 参数，全部六种语言一并返回；GUI 可自行用 OpenCC 从 zh 转换繁体。
搜索匹配类型的 `names` 中所有语言（不匹配组或分类名），以及实际存在的 `names.zh` 经 GUI 内容锁定
OpenCC cn→tw 生成的内部繁体 alias（#857；来源/配置/字典指纹见 Host `Fitting/OpenCc/README.md`）。
缺 zh 不生成 alias，空 zh 转换仍为空；不转换其他语言 fallback，不新增顶层 `name` 搜索候选。
原始官方名称/ID/响应字段不变，不传 alias 或新增 locale。直接调用方的 query 不 trim，
使用 `OrdinalIgnoreCase`，默认前缀匹配，
`prefix=false` 为子串匹配；按英文名称（忽略大小写）、typeId 排序。分页 limit 为 1–500，
offset 非负，total 是分页前数量。空搜索可以枚举；默认只返回已发布类型。
alias 与原名按类型做 OR，在 total/分页前参与匹配；同类型只出现一次，过滤和原英文排序不变。
`catalog.search` 的 `groupId` / `categoryId` 各自接受 Int32（-2147483648–2147483647）或 null；
省略/null 不筛该维度，非 null 按 ID 相等筛选，两个维度同时提供时取交集。
负数、0、不存在的正值都是合法过滤值，无匹配则正常空页（保留请求 offset，total=0）；
非整数、Int32 越界和错误类型仍按现有 Host 准入返回 -32602，MCP 为 isError 工具结果。
#859 仅将 discovery 与 schema 元数据对齐已发布的 Host 行为，不扩大后台行为或放宽政策，
不新增运行时拒绝、不改变 typeId 等其他域、名称匹配/排序/分页或游戏数值规则。
`catalog.type` 可按 ID 查看未发布类型；rack 为 low/med/high/rig/sub，SDE 无槽位标记时为 null。
#376 经用户批准沿用 additive `fit-eval-v1`；#393 收紧 Dogma 状态准入，不改变协议形状。
舰体（category 6/65）的 `slots:{high,med,low,rig,sub}` 直接读取原生 14/13/12/1137/1367，
`hardpoints:{turret,launcher}` 读取 102/101，与 Dogma 物理准入共享声明读取。
各值未显式声明时为 null，不使用 SDE 默认值或推断；非舰体两个对象为 null。
只报告裸舰体声明，不求和 T3 子系统贡献；舰体和子系统（32）的 `unsupported` 包含
`subsystem.contributions`，其他类型为空数组。这不是已配装或完整 T3 布局。
模块（7/32/66）的 `metadataStates` 从 Dogma 使用的类型效果元数据派生：基础 offline/online，
存在 Active/Target/Area 类效果时加 active（16 online 效果除外），存在 Overload 类效果时加 overload。
`acceptedStates` 从同一 Dogma 类型效果准入谓词投影，#393 后与 metadataStates 相等，两个字段均保留。
被动模块 active、无过载效果模块 overload 报 Error `MODULE_STATE_UNSUPPORTED`，包含类型与请求状态；
整个模块及其弹药在占用槽位、子系统加成和实例创建之前排除，不自动改为在线，位置诊断独立保留。
GUI 用 metadataStates 决定提供哪些按钮，用 acceptedStates 判断请求可接受。
两个数组按 offline/online/active/overload 顺序；非模块为 null。样本测试验证 metadataStates 为
acceptedStates 子集，并交叉验证实际 Dogma/fit.evaluate 准入（含未支持状态的拒绝）。
标准 EFT 默认 online，仅 `/offline` 指定离线，不自动激活。EFT 调用方可指定 impliedState；
不支持的隐含状态夹为 online，并由 Eft.Result.Warnings 返回 Warning `MODULE_STATE_CLAMPED`，
保留模块及弹药，消息带行号、类型及隐含状态。显式结构化输入仍拒绝，不夹紧。
attributes 仍是属性 ID → 原生数值（原生单位），新增同键集的 `attributeInfo` 为属性 ID →
`{name,displayName,unitId,unit}`：name 是 dogma 内部名，displayName 是 SDE dogmaAttributes.displayName
的上述六语言映射；unitId 未声明时为 null，unit 同为 null，否则为 `{displayName}`，
取 SDE dogmaUnits.displayName。缺显示名的映射为 `{}`，不以内部名、英文或单位名补齐。
requiredSkills 为直接 SDE `{skillTypeId,level}` 数组，
不推断间接需求。charges 只列出 category 8 且符合显式 chargeGroup1..5 的类型，
双方声明 chargeSize 时要求相同。无 chargeGroup 声明返回空列表，不把未知兼容当成支持；
这与 Dogma 的有界不匹配检查共享声明读取，不增加容量等规则。
categories 为 `{categoryId,groups:[{groupId,name,published}]}`，按分类、组 ID 排序，含未发布组；
此既有 engine.info 树仍仅返回分类 ID；本次分类语言映射在 TypeSummary.categoryNames 返回。

完整配装参数示例（裸 Rifter、技能默认 5）：

```json
{"schemaVersion":"fit-eval-v1","hullTypeId":587,"modules":[],"drones":[],
 "implants":[],"boosters":[],"skills":{"defaultLevel":5,"levels":{}},"cargo":[]}
```

模块是 `{rack,index,typeId,state,chargeTypeId?}`，state 为 offline/online/active/overload；
index 从 0 起，保留空槽。无人机组是 `{index,typeId,count,active?}`（active 默认 0）。
implants/boosters 是按输入顺序的 typeId 数组；skills 显式等级以技能 typeId 的十进制字符串为键，
默认和显式等级均为 0–5。cargo 可省略或为 null，非空时是 `{typeId,quantity}` 数组（quantity 正整数），
保持顺序和重复堆叠；传入 `FitInput.Cargo`，不创建 Dogma 实例、不影响统计量。
结果不回显 fit。当前 v1 不接收舰队加成、投射效果或战斗配置。

#870 对模块和无人机选择加入 `mutation:{baseTypeId,mutaplasmidTypeId,rolls:[{attributeId,value}]}`；
普通 DTO 序列化省略 null，默认响应及所有普通数值保持不变。#873 对 SDE
`dynamicItemAttributes.inputOutputMapping.resultingType` 明确列出的结果类型要求完整 mutation；
模块/无人机省略或 null 返回 -32602 `MUTATION_REQUIRED`（含 typeId），offline/在舱也不例外。
不按名称、类别或缺失属性猜测结果类型；其他类型省略/null 仍为普通输入，cargo 不受此限制。
角色/未知类型错误先于此检查；完整对象沿用下述准入，同样适用于共享 FitEvalRequest 的
capacitorUsage/scenario 和 MCP（isError 工具结果的 structuredContent.code 为 -32602）。
mutation 三个字段及 roll 两个字段必填；rolls 为显式列表，不是字典。value 为技能前原生绝对值，
不是倍率或最终属性；准入直接调用既有 `FitMutation.TryCreate`，要求完整属性集，
拒绝重复/多余/缺失/非有限/越界值，包含端点，不夹紧、不补默认值、不猜基础装备。
`typeId` 仍为实际装配类型，必须等于 SDE base/mutaplasmid 映射的结果类型，不是基础类型别名；
不接收额外 resultTypeId。配对/结果身份、属性集、区间失败分别沿用 MUTATION_PAIR/ATTRIBUTE/RANGE，
均返回 -32602；合法输入后的物理装配问题仍是正常 Dogma issues。
实例效果及属性优先级仍按第 5 节，Host/MCP 不重算。cargo 不增加 mutation 输入或 Dogma 用途。
MCP discovery 与 schema 同步；共享 FitEvalRequest 的 capacitorUsage、scenario 准入保留 roll，
但不扩大各自 stability/receipt/complete 或战斗支持范围。旧 Host/严格客户端会拒绝新字段，
GUI 必须先升级固定 Host/schema/DTO；本切片不是完整 GUI 深渊编辑器或 native/E2E 验收。

结果包含 `schemaVersion="fit-eval-v1"`、程序集 informational `engineVersion`、StaticData 的
`dataBuild`、`items`、`stats`、`issues`、`unsupported`。items 是路径 → 属性 ID 字符串 → 最终数值，
包括 ship、char、low:N/med:N/high:N/rig:N/sub:N、模块路径后 `/charge`、drone:N、implant:N、
booster:N 和适用时 mode；技能源没有输出路径。stats 直接投影现有 FitStats 名称和数值（见 cases/README），
不是显示字符串；属性保持 SDE 原生单位，统计量沿用案例单位。issues 为 `{severity,code,path,message}`，
severity 是 warning/error，path 可为 null；物理装配错误仍是正常结果，被拒物品不参与计算。
无电容稳定性、应用伤害或铁骑统计量，unsupported 固定包含 `cap.stability`、`damage.applied`、`fighters`，
不以 0 代替不支持。缺失属性/统计量就是缺失，不推断值；非有限数值确定地返回求值错误。

#850 增加选择加入的 `includeStatInfo:boolean=false`；默认请求不变，响应仍只有原字段。
仅 true 时附加 `statInfo:{statKey:{scale,unitId,unit,provenance:{traits,sourceAttributes}}}`。
MCP `fit.evaluate` 原样投影同一契约。旧 Host 拒绝新参数，旧严格 schema/DTO 拒绝新响应；
消费者必须先升级经过验证的固定 Host/schema/DTO，再选择加入，不是无条件前向兼容。
`scale` 是现有数值的机器尺度 token，不是官方标签或换算因子：tf、MW、count、GJ、s、GJ/s、
HP/s、m/s、m、mm、points、m3、Mbit/s、AU/s、HP、fraction（1=100%，不是百分数100）。
不转换 stats；不把原始属性值交给 GUI 重算。`unitId` 仅声明等价的整个输出 SDE 单位；
`unit` 为上述官方六语 `{displayName}` 或 null。缺少整个单位权威时二者 null（如 HP/s、GJ/s）；
已知单位但缺显示名为 `{displayName:{}}`，官方显式空字符串原样保留，均不伪造翻译。
`traits` 可叠加 direct/derived/scaled/compound/dimensionless；未来非空 token 是不影响数值的注解。
`sourceAttributes:[{attributeId,name,unitId}]` 只是生产者依赖，名称/单位身份来自加载的 SDE，
不是输出单位等价声明或 base 数值替代。复杂总量可为空；来源无单位时 unitId=null。
完整逐键映射在 Host `FitStatMetadata`，对应 Dogma `FitStats/FitHoldStats/FitRepairStats`：
秒输出采用 trueTime123，不用原始毫秒101；抗性输出绝对比例127，不用共振的逆比例108；
speed.max 采用 Speed10（原始37引用 Acceleration11，但数值是速度）；HP 各层对应263/265/9。
校准/最大目标数为无量纲 count，unit=null；传感器为 points120。不存在官方 HP/s/GJ/s 整体标签。
只对实际存在且有已审查映射的 stats 键输出 metadata；未来未知键的数字仍保留，metadata 省略。
整个 statInfo 缺失、缺失键、unit=null、缺语言标签、显式空标签是不同元数据状态，
都不改变原有数字/缺失/Unsupported 语义，也不添加统计量或 GUI 计算公式。

错误遵守 JSON-RPC：解析失败 -32700，无效请求 -32600，未知方法 -32601，无效参数 -32602，
非有限求值 -32000。错误为 `{jsonrpc:"2.0",id,error:{code,message}}`，没有 result。
未知版本、未知字段、缺少必填字段、null 必填值、数字枚举、未知类型 ID 和越界技能等级拒绝。
类型必须匹配输入角色：舰体 category 6/65，模块 7/32/66，弹药 8，无人机组 18/87，技能 16；
植入体和增效剂均为 category 20，以显式 boosterness (1087) 的有无区分（有则为增效剂）。
这只是外部输入角色准入，不推断槽位、容量、舰体兼容或游戏规则；铁骑静态统计仍明确不支持。
其他装配问题交给现有 Dogma；意外引擎故障不吞掉。通知的参数/方法错误不响应。
一行请求例如 `{"jsonrpc":"2.0","id":1,"method":"catalog.search","params":{"query":"Rifter"}}`。
黄金 JSON 与客户端集成测试位于 `tests/fixtures/fit-eval-v1` 和 Engine.Tests 的 FittingRpcTests。

#### 8.1.0a Selected projectile application `turret-application-v1`

#941 aligns all existing static fit projections with fit.evaluate physical admission: excluded items do not
abort the request; admitted items are evaluated and fit issues are returned (average keeps usage.issues).
Malformed schemas/versions/input roles/targets still fail admission. A selected missile input that is physically
excluded returns unavailable/notAdmitted with null source/values; an absent input modulePath is still invalid.
This additive error-to-result compatibility change requires consumers to handle nullable missile source.
Admitted outputs, default fit stats, serializer exactness and domain arithmetic are unchanged.

#906 adds opt-in `fit.turretApplication`, with strict request/response definitions in
`Fitting/turret-application-v1.schema.json`. Request is `{schemaVersion,fit,modulePath,target}`;
fit remains the unchanged fit-eval-v1 object. Target explicitly supplies positive finite
`signatureRadiusMeters`, nonnegative finite `rangeMeters` and `angularSpeedRadPerSecond` (rad/s).
Range is the scalar passed directly to pinned Pyfa's unrestricted range factor: graph surface separation,
not centre-to-centre distance; no radii or angular geometry are inferred. Angular speed is directly supplied.
ModulePath must select an input module. Physical admission issues remain in the response; rejected sources
are `notAdmitted`, inactive sources `inactive`, absent admitted charges `unloaded`, excluded families
`unsupportedFamily`, missing/faulted/invalid final attributes `unavailable`. All have reasons and null aggregates.

Only published category7/group55 conventional projectile turrets with turretFitted42, sole default
projectileFired34, active/overload, and compatible published category8 charges in groups83/372/376 qualify.
Dogma reads final module160/620/54/158/51/64 and charge114/118/117/116, retaining skills/hull/fitting/charge/state
modifiers. Response attributes expose tracking rad/s, signature resolution/optimal/falloff metres, cycle seconds
(51 converted from ms), damage multiplier and charge HP channels. Provenance retains path/attributeId/value
and origin finalAttribute/sdeDefault; only undeclared zero charge channels use explicit SDE defaults.
Tracking is the unchanged reference angular rating at the returned signature resolution (native160 paired
with620, not normalized to a 40m target); attribute160 itself declares no official SDE unit.
Response includes engine/SDE identity, source module/charge/state/default effect, target, assumptions, issues,
hit probability, reference-model mean multiplier and EM/thermal/kinetic/explosive/total expected shot HP and HP/s.
The mean includes wrecking and is not clamped to one; zero falloff is a hard optimal-range boundary.
Under unchanged 12.1(3), the applicable pinned Pyfa graph at 075d5c4585b48de6401cb52f74c679c6f994cf19
is the medium-confidence reference. Capture calls its actual tracking/range/mean/applied-volley functions.
This is statistical initial-cycle expectation before resistances, not a sampled hit, guaranteed volley,
sustainable or whole-ship DPS, or runtime outcome. No missiles/drones/fighters/disintegrator ramp,
lock/payment/reload/exhaustion, target fit/resistances, EWAR or heat evolution. Default fit.evaluate,
its unsupported list, old schemas, stats and runtime turret arithmetic remain unchanged.

#### 8.1.0 自身电容耗用 `capacitor-usage-v1`

#866 新增独立 `fit.capacitorUsage`，参数为 `{schemaVersion:"capacitor-usage-v1",fit:<fit-eval-v1请求>}`。
Host/MCP 共用同一次准入、编译和最终属性，严格 schema 为 `Fitting/capacitor-usage-v1.schema.json`；
引用原 `urn:newfitlab:fit-eval-v1` 的 request/issue 定义。默认 fit.evaluate、catalog、engine.info 不变。
返回 engineVersion/dataBuild/dataSourceSha256，单位为 GJ/activation、s/activation、GJ/s；
modules 每行含 path/typeId/state/status、source 的 effectId/dischargeAttributeId/durationAttributeId、
costGjPerActivation/cycleSeconds/ownUsageGjPerSecond/unavailableReason，以及 issues/unavailableReasons。
`scope=ownModuleActivationOnly`、`cyclePolicy=initialCycleIgnoreReload`，
`activationAssumption=successfulActivationWithSelectedCharge`：假设当前选定弹药下成功激活，
忽略装填时间，不代表有限弹药、支付能力、目标条件、运行期调度或可持续工作。

offline/online 行为 inactive、耗用 0；active/overload 从最终模块属性读取效果声明的耗电与毫秒周期，
周期除 1000 后相除。按冻结 53ac `EveFitting.cs:937-987` 选择唯一 isDefault 效果并只支付一次；
同绑定的非默认效果（如 projectile34/barrage263）不重复计费，不同耗电/周期绑定明确 unavailable。
首批支持效果 4/9/10/27/34/6184/6197/6731；武器需选定弹药，非零再激活延迟、缺失属性/单位、
特殊或未知主动机制明确 unavailable，不猜测、不以 0 填缺口。畸形 schema/版本/字段/输入角色仍返回 -32602。
物理装配排除遵循[共享准入约定](#810a-selected-projectile-application-turret-application-v1)：
不因被排除项的 Dogma Error 拒绝整请求，求值已准入余项并在 issues 返回装配问题。
UNSUPPORTED/ATTRIBUTE_FAULT 或 unavailable 行使 complete=false，totalOwnUsageGjPerSecond=null；
knownOwnUsageSubtotalGjPerSecond 仅累加已知行，不冒充完整负载；完整时总量等于逐模块之和。

效果48为 receiptExcluded，不读注入量为负消耗；NOS 只读本模块最终自身支付，不减目标吸电，
远程传电只计发送者自身支付，不减接收量。Pyfa Effect6197/48 的负 capacitorNeed 是收电建模，
不是本契约的自身支付。固定 Pyfa 初周期对照由 `tools/capture/capacitor_usage.py` 正常采集到
`tests/fixtures/capacitor-usage-v1/pyfa.json`，含技能/舰体/晶体/改装件、状态及收电边界；
合成损坏/歧义测试不是独立参考。此方法没有净回充、稳定百分比、耗尽时间或持续维修结论，
`cap.stability` 仍 unsupported。消费者须显式采用新方法/schema，不将耗用率标成稳定性。

#### 8.1.0b 有界离散电容观测 `capacitor-discrete-v2`

`fit.capacitorDiscrete` 以显式 v2 参数返回 `{schemaVersion,summary,curve}`；嵌套 summary 保留 v1
完整响应及相同一次准入/编译/求值。`capacitor-discrete-v2.schema.json` 定义实际契约；旧 v1 与
默认 fit.evaluate 不变。曲线来自既有六小时自身无弹药负载模型的原始状态，不从平均根、水位或耗尽时间重建。
samples 为 `{timeSeconds,amountGj,phase}`，单位 s/GJ；phase 区分 initial/recharge/beforePayment/
afterPayment/unaffordablePayment，同刻点保留模型顺序。失败支付只报告真实支付前电量，不输出负数或伪造零点。
最多保留前 4096 点，截断只影响观测、不终止模型；status=partial、truncated=true、sampleLimit 明确披露。
coveredThroughSeconds 仅是实际观测前缀终点，不冒充 21600s 完整曲线；周期收敛的回充观测可晚于最后支付时刻。
空负载只有满电初始点，早停后不外推；unsupported 时 samples=null，未知/操作上限/精确零参考边界保留 partial
或 unavailable 及原因。原 3824/3825 窄参考缺口不转化为取整规则。模型、分组、付款/回充顺序、准入、数值及
cap.stability unsupported 不扩展；GUI 只做坐标/单位显示，不能将有界轨迹标成永久稳定或完整战斗模拟。

#### 8.1.0a 条件轻型导弹应用 `missile-application-v1`

#893 独立方法 `fit.missileApplication` 接受 `{schemaVersion:"missile-application-v1",fit:<fit-eval-v1请求>,
modulePath:"high:0",target:{signatureRadiusMeters:40,speedMetersPerSecond:100}}`；两目标值必填，
签名有限正数（m）、速度有限非负数（m/s），是目标绝对速率，不是相对或横向速度。
Host/MCP/schema 共用一次准入与求值；畸形 schema/版本/字段/输入角色、坏目标及不存在于输入模块的路径为 -32602。
物理装配排除遵循[共享准入约定](#810a-selected-projectile-application-turret-application-v1)，求值已准入余项并返回 issues。
选定输入模块若被排除，返回 status=`unavailable`、reason=`notAdmitted`、`source:null`、`values:null`，不报整请求错误。
只选已发布 group509 发射器和 group384 弹药的 active/overload 单一源；T2 弹药、rapid/rocket/heavy/
cruise/torpedo 和其他家族为 unsupported；inactive/unloaded、最终属性缺失/损坏为 unavailable。
不可用时 `values:null` 并给出 reason，不以 0 或基础伤害代替；无整船/部分和字段。
Dogma 从最终 charge654/653/1353、char212、module51 和四伤害通道生产结果，沿用 #147 已裁决的
爆炸 scalar；runtime 两个 Application 入口只委托同一数学，原运算顺序及飞行模型不变。
响应绑定引擎/SDE与模块/弹药身份，回显 target、issues，以及 scope=`selectedLightMissileSource`、
assumption=`successfulImpactBeforeResistances`、cyclePolicy=`initialCycleIgnoreReload`。
available 的 values 给基础四通道/total HP/launch、0..1 applicationFactor、应用四通道/total HP/impact、
cycleSeconds（s/launch）及 appliedDamagePerSecond（HP/s）；后者只是所选源假定每发成功命中的初周期率。
不包含飞行、距离/射程、接触概率、抵达时序、抗性/防御层、EWAR、锁定、支付、热损伤、装填/耗尽或可持续性。
不是目标舰体模拟或战斗接口。普通 fit.evaluate 的默认输出与 `damage.applied` unsupported 保持不变。
严格 schema 位于 `Fitting/missile-application-v1.schema.json`，不改旧参考、容差或 ne check 通过数。

#912 在同一方法上新增显式 opt-in `missile-application-v2`，请求形状不变；v1 仍只支持上述轻型导弹，
其 schema、scope 和数值不变。MCP 发现同时列出两个版本，不推断或默认升级。
v2 的 scope=`selectedConventionalMissileSource`，只增已发布 group507/category7 火箭发射器，
default101/useMissiles（active、duration51、discharge6，无 range/falloff 绑定），以及其声明兼容的
已发布 category8/group387 常规/势力或 group648 Rage/Javelin 火箭（default9、target，launcherGroup137=507）。
仍要求编译的 Missile 输出分类；兼容性来自原始 chargeGroup1..5/chargeSize，不从名称或 launcherSize 推断。
重用全部最终来源、单位、假定成功命中/抗性之前和初周期政策；高级轻型导弹、其他家族及原有排除不扩展。
严格 v2 schema 为 `Fitting/missile-application-v2.schema.json`，普通 fit.evaluate/runtime 均不变。
`tools/capture/rocket_application.py` 在只读 gamedata/内存 saveddata 中调用 unchanged pinned Pyfa 拟合 API，
执行其 verified `application.py::_calcMissileFactor` 原函数，而不是另写参考公式或图表射程推断。
六例覆盖普通/势力/Rage/Javelin、All0/All5 舰体技能、伤害/应用修饰与过载，每例五个显式目标条件。
生成的 `tests/fixtures/missile-application-v2/pyfa.json` 绑定原生源/SDE/输入指纹，提供30项独立拟合应用控制；
它们不增加 ne check 语料通过数，也不重采已有轻型导弹参考。ARCH12.1 与 #147 数学保持不变。

#914 adds opt-in `missile-application-v3` with unchanged DTO fields, SI target conditions/units,
successful-impact/initial-cycle assumptions and `selectedConventionalMissileSource` scope.
It adds published category7/group510 conventional heavy launchers (default101 active, duration51/discharge6,
no range/falloff binding) and published category8/group385 ordinary/faction or group655 Fury/Precision ammunition
(default9 target, launcherGroup137=510). Require compiled Missile output and explicit declared group/size
compatibility; no eligibility by name or inferred launcher size. Advanced support has genuine fitted native controls.
V1 light-only and v2 light/rocket admission, schemas, scopes and numerical results remain unchanged.
`tools/capture/heavy_missile_application.py` reuses the verified native parser/scalar in read-only gamedata/in-memory
saveddata. Six heavy fits cover standard/faction/Fury/Precision, All0/All5 hull/skill/modifier/overload and five targets
each; retain older fixtures without recapture or extra ne-check pass credit. Rapid/heavy-assault/cruise/torpedo,
auto-targeting/bombs/special families and flight/range/arrival/geometry/defense/payment/reload/sustainability remain
excluded. No default-fit, runtime, reference arithmetic or ARCH12.1 changes.

#916 adds explicit `missile-application-v4` on the same method/DTO/scope, preserving v1/v2/v3 schemas,
admission and values. It adds only published category7/group771 heavy-assault launchers and their explicitly
compatible category8/group772 ordinary/faction or group654 Rage/Javelin charges (launcherGroup137=771).
Require unchanged default101 active duration51/discharge6 and default9 target metadata, compiled Missile output
and declared group/size compatibility, not names. Existing final attributes/math/units/issues/null reasons apply.
`tools/capture/heavy_assault_application.py` reuses the pinned native parser/scalar and read-only/in-memory pipeline
for six new HAM fits at five targets (ordinary/faction/Rage/Javelin, All0/All5 hull/skill/modifier/overload).
Earlier controls remain unchanged without recapture or extra ne-check credit; v4 strict schema is adjacent to v3.
Rapid/cruise/torpedo/bomb/auto-targeting/special and flight/arrival/range/geometry/resists/payment/reload/sustainability
remain excluded. Default fit/runtime/ARCH12.1 are unchanged; unsupported-family tests use physically admitted fits.

#918 adds opt-in `missile-application-v5`, preserving v1-v4 schemas/admission/numbers and the same DTO/scope/units.
Only published category7/group506 conventional cruise launchers and explicitly compatible category8/group386
ordinary/faction or group656 Fury/Precision charges (launcherGroup137=506) are added. Require actual default101
active duration51/discharge6 and default9 target metadata, compiled Missile output and declared group/size
compatibility. Existing final attributes, scalar, issues and unavailable/null semantics are reused unchanged.
`tools/capture/cruise_application.py` reuses the verified pinned native parser/scalar with read-only gamedata and
in-memory saveddata. Six Raven fits at five targets cover ordinary/faction/Fury/Precision, All0/All5 hull/skill,
damage/application modifiers and overload; only the new v5 fixture is generated, without extra ne-check credit.
Older controls/default fit/runtime/ARCH12.1 are unchanged. Torpedo/rapid/bomb/auto-targeting/XL/special families
and flight/range/arrival/geometry/resists/payment/reload/finite-ammo/sustainability/combat remain excluded.

#919 adds opt-in `missile-application-v6`, preserving v1-v5 schemas/admission/results and all existing DTO fields.
It adds only published category7/group508 conventional torpedo launchers and compatible category8/group89
ordinary/faction or group657 Rage/Javelin charges (launcherGroup137=508). Require actual default101 active
duration51/discharge6 and default9 target metadata, compiled Missile output and declared group/size compatibility.
Ordinary torpedoes declare chargeGroup3/606; compatibility uses all five existing declaration slots, not names.
Final attributes/math/units/identity/issues/unavailable-null semantics and successful-impact/initial-cycle scope
are unchanged. `tools/capture/torpedo_application.py` uses the pinned native parser/scalar, read-only gamedata and
in-memory saveddata for six new Raven fits at five targets, covering ordinary/faction/Rage/Javelin, All0/All5,
hull/skill/modifier/overload. Earlier controls remain unchanged without recapture or extra ne-check credit.
Rapid/bomb/auto-targeting/XL/special, flight/range/arrival/geometry/resists/payment/reload/finite-ammo/sustainability
and whole-fit/combat remain excluded. Default fit/runtime and ARCH12.1 stay unchanged.

#920 adds opt-in `missile-application-v7`, retaining v1-v6 requests/schemas/families/results and the same DTO/scope.
It adds published category7/group511 rapid-light and group1245 rapid-heavy launchers, actual default101 active
duration51/discharge6, no range/falloff binding, and compiled Missile output. Their compatible category8 charges
are group384/653 ordinary/faction/Fury/Precision light and group385/655 heavy, actual default9 target.
Charge launcherGroup137 declares NORMAL group509/510 respectively, not rapid511/1245. Only these two explicit
rapid branches use that mapping; conventional-family admission is unchanged. Require raw group/size compatibility.
Final fitted damage/explosion/cycle values, units, provenance, target speed, issues and null reasons are unchanged.
`tools/capture/rapid_application.py` generates only twelve new fits/60 controls using the verified pinned native
parser/scalar, read-only gamedata and in-memory saveddata: six Caracal rapid-light and six Raven rapid-heavy,
covering ordinary/faction/Fury/Precision, skills/hull/modifiers/overload and five stationary/fast small/large targets.
The native initial cycle excludes reload; this rate is NOT sustained rapid-launcher or whole-ship DPS. Strict v7
schema preserves the existing constraints. No earlier recapture/ne-check credit, default-fit/runtime/ARCH12.1,
reference/threshold change, magazine/reload/payment/flight/arrival/range/geometry/resists/target-fit/combat work.
Bomb/auto-targeting/XL/rapid-torpedo/special families remain excluded; exclusion fits reach physical admission.

#921 adds opt-in `missile-application-v8` for conventional light launchers with compatible advanced light charges.
V1-v7 retain their conventional advanced-light exclusion and all earlier family/results/schema behavior.
The ordinary/faction light branch is unchanged; only the new group653 branch requires published category7/group509,
actual default101 active duration51/discharge6 with no range/falloff, compiled Missile output, published category8
charge/default9 target with no attribute bindings, declared group/size compatibility and launcherGroup137=509.
The pinned group509 inventory includes civilian32461 without launcherFitted40: it cannot compile Missile output.
`tools/capture/advanced_light_application.py` reuses the pinned native parser/scalar for six new Corax fits/30
controls: Fury/Precision, ordinary/faction, All0/All5, hull/modifiers/overload and existing small/large stationary/fast
targets. Read-only gamedata/in-memory saveddata; no earlier recapture or extra ne-check credit. All other family
mappings, fitted attributes, formula, provenance, SI units, absolute speed and unavailable-null reasons stay intact.
Strict v8 schema and real Host/MCP parity preserve successful-impact/pre-resistance/initial-cycle scope. No default
fit/runtime/ARCH12.1, reference/tolerance/threshold, reload/sustainability, flight/range/arrival/geometry, resists,
target-fit/payment/whole-ship/combat changes; bomb/auto-targeting/XL/special exclusions remain.

#925 adds opt-in `missile-application-v9` on the unchanged DTO, preserving v1-v8 schemas, eligibility and values.
Only compatible published category8/group394 auto-targeting light charges (launcherGroup137=509) on published
category7/group509 conventional light launchers are added. Require compiled Missile output, actual launcher
default101 active duration51/discharge6/no range-falloff and declared chargeGroup/chargeSize compatibility.
FoF charge default104/fofMissileLaunching is ACTIVE with no attribute bindings, not ordinary TARGET9.
Final fitted explosion/damage/cycle attributes, shared scalar, units, identity, issues and unavailable-null reasons
stay unchanged. The explicit target describes a successful impact before resistances, initial cycle ignoring reload;
this is NOT target acquisition/selection/permission or a lock/range/flight/arrival/geometry projection.
`tools/capture/auto_light_application.py` reuses the verified pinned native parser/scalar with read-only gamedata
and in-memory saveddata for six new Corax fits/30 controls: ordinary/Legion light FoF, four damage channels,
All0/All5 hull/skill/application/damage modifiers and overload, small/large stationary/fast targets.
No earlier recapture/ne-check credit, default-fit/runtime/ARCH12.1, reference/tolerance/threshold changes.
Rapid-light FoF, heavy/cruise FoF, bombs/XL/special, resists/target-fit/payment/reload/exhaustion/sustained or whole-fit
output/combat remain excluded. Strict v9 schema and Host/MCP parity preserve all earlier boundaries.

#927 adds explicit opt-in `missile-application-v10` for conventional auto-targeting heavy initial impact only.
V1-v9 schemas/admission/results remain unchanged, including their heavy-FoF exclusion; v9 light FoF is retained.
Add published category7/group510 heavy launchers with compiled Missile output and compatible published
category8/group395 charges (launcherGroup137=510), actual sole default104 ACTIVE/no attribute bindings.
Launchers require sole default101 ACTIVE duration51/discharge6/no range-falloff and declared group/size compatibility.
The pinned inventory has twelve launchers and eight charges; all declare the corresponding explicit group mapping.
Final attributes, shared scalar, DTO fields, units, provenance, issues and unavailable/null reasons are unchanged.
`tools/capture/auto_heavy_application.py` reuses the verified fitted native APIs/scalar and FoF declaration audit,
read-only gamedata/in-memory saveddata for six new Caracal fits/30 controls: ordinary/Legion, four channels,
All0/All5 hull/skill/damage/application modifiers, overload, stationary/fast small/large targets.
No earlier recapture/ne-check credit, default-fit/runtime/ARCH12.1, reference/tolerance/threshold change.
V10 is successful-impact/pre-resistance/initial-cycle, NOT targeting/lock/range/flight/arrival/geometry or resists,
payment/reload/exhaustion/sustainable/whole-ship output. Rapid-heavy FoF/cruise FoF/bombs/XL/special remain excluded.

#929 adds opt-in `missile-application-v11` for conventional cruise FoF successful impact only, preserving every
v1-v10 schema/admission/result, existing light/heavy FoF, default fit and unchanged DTO/math/units/null reasons.
Add published category7/group506 launchers with compiled Missile output and declared-compatible published
category8/group396 charges, launcherGroup137=506. Require sole launcher default101 ACTIVE duration51/discharge6,
no range/falloff, and charge default104 ACTIVE with no attribute bindings; all20 launchers declare chargeGroup2=396.
The eight ordinary/Legion cruise-FoF charges are not admitted by older versions. Strict v11 schema/MCP discovery
does not implicitly upgrade requests. `tools/capture/auto_cruise_application.py` calls the verified unchanged native
fitted APIs/scalar with read-only gamedata/in-memory saveddata, before adapter changes, for six new Raven fits/30
controls: four channels, ordinary/Legion, All0/All5 hull/skills/modifiers/overload and stationary/fast small/large targets.
No older recapture or extra ne-check credit, ARCH12.1/reference/tolerance/threshold changes. This is not acquisition,
selection/lock/range/flight/arrival/resists, payment/reload/exhaustion/sustainable/whole-ship or runtime support;
rapid-FoF/special/XL/bombs and unestablished families remain excluded. Existing provenance/issues are retained.

#930 adds explicit opt-in `missile-application-v12` for rapid-light FoF initial-cycle successful impact only.
V1-v11 schemas/admission/results, conventional light/heavy/cruise FoF, default fit and shared DTO/math remain unchanged.
Require published category7/group511 rapid-light source/default101 ACTIVE duration51/discharge6/no range-falloff,
compiled Missile output, and declared-compatible published category8/group394 LIGHT FoF/default104 ACTIVE
without attribute bindings. All12 pinned rapid-light launchers declare chargeGroup2/605=394; all eight compatible
charges declare NORMAL launcherGroup137=509, not rapid511. Only this new branch explicitly maps511->509;
conventional-family gates are unchanged, and rapid-heavy FoF remains excluded. No implicit version upgrade.
`tools/capture/rapid_auto_light_application.py` calls the verified pinned native fitted APIs/scalar, read-only
gamedata/in-memory saveddata, before adapter changes, for six new Caracal fits/30 controls: rapid I/II, ordinary/Legion,
four channels, All0/All5 hull/skills/damage/application modifiers/overload and stationary/fast small/large targets.
No earlier recapture/ne-check credit, ARCH12.1/reference/tolerance/threshold changes. Final attributes/units/provenance,
fit issues and unavailable/null reasons are retained. This is NOT acquisition/selection/lock/range/flight/arrival,
geometry/resists/payment/reload/exhaustion/sustainable/whole-fit/runtime or unestablished special/XL/bomb support.

#932 adds explicit opt-in `missile-application-v13` for rapid-heavy FoF initial-cycle successful impact only.
V1-v12 contracts/schemas/families/results, default fit, DTO/units/provenance/null reasons and shared math are unchanged.
Require published category7/group1245 rapid-heavy source/default101 ACTIVE duration51/discharge6/no range-falloff,
compiled Missile output, and declared-compatible published category8/group395 HEAVY FoF/default104 ACTIVE
without attribute bindings. All20 pinned rapid-heavy launchers declare chargeGroup2/605=395; all eight compatible
charges declare NORMAL launcherGroup137=510, not rapid1245. Only this new branch explicitly maps1245->510;
conventional-family and rapid-light gates remain unchanged. No implicit version upgrade or unestablished support.
`tools/capture/rapid_auto_heavy_application.py` reuses the verified pinned native fitted APIs/scalar, read-only
gamedata/in-memory saveddata before adapter changes: six new Raven fits/30 controls, rapid I/II, ordinary/Legion,
four channels, All0/All5 hull/skills/damage/application modifiers/overload and stationary/fast small/large targets.
No earlier recapture/ne-check credit, reference/tolerance/threshold or ARCH12.1 changes. This is NOT acquisition,
selection/locking/range/flight/arrival/geometry/resists/payment/reload/exhaustion/sustainable/whole-fit/runtime
or special/XL/bomb support. Existing final-attribute/issue provenance and unsupported/unavailable reasons are retained.

#### 8.1.1 角色技能适配 `character-skills-v1`

#851 增加独立方法及 `Fitting/character-skills-v1.schema.json`，不改既有 fit/catalog 响应。
技能目录仍用 `catalog.search(categoryId=16)`；名称、原始属性（包括 275 skillTimeConstant）和
`requiredSkills` 仍用 `catalog.type`，不新增目录或复制先修树。CLI stdio 与 MCP 使用同一准入。

`skills.describe` 参数 `{schemaVersion:"character-skills-v1",typeIds:[3301],
profile:{levels:{"3301":3},defaultLevel:0}}`。结果含 schemaVersion/engineVersion/dataBuild/dataSourceSha256，
`minLevel:0,maxLevel:5,skillPointSemantics:"notDerived"`，以及按请求顺序的
`skills:[{typeId,level,explicit,skillPoints:null,prerequisites:[{skillTypeId,requiredLevel,actualLevel,met}]}]`。
level/actualLevel 使用原 `SkillProfile.Level`（显式覆盖默认值），explicit 表示该技能有显式键。
prerequisites 仅 SDE 直接需求，未满足不拒绝、不递归、不补齐或降级；本地等级不伪造技能点。

`skills.admitSnapshot` 参数 `{schemaVersion:"character-skills-v1",character:{characterId:90000001,
name:"Synthetic pilot"},provenance:{source:"esi",observedAt:"2026-10-25T00:00:00Z"},complete:true,
skills:[{typeId:3300,trainedLevel:3,effectiveLevel:2,skillPoints:8000}]}`。name 可省略/null，非 null 不得空白；
source 为 esi/file/external，observedAt 必须为有效 ISO8601 秒级时间（可有 1–7 位小数），显式 Z 或时区偏移。
完整性是调用方声明，complete 必须显式 true；空技能数组可表示完整零技能角色，不表示未同步。
结果含同一版本/SDE 身份、原样 character/provenance/skills、verification:"callerReported"、
skillPointSemantics:"reportedOnly" 和 profile（显式等级取 effectiveLevel，defaultLevel 固定 0）。
trained/effective 均为 0–5 整数，effective 不得大于 trained；SP 可省略/null，非 null 为非负 JSON 安全整数。
characterId 是正 JSON 安全整数（上限 9007199254740991）。不从 SP 推等级、不推导 SP、
不声称校验等级-SP 阈值一致性；效果 132 的既有数值处理不变，训练计划/阈值转换不属于此契约。

两方法未知版本/字段、缺必填、必填 null、重复 JSON 成员/技能 ID、非技能/未知类型、越界或错误数值
确定返回 -32602 且没有 result/profile；profile 的键只接受规范十进制 typeId，拒绝 03300/+3300 等别名。
新方法无状态，不读取个人账号、不联网、不接收凭据、不生成当前时间或声称登录/同步成功。
身份、来源和时间仅原样保留调用方声明，不验证账号归属、scope、真实性、完整性或新鲜度；GUI 承担认证、
身份匹配和成功同步记录。失败不替换既有档案。GUI #135 的本地档案继续独立使用原 skills，不依赖本适配。

#### 8.1.2 本地技能点投影 `skill-points-v1`

#854 增加独立 `skills.projectPoints` 及 `Fitting/skill-points-v1.schema.json`，CLI/MCP 共用 Host。
不改 `character-skills-v1`、原 SkillProfile/default/trained/effective、直接先修或 Dogma132。
参数 `{schemaVersion:"skill-points-v1",skills:[{typeId:3300,level:3,reportedSkillPoints:8001}]}`，
skills 必填，最多 2000 个唯一正整数 typeId；level 为 0–5；reportedSkillPoints 可省略/null，
非 null 为非负 JSON 安全整数。只计算显式行，不展开默认等级或先修；不复制 catalog 的名称、rank 或原始属性。

结果含 schema/engine/SDE build+sha 身份、rule 和 `skillPointSemantics:"minimumAtRequestedLevels"`。
rule 显式声明 version=`skill-level-sp-v1`、implementation=`legacy`、revision=`53ac75391ce1673a2fb591e676a351d10ef51c26`、
sourcePath=`src/NEngine.Core/Data/EveSkillPoints.cs` 及原文件 sourceSha256，
sourceUrl=`https://wiki.eveuniversity.org/Skills_and_learning`（原生结果所引规则）、confidence=`medium`、rankAttributeId=275、
rounding=`nearestMidpointAwayFromZero`。依未改 12.1(3) 采用唯一实现（判定 #854）；
Pyfa v2.68.0/075d5c45 的 Skill 只有等级处理，没有 SP 阈值实现，不声称双参考一致或服务器训练认证。
`tools/capture/skill_points.py` 调用未改冻结 CLI，`tests/fixtures/skill-points-v1/legacy.json` 保留
六个等级的真实输出与源/DLL/SDE 指纹；冻结 legacy 仅本地 Git 保留，不伪造 GitHub 源码链接。
已知技能 level0=0；level1..5 取显式 SDE275 的有限 `0<rank<=1000`，按原实现
`Round(250*rank*Pow(2,2.5*(level-1)),AwayFromZero)` 对完整 rank 缩放值取最近整数，非先取整 rank1。

按请求顺序返回 `{typeId,level,thresholds,minimumSkillPoints,unavailableReason,reportedSkillPoints,projectedLevel}`。
thresholds 是按等级索引的六项数组，rank1 为 `[0,250,1414,8000,45255,256000]`；minimumSkillPoints 为选中等级值。
reportedSkillPoints 原样保留；projectedLevel 仅为该 SP 达到的最高阈值等级，不等于 trained/effective，
不校验与所选本地等级一致性；SP 缺失或阈值表不全则 null，超过 level5 的 SP 保留且投影为5。
未知/非技能正 ID：table/minimum/projectedLevel 均 null，原因 unknownSkillType/notASkill；
已知技能缺失/无效275：数组 `[0,null,null,null,null,null]`，原因 missingSkillTimeConstant/invalidSkillTimeConstant，
仅选中 level0 的 minimum 已知为0。不存在用默认值、0 或 rank1 补齐未知阈值。
complete 仅表示选中 minima 全部已知；minimumTotal 为其和，否则 null；knownMinimumSubtotal 仅加已知项。
空选择的和为0，不代表未同步账户为0；这些总计不是账号 SP、实际训练进度或未分配 SP。
未知版本/字段、缺必填、必填 null、重复 JSON 成员/技能 ID、非整数/越界/超过2000行均返回 -32602，无 result。
无状态、无 OAuth/网络/训练队列/时长，不改变 reportedOnly 快照来源，不要求 GUI 实现公式。

#### 8.1.2a 显式本地先修调整 `skill-prerequisites-v1`

#944 adds `skills.adjustPrerequisites` with `Fitting/skill-prerequisites-v1.schema.json`, shared by CLI/MCP.
Dogma `SkillPrerequisites` owns the JSON-free typed adjustment, raw declarations and availability reasons.
Host admits the request/version/SDE identity and projects the typed result into the unchanged wire contract (#958).
Request: `{schemaVersion,dataBuild,dataSourceSha256,typeIds,profile}`. The build/SHA must match loaded SDE;
`profile` is the already-intended caller state with unchanged SkillProfile default/explicit-zero interpretation.
`typeIds` explicitly selects up to2000 unique known skills: a preset sends its selected catalog IDs.
Only positive-effective roots and their reachable positive declarations are evaluated, not unselected dependents.
To check a retained whole local profile, explicitly select all its positive roots; no implicit lowering/cascade.

Return schema/engine/SDE identity, `semantics:"raiseSelectedPrerequisites"`, a separate `profile`, sorted
`raisedSkills:[{typeId,fromLevel,toLevel,wasExplicit}]`, `evaluatedTypeIds`, `unavailable:[{typeId,slot,reason}]`
and `complete`. Keep the original map and default untouched, preserve higher levels and unrelated zeros;
raise an explicit zero only when a reachable declaration requires it, reporting every final increase.
Repeated edges use maximum required level; each skill declaration is read once. Monotonic cycles terminate
at the same fixed point, not a claim of feasible training order. Repeating adjusted input adds no further raises.

Use raw explicit official SDE pairs182/277,183/278,184/279,1285/1286,1289/1287,1290/1288 with verified
requiredSkillN/Level definitions, never normalized RequiredSkills (which substitutes0 for missing levels).
Explicit275 is a conservative skill-Dogma availability marker, not an SP/rank formula or attribute default.
Only in an available sparse declaration does an absent pair mean no declared edge. Missing275/definitions,
one-sided/invalid pairs or unknown/non-skill targets produce diagnostics, not invented absence/completion.
Valid edges may still raise a partial profile; `complete:false` whenever any selected/reachable metadata is
unavailable. Complete is only scoped declaration coverage, never every skill, account or full511-skill credit.
The retained GUI229 old-public helper and captured3302→3300I/11084→3302V support bounded raise-only behavior;
official3503375 declarations are authoritative metadata. No new native oracle or dual-reference claim.

Invalid/stale inputs, duplicate members/root IDs, noncanonical keys, unknown/non-skill input IDs and level
violations return -32602 with no result. Existing character-skills-v1, projectPoints, raw edits, fitting,
snapshots/provenance and all saved/shared/account state are unchanged. This explicit operation never saves.

#### 8.1.3 官方市场分类 `market-taxonomy-v1`

独立 additive 契约，schema 为 `src/NEngine.Host/Fitting/market-taxonomy-v1.schema.json`，
不改变既有 catalog 返回形状、group/category、名称、requiredSkills 或配装数值。
Host stdio 和 MCP 同名方法：

- `catalog.marketGroups({schemaVersion:"market-taxonomy-v1"})` 返回完整官方 graph，无分页，
  `nodes:[{marketGroupId,parentGroupId,names}]` 按市场 ID 升序，包含无成员节点；根 parent 为 null。
  parent 链仅表达 SDE `marketGroups._key/parentGroupID`，names 为原样 en/zh/ja/de/ru/fr，缺语言省略，
  不做 fallback、繁体转换或 faction/图标/GUI 路径推断。
- `catalog.marketMembership({schemaVersion:"market-taxonomy-v1",typeIds:[587,0,2147483647]})`
  返回输入顺序的 `types:[{typeId,status,marketGroupId}]`。`member` 仅来自 `types.marketGroupID`；
  已知无归属为 `noMarketGroup`，不存在类型为 `unknownType`，后两者 marketGroupId 为 null。
  支持全部类型（包括未发布）；0–500 个不重复非负 Int32 ID，空批次返回空数组，无分页。
  超限、重复、负数、非整数、缺字段、null、未知字段/版本按 -32602 拒绝。

两种结果都带 schemaVersion、engineVersion、dataBuild、dataSourceSha256，绑定固定 SDE。
导入准入拒绝重复 ID、孤儿父/成员和环，不在请求路径修补数据。保留原二进制 v1 行布局及 localization v1，
追加必需 market extension v1；旧 reader 忽略尾部，新 reader 缺/错版本明确要求重新导入。
正常 preparation 在本工作树重建缓存，不改写共享旧缓存。
完整 graph 中不存在的 ID 不是官方节点；synthetic GUI 分支无隐含官方身份。
GUI canonical full path 的确定性绑定/歧义分类归 GUI#108，固定 Host 集成和最终 E2E 归 GUI#134；
此生产者契约不重写 canonical/filter/storage/faction，也不全局阻塞已有非战斗功能。

#### 8.1.4 官方物品说明 `type-description-v1`

独立 additive Host stdio/MCP 方法 `catalog.description({schemaVersion:"type-description-v1",typeId:587})`，
schema 在 `src/NEngine.Host/Fitting/type-description-v1.schema.json`。不改变 `catalog.type/search`、
名称、技能、属性数值或装配规则。结果带 schemaVersion、engineVersion、dataBuild、dataSourceSha256、typeId、
`source:"official-sde:types.description"`、`textFormat:"eve-markup"` 和 description。
description 缺属性为 null；有属性则为官方原样语言键到字符串的对象，缺语言省略键，显式空字符串保留为 `""`，
显式空对象保留 `{}`。返回所有实际语言（固定源含 de/en/es/fr/ja/ko/ru/zh），无 fallback、翻译或繁体转换。
markup、实体、链接、换行和空白均原样保留，不执行、不解码、不当作可信 HTML；GUI 仍须遵守安全渲染边界。
已知未发布/内部类型也可查询，缺说明不等于不支持类型。未知类型、负数/非整数/越界 ID、缺/null 必填参数、
未知版本/字段和重复成员返回 -32602，无 result。只提供说明文本，不声称 traits/bonus/effects 消费者已齐全。
保持二进制 v1、localization-v1、market-v1，末尾追加必需 description-v1（存在对象的类型行、语言行、独立 UTF-8
文本池）；旧 reader 忽略尾部，新 reader 缺/错版本提示正常重新导入。工作树本地 pinned import 不改共享历史缓存。
GUI#134 的固定 Host 集成、最终 squash 版本及真实 GUI/native/E2E 验收仍为独立交付。

#### 8.1.5 原生效果声明 `type-effects-v1`

独立 additive Host stdio/MCP 方法 `catalog.effects({schemaVersion:"type-effects-v1",typeId:587})`，
schema 在 `src/NEngine.Host/Fitting/type-effects-v1.schema.json`；不改变旧 catalog/evaluate 形状或数值。
结果带 schemaVersion、engineVersion、dataBuild、dataSourceSha256、typeId、
`source:"official-sde:typeDogma.dogmaEffects+dogmaEffects"`、`semantics:"static-declarations"` 和 effects。
效果来自已有 TypeEffect/EffectDef/Modifier，不改导入或缓存格式。effects 按 effectId 升序，含 isDefault、
内部 name、category、isOffensive/isAssistance 及六个 Attribute 引用；无声明为 []。
category 为原始 0 passive/1 active/2 target/3 area/4 online/5 overload/6 dungeon/7 system；
缺失布尔标志沿用导入 false，不声称保留字段存在性。name 不是本地化效果说明。
duration/discharge/range/falloff/trackingSpeed/resistanceAttribute 对应同名官方 *AttributeID。
引用缺失（导入 -1）为 null；存在时为 `{attributeId,info}`，info 复用 catalog 的属性名称/显示名/单位，
正 ID 无定义则保留 ID、info=null。缺单位为 unitId/unit=null，缺语言省略键，空映射/字符串保留，不回退翻译。
modifiers 按原 modifierInfo 顺序，包含零基 declarationIndex、func、domain、operation、
modifiedAttribute（目标）、modifyingAttribute（来源）及 filter。source、effectId、declarationIndex 定位原始声明。
func 保留 ItemModifier/LocationModifier/LocationGroupModifier/LocationRequiredSkillModifier/
OwnerRequiredSkillModifier/EffectStopper；domain 从导入枚举规范化为
shipID/charID/itemID/otherID/targetID/structureID（原 target 别名已在导入时归一）。
operation 保留有符号原始整数，包括合法 -1；固定源 EffectStopper 无属性运算，输出 null。
filter 无声明为 null，否则 `{kind,id}`：groupId、skillTypeId 或被停止的 effectId；不解析实际目标集合。
无 modifiers 为 []，与缺属性引用不同。已知内部/未发布类型可查；未知类型、畸形参数、重复/未知成员、
缺/null 必填字段、负数/非整数/越界 ID、未知版本均 -32602，无 result。
这只是静态声明/来源，不表示已执行、已激活或全部 traits/bonus/战斗已支持；不新增推测性实现状态。
数值仍由 fit.evaluate 给出，GUI 不重算 Dogma。GUI#134 的固定 Host/native/E2E 验收另行完成。

#### 8.1.6 官方特性展示声明 `type-traits-v1`

独立 additive Host stdio/MCP 方法 `catalog.traits({schemaVersion:"type-traits-v1",typeId:587})`，
精确 schema 为 `src/NEngine.Host/Fitting/type-traits-v1.schema.json` 的 request/response definitions。
不改变旧 catalog/type/description/effects 或 evaluate 默认形状和计算；只展示官方 `typeBonus`，
不执行、推断或声明已支持任何加成。旧 Host 不认识此方法，消费者须先更新固定 Host/schema/DTO。
结果含 schemaVersion、engineVersion、dataBuild、dataSourceSha256、typeId、
`source:"official-sde:typeBonus"`、`semantics:"display-declarations"`、`textFormat:"eve-markup"`、traits。
已知类型无 typeBonus 行为 traits=null，包括未发布类型；存在空行为对象，不混同无行。
traits 为 `{iconId,roleBonuses,types,miscBonuses}`，源 iconID 缺失为 null；集合缺失为 null，显式空为 []。
types 按源数组顺序为 `{declarationIndex,skillTypeId,bonuses}`，映射 `_key/_value`，空技能组保留。
每条 bonus 为 `{declarationIndex,importance,bonus,unitId,unit,isPositive,bonusText}`；index 在所属源数组内
从零起，不按 importance、技能 ID 或名称排序。可选原生数值/整数/布尔缺失为 null，0、负值、false 原样保留。
unitId 与数值分离；unit 仅复用官方 dogmaUnits 的既有六语 `{displayName}`，不换算或推断标签。
缺 unitID 时两者 null；有 ID 无显示名时 `{displayName:{}}`，不以文案、内部名或翻译补齐。
bonusText 缺失为 null，显式空对象为 {}，缺语言省略键，空字符串保留；全部实际语言均原样返回，
固定源含 de/en/es/fr/ja/ko/ru/zh。markup、实体、链接、空白与换行不解码，不当作可信 HTML，GUI 安全渲染。
未知类型、负数/非整数/越界 ID、畸形参数、重复/未知成员、缺/null 必填参数、未知版本均 -32602，无 result。
保持原 v1/localization-v1/market-v1/description-v1 字节布局，尾部追加必需 traits-v1 typed CSR 与独立 UTF-8 池；
旧 reader 忽略尾部，新 reader 缺/错版本明确要求正常重新导入。只重建本工作树 pinned 缓存，无运行期 ZIP/网络。
`tools/type_traits_schema.py` 对比全部 652 行、3924 条声明及真实 Host/MCP/schema 与严格旧契约；
合成空/缺失控制明确标记，不冒充官方样本。GUI#134 的最终 squash 交接由 coordinator 通知，
此后端切片不声明 GUI 固定 Host/native/E2E 已完成。

### 8.2 战斗会话与回放协议 `combat-replay-v1`

GUI（NewFitLabGui）渲染战斗只用本协议的数据，不计算任何战斗规则，也不补算轨迹；
效果至少覆盖旧 FitLab after-hours 沙盒（three.js 3D 实时沙盒与录像回放）。协议有两个同等的目标：
能播放（只靠协议数据画出全部画面）和能复现（只靠回放文件的初始输入与命令记录，不重跑脚本，
在同一引擎版本与完整不可变规则集上重建每一帧、每个事件和哈希）。

相对旧沙盒的取舍：静态信息只发一次（manifest 与 `spawned`），帧里只放动态字段，脚本观察不进回放；
运动只走帧，不发采样类事件；引擎直接给朝向、按层拆分的抗后伤害和当前热量（旧 SUI-001/005 缺口）；
手动命令与 `Memory` 逐 tick 进回放；GUI 经 Electron main 直连 `ne serve --stdio`，与 fit-eval-v1 共用进程。

#### 8.2.1 两种用法，同一份数据

1. **实时会话**：
   - 先 `scenario.open`，再用 `scenario.step` 推进；
   - 暂停时可以 `scenario.apply` 换脚本或下手动命令。

   对应旧沙盒的播放、单步、暂停到指定时刻、热更新脚本、手动命令。
2. **回放**：
   - `scenario.export` 输出 `.nfreplay.jsonl.gz`；
   - GUI 打开后只读，可以随机跳到任意帧，可以调速、单步。

两种模式由同一个数据源接口驱动：按 tick 号取出 `Frame` 和这一 tick 的 `TickRecord`。
GUI 用同一套渲染代码。

#### 8.2.2 Host 方法（加在现有 stdio JSON-RPC 上）

| 方法 | 参数 | 结果 |
|---|---|---|
| `scenario.open` | `ScenarioInput` | 成功：`{sessionId, manifest, tick:0, frame}`（t=0 帧）。失败：`UNSUPPORTED_MECHANISM` 等错误，见 8.2.3 |
| `scenario.step` | `{sessionId, opId, expectedRevision, ticks=1, budgetMs=2000}` | `{opId, revision, tick, completed, frames:[Frame], records:[TickRecord]}` |
| `scenario.apply` | `{sessionId, opId, expectedRevision, owner, source}` 或 `{…, owner, commands:[Command]}` | `{opId, revision, accepted, effectiveTick, diagnostics}` |
| `scenario.observe` | `{sessionId, owner}` | 该所有者当前的脚本观察和 Memory，供调试面板使用。观察不进回放 |
| `scenario.frames` | `{sessionId, fromTick, toTick}` | 已完成区间的 `{frames, records}`，与回放文件同一份数据（见 8.2.2.1 末条） |
| `scenario.cancel` | `{sessionId}` | 请求正在跑的 step 在下一个 tick 边界停下 |
| `scenario.export` | `{sessionId, path}` | `{bytes, ticks, finalHash}` |
| `scenario.close` | `{sessionId}` | `{}` |

##### 8.2.2.1 推进语义与重试

R1b stdio 错误沿用 8.1 的 JSON-RPC 外壳，场景错误增加
`error.data:{code,path,details}`。`message` 与 `data.code` 为下表符号名；
`REVISION_MISMATCH` 的 `details` 为 `{revision,tick}`，录制预算错误的 `details` 包含
`recordBytes,recordBudgetBytes`（apply 另含 `requiredBytes`）。无效参数仍为 -32602，
未知方法仍为 -32601；意外引擎故障不转换成成功响应。

| code | message / data.code |
|---|---|
| -32001 | REVISION_MISMATCH |
| -32002 | SESSION_BUSY |
| -32003 | RECORD_BUDGET_EXHAUSTED |
| -32004 | UNSUPPORTED_MECHANISM |
| -32005 | SESSION_NOT_FOUND |
| -32006 | SESSION_CLOSING |
| -32007 | SESSION_LIMIT |
| -32008 | VERSION_MISMATCH |
| -32009 | SESSION_FAULTED |
| -32010 | EXPORT_FAILED |

历史 R1 只支持无脚本会话；当前输入与初始化以 8.2.3 的 `ScenarioInput` / `setup` 为准，
`apply.source` 接收 CommonJS 代码包对象，用于替换所有者脚本。
`observe` 返回 `{owner,tick,revision,entities,observation,memory,unsupported:[]}`，entities 为该所有者
在 observation.ships 中的自有对象投影，不是全知 Frame 的实体；observation 为 `{time,owner,ships,events}`，
配置空间站时另含 `stations`。memory 为已提交的 RawMemory 字符串（初始为 `{}`）。
脚本与调试 observe 共用同一所有者投影；全知 Frame 和 manifest 不穿过这个观察边界：

- 可见性策略为 `scenario-grid-membership-v1`：自有舰船保留可见；其他舰船及在太空中的无人机，
  只有位于该所有者任一在太空舰船所在 grid 时才可见。多舰视野取 grid 并集，不按距离、传感器半径或阵营关系推断。
  离开视野的对象不出现在查询、目标引用或事件端点中；目标引用被过滤为 `null` 或从锁定列表中移除。
- 字段策略为 `owner-locked-percent-v1`：可见对象公开身份、位置、速度及 `relative` 映射。
  `relative[observerShipId]` 为 `{distance,transversal,angular,availability}`，每艘 `state="alive"` 的自有舰船
  各有一项；距离（米）、横向速度（米/秒）和角速度（弧度/秒）均以该观察舰船的位置和速度为基准，
  不选择单一观察锚点。自有对象才可读绝对 `hp`、`cap`、`signatureRadius`、`attributes`、
  `maneuver`、`locks` / `locking` 与 `modules`；非自有对象这些字段为 `null`，availability 标记 `notObserved`。
  自有对象可读 `hpPercent`；非自有对象只有被自有存活舰船完成锁定后才可读三层 HP 百分比（0–100），
  正在锁定不授予百分比；没有自有存活舰船保持已完成锁定时不可读。不支持的自有字段为 `null` 并标记
  `unsupported`，不以 0 冒充可用值。
- `events` 只暴露可见端点的时间、种类、来源和目标：保留摧毁事件或自有舰船发起的事件，
  不暴露全知事件详情或全局序号。`Game.ships` 只含自己的存活、跃迁中或已停靠舰船。

初始 `scripts` 按所有者 ID 索引 CommonJS 文件表，要求 `main.js` 导出 `loop`，最多 10 个所有者；
每个 tick 读取上一完整边界的同一状态，脚本意图先于该所有者的预排/手动命令，记录诊断与 Memory 变更。
当前脚本动作提供 `lockTarget/unlockTarget/approach/stop`、`orbit(target, range)`、
`keepAtRange(target, range)`（别名 `keepRange`）、`alignTo(target)` 和模块 `activate/deactivate`；
`dock/undock/resupply` 仅在 8.2.3 的单站边界内支持。`warpTo(target,distance=0)` 占持续机动槽；
distance 为非负有限米数，经 `ReplayCommand.range` 记录。出发时取目标位置，在接近方向近侧保留指定距离；
准备时可替换或 stop，已在途不能取消。拟合速度/质量/耗电、扰断、支付和到达时长由运行期读取。
采用冻结53ac原生本地端点实验的75%/5度起跳策略及支付/时长，12.1(3) medium；不是服务器轨迹认证。
在途状态为 `warping`，保留原生出发位置和零速度，到达事件提交端点；不插值虚构连续轨迹。
旧 `ship.warp` 仍返回 ERR_UNSUPPORTED。#940 的 `ship.reload(address,chargeType)` 只接通当前准入常规武器弹种；
独立弹药槽保留最后成功声明，已观察到同弹种装填时不产生新意图或重启计时。任意换弹种、组与注电仍不支持。
公开命令为 `action='reload',module=<物品路径>,chargeTypeId=<当前弹种>`；其他命令省略新增可空字段，旧载荷不变。
部分弹仓、储备预留、周期/装填/满仓/无储备拒绝与完成恢复仍由既有 C9 Rules owner 负责，不新增公式或参考。
`setOverload(address,bool)` 接通普通炮台、导弹、本地/远程盾甲维修、neut/nos/注电/远程电容与已准入 EWAR，
使用独立持续过载槽；#719 已捕获的非注电源族覆盖实际支付、热损伤、烧毁与接收端清理，不仅是资格标记。
#725/#761 的 default effect 48 注电来源资格与拟合过载周期采用[既有 Pyfa/SDE 判定](https://github.com/TDGOTT-K/NewFitlab/issues/725#issuecomment-6333093467)，
复用 #634/#719 已接受的付费周期热生命周期；这不是注电专属冻结事件时序认证。
受支持离线源（含注电）返回 ERR_MODULE_OFFLINE=-103。
#726 已接通低架邻居烧毁后的普通装甲/结构容量与 HP 消费者，不再以此拒绝同架热源。
装甲采用原生 preserve-absolute-clamp；普通结构按独立自动判定保留绝对损伤：旧容量 C、剩余 H、新容量 N
得到 N-(C-H)，耗尽则进入正常毁灭清理。后续伤害、维修与快照使用新状态。
原生普通结构消费者仍有参考缺口；推导值/自编回归不是 native capture，依据见 `cases/DEVIATIONS.md` #726。
requested `overload` 与付费周期实际 `overloadApplied` 分开，后者在周期末采用最新意图；空闲时立即采用。
己方 `heat.high/mid/low` 为架热比例，模块 `damaged` 为损坏比例、`hitpoints/capacity` 为耐久点数，
`burnedOut` 为烧毁状态。在线高/中/低槽模块（含未激活邻居）可受热损伤；烧毁清除 online/active/overload
guards 并停止该模块。后续 activate 及 setOverload 开/关（含注电）返回 ERR_MODULE_BURNED_OUT=-104；迟到失败经己方事件投影。
盾量/共振/回充及电容容量/回充由共享已结算程序驱动实际消费者；容量或回充变化先按旧曲线
求当前绝对量，仅超出新容量时裁剪，再以新曲线重锚（原生 preserve-absolute-clamp-v1，12.1(3) 中）。
付费维修在交付前保留其过载 guard；远程交付仍读取当前来源量与接收者2116，#93 的量叠加惩罚不变。
模块温度 `heat` 仍为 null；无热机制的舰船架热/损伤不可用，敌方模块与架热仍不可观察。
机动观察为 `{action,target,range}`：action 为 `approach/orbit/keepAtRange/alignTo/warpTo/stop`，
orbit / keepAtRange 的 range 是正有限米数；warpTo 为非负米数；其余机动的 range 为 `null`。
#632 改为按舰体/技能/配装 maxLockedTargets 共同占用已完成与待锁槽位，
不同目标各有独立计时器，不再返回 LOCK_BUSY。#638 跟进批准的槽位命令与完整锁定观察表面。
初始代码包按规范 JSON 哈希去重入表，open 同时计入 input 和代码表字节；复核仅验证表，不创建脚本运行环境。
export 在同一工作线程上执行，忙时返回 SESSION_BUSY；
路径写入失败返回 EXPORT_FAILED，不改变会话记录。会话预算可由 Host 绑定的不可变规则集配置，
不是 open 的自由参数。

- `tick`：会话当前已完成的 tick 数。`open` 之后是 0。
- `revision`：会话修订号。`open` 之后是 0；每次**被接受**的 `step` 或 `apply` 加 1，被拒绝的不加。
- 有副作用的请求（`step`、`apply`）都带：
  - `opId`：客户端生成的唯一操作 ID（UUID）；
  - `expectedRevision`：客户端认为会话当前的修订号。
- Host 的处理顺序：
  1. **幂等重试**：`opId` 已经处理过，原样返回当时的结果，不再执行。Host 为每个会话缓存最近 64 个操作的结果；step 结果里的帧引用会话自己的帧存储，不重复占内存。
  2. **过期请求**：`expectedRevision` 不等于当前修订号，返回 `REVISION_MISMATCH`，附带当前的 `revision` 和 `tick`，会话不动。
     - 例：先 apply“攻击 B”（rev 0→1），再 apply“攻击 C”（rev 1→2）。第一条的响应丢了，带 `opId₁` 重试，按第 1 条原样拿回 rev 1 的结果，不会再执行“攻击 B”；如果客户端用新 opId 重发同一内容，`expectedRevision=0` 过期被拒。
  3. 都通过才执行。
- 客户端丢了响应时：用同一个 `opId` 重试，就能拿回完整的帧和记录。如果 opId 已经被挤出缓存，用 `scenario.frames` 按 tick 区间取回。
- `step` 只在 tick 边界停下，不存在半个 tick。
  - 一个 tick 要么完整执行并记录，要么完全没有执行。
- `ticks`：本次最多推进的 tick 数，范围 1 到 3600。
- `budgetMs`：本次推进的墙钟预算。
  - 预算用完时，在当前 tick 结束后停下，返回 `completed:false`。已经完成的帧照常返回，不算错误。
  - 收到 `scenario.cancel` 时同样处理。
  - 至少完成 1 个 tick 才检查预算和取消，保证每次调用都有进展。
- 结果里的 `tick` 是实际推进到的位置，`frames` 和 `records` 一一对应：第 i 项对应第 `tick - len + 1 + i` 个 tick。
- 会话在内存中保留全部已完成的帧和记录，直到 `close`。`scenario.frames` 和 `export` 读的都是这一份数据。

##### 8.2.2.1a 录制预算

- 每个会话有累计录制预算 `recordBudgetBytes`，作为规则集参数，默认 512 MB。
  - 统计口径：所有要进回放的数据，按未压缩的规范化 JSON 字节数计。包括 header（manifest、原始 input、规则集、代码表）、t=0 帧、之后的帧（含事件和 `activeEffects`）、`TickRecord`（命令、日志、Memory 的 `set` 全文）、检查点和 footer。
  - `recordBytes` 包含已录制数据与已接受但待写入的非 tick 数据预留量；footer 的空间在 open 时预留。
    初始脚本同时出现在原始 input 和代码表时，两处字节都计入；代码表按哈希去重，只计一次每个表项。
  - 操作结果缓存只引用会话已有的数据，不重复计数。
- 非 tick 数据在准入时检查并预留，不等到下一次 step：
  - `open` 在创建会话前核算完整初始 header（含全部初始代码包）、t=0 帧和 footer 预留量。
    总量达到或超过预算时返回 `RECORD_BUDGET_EXHAUSTED`，不创建会话、不占工作线程或会话名额。
  - `apply` 在接受前核算新增代码表项及待写入的 `scriptReplaced` 记录（手动命令同样预留）。
    新增后的总量必须小于预算；已存在的 bundle 不重复计代码表字节，但仍计新增替换记录。
  - 不满足时返回 `RECORD_BUDGET_EXHAUSTED`，附当前用量、预算和本次所需增量；不保留被拒的代码包或命令，
    不改 tick、revision、Memory、当前或待生效脚本、待提交命令、代码表或已有记录。缓存拒绝结果不保留 source 全文。
    拒绝不把仍有余额的会话置为耗尽；客户端可用新 opId 提交更小的输入，或继续 step。
  - 接受与预留在同一会话内原子提交；逐 tick 写入已预留的数据时不重复计数。
    因此两次 step 之间反复 apply 也不能无限保留代码或待写记录。
- 每个 tick 完成并记录之后检查：累计量达到或超过预算，step 就在这个 tick 边界停下。
  - 只有完整 tick 的新增数据允许超出预算，最多超出一个 tick 的量；初始数据和 apply 没有超额特权。
    这样不需要回滚，记录始终完整。
  - 返回 `completed:false, stopReason:"RECORD_BUDGET"`，同时返回当前的用量。
  - 耗尽后同一会话的新 `step`、`apply` 都返回 `RECORD_BUDGET_EXHAUSTED`（已完成 opId 的缓存重试仍按 8.2.2.1）；`frames`、`export`、`observe`、`close` 照常可用。
  - 不静默丢弃、不抽样、不截断任何记录。
- 每次 step 的结果都带 `recordBytes` 和 `recordBudgetBytes`，GUI 可以在接近上限时提示用户导出。
- Memory 的累计量也在这个预算里。例：10 个所有者每 tick 都写 2 MB，大约 25 个 tick 就会耗尽预算。这是脚本自己的选择，回放记录不替它省空间。
- 体积目标（8.2.5）只针对基准负载：100 舰 C1–C8 混战，无脚本（R1 验收跑 300 s，按比例外推到一小时）。它是性能验收，不是对任意场景的承诺。
- 进程崩溃或 stdio 断开时，会话丢失。客户端重新 `open`，或者从已导出的回放恢复。v1 不做断点续跑。

##### 8.2.2.2 调度

- 现在的 stdio Host 是单线程串行处理请求的，v1 改成：
  - 每个战斗会话一个专用工作线程，会话之间互不阻塞；
  - `fit.*`、`catalog.*`、`engine.info` 在主读取线程上直接处理，不排在战斗请求后面。
- 响应可以乱序返回，GUI 按 JSON-RPC 的 `id` 对应请求。现在 GUI 的 transport 已经按 id 关联。
- 同一会话的请求严格串行：上一个 `step` 还没返回时，再发 `step` 或 `apply`，返回 `SESSION_BUSY`（同一 `opId` 的重试也返回 `SESSION_BUSY`，等完成后再重试即可拿到结果）。`cancel`、`observe`、`frames`、`close` 除外。
  - 跑着的 step 期间 `observe` 返回的是上一个已完成 tick 的状态。
  - `close` 与 step 完成在会话内串行裁定：close 先被接受时，会话进入 closing，并请求按 8.2.2.1
    在下一个完整 tick 边界取消。不得中断半个 tick，也不得在工作线程仍写记录时释放状态。
  - 在途 step 仍返回正常 JSON-RPC 结果与全部已完成帧、记录；被 close 提前停止时 `completed:false`。
    若 step 已先完成，保留它原本的结果，close 不改写结果或 revision。
  - 工作线程结束该 step、完成记录并交出不可变响应数据后，close 才能等待线程退出、释放会话状态与名额。
    响应数据由 transport 持有至发送完毕，step 响应必须先于该 close 的 `{}` 响应，不因 close 而丢失。
  - closing 时新请求返回 `SESSION_CLOSING`，重复 close 等待同一次关闭并返回 `{}`；已接受请求的响应不丢弃。
    关闭后请求返回 `SESSION_NOT_FOUND`。需要保留回放时，客户端应先 cancel、等待 step、export，再 close。
  - close 的等待不阻塞主读取线程；其他会话、`fit.*`、`catalog.*`、`engine.info` 仍可继续响应。
- 会话上限：最多 4 个并发会话，作为规则集参数。

##### 8.2.2.3 `apply` 的生效

- 只能在两次 step 之间调用。生效时刻 `effectiveTick = tick + 1`，在下一个 tick 开始、脚本执行之后提交给 World。
- 手动命令和脚本意图在同一 tick 提交时，顺序固定：
  1. 按所有者 ID 排序；
  2. 同一所有者内，先脚本意图，后手动命令；
  3. 同类命令按提交顺序。
- 换脚本：先按 8.2.2.1a 准入代码包并预留记录空间；成功后 `source` 在下一个 tick 起生效，`Memory` 保留。替换本身作为 `scriptReplaced` 记录写进 `TickRecord`，带上新代码包的哈希。代码全文放进回放文件的代码表，见 8.2.8。

#### 8.2.3 `ScenarioInput` 与准入

```jsonc
{
  "ruleSetId": "sha256:…",
  "seed": 20261011,
  "durationSeconds": 300,
  "teams": [{"id": "red", "name": "红", "color": "#c44"}],
  "ships": [{
    "id": "r1", "team": "red", "name": "Rifter 1",
    "fit": { /* 与 fit-eval-v1 的 fit.evaluate 参数完全相同 */ }
  }],
  "grids": [{"id": "arena", "min": {"x": -10000, "y": -10000, "z": -10000},
              "max": {"x": 10000, "y": 10000, "z": 10000}}],
  "setup": "setup.place('r1', [0, 0, 0], [0, 0, 0]);",
  "commands": [{"tick": 1, "owner": "red", "command": { /* Command */ }}],  // 预排的手动命令
  "stations": [{"id": "jita", "serviceDurationUs": 5000000,
                 "chargeTypeId": 185, "initialQuantity": 10}]
}
```

- `ruleSetId` 绑定第 7 节的完整不可变规则集（见 8.2.4）。可省略以选择 Host 的默认规则集，
  但 open 必须先解析并固定其身份；manifest 始终返回实际身份，会话内不得变更。未知或不兼容身份拒绝启动。
- 配装复用 fit-eval-v1 的 `FitInput`：GUI 里已经配好的装配直接拖进战场。
- `grids` 可省略或为 `null`，此时整个场景共享一个 grid；显式提供时为 `{id,min,max}` 数组，
  `min/max` 是以米表示的 `{x,y,z}`，各轴有限且 `min < max`，边界为半开区间 `[min,max)`。
  grid ID 必须非空且唯一，体积不得重叠；非法拓扑以 `INVALID_INPUT` 拒绝。空数组或所有 grid 之外的位置
  不属于任何 grid，不与其他未归属位置共享视野；自有舰船仍可见。这是场景作者声明的拓扑，
  不是通用 EVE grid 尺寸，也不从距离自动划分；运动在已完成 tick 边界的观察中反映成员变化（见 8.2.2.1）。
- 命令可带可选 `timeUs`，限定在该命令执行 tick 的 `(起点, 终点]` 内；超出返回命令拒绝 `INVALID_TIME`。
  省略仍采用起点后 1 µs。显式时间随 `record.commands` 保存，以保留原案例的整秒停用/换目标意图。
  已放出的无人机组可经其 `drone:N` 路径的 `deactivate` 回收；复用既有返回/停泊过程，不绕过准入。
- `ScenarioShip` 只保留身份/显示信息和 `FitInput`；位置、速度、防御/电容比例、补给、已完成锁定及模块/无人机的
  初始运行状态与目标均由单次 `setup` 源设定，不新增与战斗状态平行的 `lockedTargets` 或 `targets` 输入字段。
  `FitInput` 的模式、版本和结构保持不变。
- `setup` 是可省略的单一源码字符串，在 `scenario.open` 中至多执行一次，发生在 tick 0 之前。它只得到下述 builder API，不得到 World、舰船、模块或
  其他可变运行时对象的引用；没有时间、随机数、I/O 或后续 tick 的访问。API 调用只收集待准入的初始状态，不直接改写运行中的对象；
  未设置的值沿用以下开场默认值（[#355 最终裁决](https://github.com/TDGOTT-K/NewFitlab/issues/355#issuecomment-6131161124)）：

  | FitInput 模块状态 | 战斗开场状态 |
  |---|---|
  | `Offline` | `Offline` |
  | `Online` | `Online` |
  | `Active` | `Online` |
  | `Overload` | `Online` |

  无人机全部留在舱内，不受 `FitDroneRequest.Active` 影响；弹药保持拟合装填，默认无锁定和目标。
  `setup` 的状态 setter 可显式覆盖这些默认值，含 active/overload 模块和已部署无人机，并接受通常准入。
  默认映射只在 live open 收集 setup 前应用一次；fit.evaluate 继续使用原始 FitInput 状态。
  提议的 API 表面为：
  - `place(shipId, position, velocity)`：设置以米和米/秒表示的位置与速度；
  - `setFractions(shipId, {shield, armor, hull, capacitor})`：设置各层 HP 与电容初始比例；
  - `setSupplies(shipId, suppliesByPath)`：设置该舰按 FitInput 物品路径索引的初始装载量和储备量；
  - `lock(shipId, targetId)`：设置立即完成的锁定，不模拟锁定耗时；
  - `setModuleState(shipId, modulePath, state)` 与 `setModuleTarget(shipId, modulePath, targetId)`；
  - `setDroneState(shipId, dronePath, state)` 与 `setDroneTarget(shipId, dronePath, targetId)`。
  模块及无人机目标是独立状态：设目标不会自动建立锁定，目标必须由该舰锁定。API 不提供自动选目标。
- `setup` 收集完毕后，其完整结果与 FitInput 一起进入正常 combat admission 和初始 World 状态构造，执行相同的值、引用、容量、
  状态能力及战斗机制检查；不存在可绕过准入的初始化通道。目标必须存在且锁定目标不得是自身；锁定数量不得超过舰船运行时上限；
  模块目标必须是该舰已锁定的舰船；模块状态遵守 #393 状态能力，所有初始状态遵守本节的 unsupported/degrade 规则。
  任一初始状态错误使整个 `open` 失败，不创建部分会话。
- `open` 错误诊断包含 `code`、`path` 和 `message`；能取得脚本位置时同时包含 `setupLocation`（源文件和行/列），并定位导致失败的
  setup 调用。语法、未知 API 或非法 setup 参数使用 `INVALID_SETUP`；收集值违反通常的初始输入/状态约束使用 `INVALID_INPUT`；
  有效但含不支持战斗效果仍使用 `UNSUPPORTED_MECHANISM` 及其效果路径诊断。其他现有错误码保持不变。
- 初始为 active/overload 但没有目标的目标型模块仍保留请求状态，但不运行目标型周期，直到命令提供目标；不得从 setup 调用顺序、
  预排命令或兼容舰船中隐式选择目标。
- setup 的输出是普通已准入的 tick 0 状态：它完整出现在 t=0 `Frame` 和会话快照中。回放 header 的 `input` 槽使用不含 setup 源码的
  场景输入，并增加只供回放使用的规范化 `initialState`；8.2.8 中对该 `input` 的“原始输入”称呼按此规范化表示理解，这不是再次执行
  setup 的指令。header input 保留应用开场默认值及 setup 后、降级前的请求状态；验证用它独立重新生成降级，
  再比对已准入的 initialState 和 manifest.degraded，不再次应用 live open 的默认映射。
  manifest 增加 `setupSourceHash`（对 JSON 解码后
  的 setup 源字符串 UTF-8 字节计算 SHA-256；没有 setup 时为 `null`），只用于来源证明。回放验证只用已记录的 `initialState` 经正常准入
  重建世界，不执行 setup；帧和回放不依赖脚本运行。
  `initialState` 的形状固定为 `{ships:[{id,position,velocity,fractions,supplies,locks,modules,drones}]}`；其中 `locks`、模块/无人机
  的状态和 `targetId` 是已准入运行时状态的序列化，不是另一套 `ScenarioInput` 字段，也不能作为 `scenario.open` 输入。
- 场景最多 100 舰，和 C11 的性能目标对齐。
- `stations` 至多一个；它声明场景中的空间站身份、服务时长和每舰初始补给量。舰船配装必须含有该
  `chargeTypeId` 的弹药（省略时取配装中的首个 charge）。空间站启用后，普通场景与脚本可提交
  `dock(station)`、`undock()` 和 `resupply(quantity)`，并在帧与事件中观察停靠状态、补给完成事实。
  这些调用复用 C9 `StationCombatSession` 的既有准入和计时器；未配置空间站时仍返回
  `ERR_UNSUPPORTED`，不改变 C1–C8 场景的默认行为。
- 准入分两类，不能混用：
  1. **不支持的战斗机制**：会改变战斗结果的东西战斗引擎还没实现。按**实际生效的效果**判断，不按模块整体判断。`open` 直接拒绝启动，返回 `UNSUPPORTED_MECHANISM`，附 `[{path, typeId, effectId, reason}]`，比如 `r1/high:2 effect 6476 未实现`。
     - 判断依据是 S1 的 `effects-coverage.json` 和战斗规则清单。
     - 例外：属性作用已在 Dogma 层生效、对战斗没有额外运行时行为的被动效果，算作已支持。
  2. **缺少的显示字段**：模拟正确，但协议里某个显示值这一版拿不到（比如某类模块的过热值）。
     - 照常运行，在 manifest 的 `missingFields` 里登记 `{field, scope, reason}`。
     - 帧里这个字段写 `null`，绝不填 0 冒充有效值。GUI 遇到 `null` 显示"—"。
- 降级为离线：用 `"allowOfflineUnsupported": true` 显式开启，默认关闭。
  - 开启后，含未实现效果的模块先改为离线状态，再按离线状态**重新做一遍准入检查**。
  - 只有离线时仍会生效的全部效果都已经实现，才能启动。这包括被动效果，以及离线时依然存在的负面效果，比如装甲板的速度惩罚。否则照样返回 `UNSUPPORTED_MECHANISM`，并注明"离线后仍生效"。
  - 被降级的模块列进 `manifest.degraded`，带原因，GUI 在界面上明确标出。
  - 运行中，手动命令或脚本试图把降级模块改为在线、激活或过载时，World 拒绝，返回 `commandRejected`，原因是 `UNSUPPORTED_MECHANISM`，并写进命令记录。模块保持离线。

#### 8.2.4 Manifest（每个会话一份，只发一次）

```jsonc
{
  "schemaVersion": "combat-replay-v1", "engineVersion": "…", "dataBuild": 3503375,
  "ruleSetId": "sha256:…",
  "seed": 20261011, "tickUs": 1000000, "teams": [ … ],
  "entities": [ EntityInfo ],      // 初始实体；之后出现的实体用 spawned 事件补充
  "missingFields": [], "degraded": []
}
```

`ruleSetId` 是完整规则集数据包规范化 JSON（规范形式见 8.2.8）的 SHA-256 内容身份，不是可变名称或版本别名。
数据包包含自身格式版本、`dataBuild` 与静态库来源 SHA-256、全部机制参数（含 `tickUs`、服务/库存策略、
脚本配额与录制/会话限制）及完整静态/运行期覆盖项与策略版本。省略的默认参数必须先展开；
任何参数或覆盖项变化都产生新身份，即使 `engineVersion`、`dataBuild` 相同。open 固定数据包直到 close。
header 保存这份完整数据包；复现只使用与该身份内容一致且当前引擎支持的数据包，不能回退到当前默认规则集。

`EntityInfo`：

```jsonc
{
  "id": "r1", "kind": "ship", "team": "red", "ownerId": null, "parentId": null,
  "typeId": 587, "groupId": 25, "name": "Rifter 1", "radius": 31,
  "base": {"shield": 0, "armor": 0, "hull": 0, "capacitor": 0,
           "maxSpeed": 0, "signatureRadius": 0, "lockRange": 0, "scanResolution": 0},
  "modules": [{"path": "high:0", "typeId": 2873, "rack": "high"}]
}
```

- `kind` 可以是 `ship | drone | fighter | missile | bomb`。
- `ownerId` 和 `parentId` 用于子实体：无人机、导弹指向发射它的舰船，`parentId` 还要指明来源模块路径（比如 `r1/high:0`）。
- `base` 是装配后、不受任何外部效果和运行时状态影响的基础值，用 fit-eval-v1 同一套 Dogma 计算。帧里的当前值可以和它不同。
- 实体 ID 在整个会话内唯一，不会复用。实体消失后它的 ID 也不会再分配给别的实体。
  - ID 由引擎按创建顺序确定性地分配，所以重跑得到相同的 ID。

#### 8.2.5 Frame：每个 tick 一帧，独立可解释

规则：**每一帧都是这个时刻完整的动态快照**。

- GUI 只读这一帧，加上 manifest 和截至此刻的 `spawned` 信息，就能画出这一时刻的画面，不依赖之前播放过哪些帧。
  - 所以随机跳转进度条，画面和顺序播放到这一帧一致。
- 帧里的字段没有"省略即沿用上一帧"的语义。
  - 所有动态字段每帧都写全。
  - 唯一例外是 `cur`（8.2.5.1），规则是"省略即等于 `base`"，和之前的帧无关。

```jsonc
{
  "tick": 12, "timeUs": 12000000, "hash": "…",
  "entities": [{
    "id": "r1",
    "pos": [0, 0, 0], "vel": [0, 0, 0], "heading": [1, 0, 0],
    "hp": [0, 0, 0], "cap": 0, "state": "alive",          // alive | destroyed | docked | recalled | abandoned
    "nav": {"mode": "orbit", "targetId": "b2", "distance": 900, "speedFraction": 1},
    "locks": [{"targetId": "b2", "state": "locked"},
              {"targetId": "b3", "state": "locking", "startUs": 0, "completeUs": 0}],
    "modules": [{
      "path": "high:0", "state": "active",                // offline | online | active | overload
      "targetId": "b2",
      "desiredActive": true, "autoRepeat": true,         // 运行意图与独立的自动重复开关
      "cycling": true, "deactivating": false,            // 已支付周期仍在运行；将在周期末停止
      "cycleStartUs": 0, "cycleUs": 0,                    // 当前周期，已含过载、过热影响
      "chargeTypeId": 21894, "charges": 0,
      "reload": null,                                     // 或 {"startUs": 0, "endUs": 0, "chargeTypeId": 0}
      "overload": true, "overloadApplied": true,         // 请求与当前已支付周期的应用状态
      "burnedOut": false, "hitpoints": 40, "capacity": 40, "canOverload": true,
      "heat": null, "damaged": 0,                       // 模块温度不可用；damaged 是损坏比例
      "blocked": null                                     // 或 激活失败原因码
    }],
    "heat": {"high": 0, "mid": 0, "low": 0},
    "cur": {"maxSpeed": 0}                                // 只写和 base 不同的属性
  }],
  "activeEffects": [{
    "effectId": "fx-88", "channel": "web",                // web/scram/neut/nos/ecm/damp/paint/disrupt/remoteRepair/…
    "sourceId": "b2", "module": "mid:1", "targetId": "r1",
    "startUs": 0, "cycleStartUs": 0, "cycleUs": 0, "endUs": null,
    "magnitude": {"maxSpeed": -0.6}                       // 该实例对目标属性的贡献，按引擎实际应用的口径
  }],
  "events": [ Event ]
}
```

- `entities` 包含这一时刻存在的所有实体：舰船、无人机、战斗机、导弹、炸弹。
- 已经被摧毁的舰船保留 `state:"destroyed"`，直到场景结束，便于显示残骸和战报。
- `activeEffects` 列出这一时刻所有生效中的持续效果实例：一个模块对一个目标就是一个实例。
  - 多个来源同时作用于同一目标时，每个来源各占一条。
  - GUI 画持续效果光束、目标身上的电子战图标，都只读这个列表。
  - `cur` 是所有实例叠加之后的结果（含堆叠惩罚）；`magnitude` 只用于提示框说明各来源的贡献，不要求 GUI 自己叠加出 `cur`。
  - 实例 `effectId` 在会话内唯一，和 `effectStarted`/`effectEnded` 事件里的 `effectId` 对应。
- 导弹、无人机这类子实体消失后不再出现。它们的出现和消失由事件确定，见 8.2.6。

##### 8.2.5.1 `cur`：当前属性

- `cur` 里出现的属性就是当前值；没出现的属性等于 manifest 或 `spawned` 里的 `base`。
- 这条规则和上一帧无关。网子解除的那一帧起，`cur` 里不再有 `maxSpeed`，GUI 就显示基础速度。
- 覆盖范围：所有会在战斗中变化、并且 GUI 要显示的属性，不只是外部效果造成的。
  - v1 至少包括 `maxSpeed`、`signatureRadius`、`lockRange`、`scanResolution`，以及护盾、装甲、结构、电容的上限，和各层抗性。
  - 抗性会被模块激活改变，比如加固模块、自适应装甲。
- 模块层面会变的值直接写在 `modules` 里：周期、弹药类型和数量、装填、热量。
- 新增属性只能往 `cur` 的可选键里加，GUI 不认识的键忽略。

##### 8.2.5.2 插值

- 位置：GUI 在相邻两帧之间按位置和速度做三次 Hermite 插值，比旧版的线性插值更贴合环绕轨迹。
- 循环进度、锁定倒计时、装填进度：用 `*Us` 锚点在显示时刻计算。
- tick 内发生的离散事件用自己的 `timeUs` 精确定位，见 8.2.6。

体积目标（只针对基准负载：100 舰 C1–C8 混战，无脚本，见 8.2.2.1a）：帧去掉 events 后不超过 60 KB，gzip 后一小时（3600 帧）不超过 40 MB。超了就在 v2 引入关键帧加增量，v1 不做。任意场景的上限由 8.2.2.1a 的录制预算保证，不由这个目标保证。

#### 8.2.6 Event：离散事件，带精确时间和位置

公共字段：`{seq, timeUs, kind, sourceId, targetId, module}`。

- `seq` 在整个会话内严格递增。
- `timeUs` 是事件发生的精确时刻，可以落在两帧之间。
- 每个 tick 的事件放在这一 tick 结束时的帧里，按 `seq` 排序。

##### 8.2.6.1 实体生命周期（必须发，GUI 靠它们画两帧之间出生和消失的实体）

| kind | 附加字段 |
|---|---|
| `spawned` | `entity: EntityInfo`，以及出生时的 `pos, vel, heading` |
| `despawned` | `entityId, reason: impact/expired/destroyed/recalled/docked, pos` |
| `droneState` | `sourceId` 为原载舰，`targetId` 为保留的成员身份；`status: abandoned, reason: CARRIER_DESTROYED` |

- 每个不在 manifest 里的实体，在出现的那一 tick 一定有 `spawned` 事件。
- 每个消失的子实体，在消失的那一 tick 一定有 `despawned` 事件。
- 即使一枚导弹在一个 tick 内完成发射、飞行、命中，没有出现在任何帧里，这两个事件也照发，带发射点和命中点。
  - GUI 用这两个点和各自的时间画出轨迹和爆炸，不需要补算。

##### 8.2.6.2 战斗事件

| kind | 附加字段 | GUI 用途 |
|---|---|---|
| `turretShot` | `origin, impact`（世界坐标），`hitQuality, wrecking, miss, damage{em, th, ki, ex}, applied{shield, armor, hull}` | 炮塔光束、命中或落空、伤害数字（抗后） |
| `missileLaunched` | `projectileId, origin` | 发射闪光 |
| `missileImpact` | `projectileId, pos, damage, applied` | 爆炸球、伤害数字 |
| `droneHit` | 同 `turretShot` | |
| `energy` | `channel: neut/nos/transfer, amount, origin, impact` | 能量光束 |
| `repair` | `layer, amount, origin, impact` | 维修光束、维修数字 |
| `lockStarted` / `lockCompleted` / `lockLost` | `reason` | 锁定框、倒计时 |
| `effectStarted` / `effectEnded` | `effectId, channel, reason` | 战报和起止动画；画面上的持续光束以帧里的 `activeEffects` 为准 |
| `activated` / `deactivated` / `activationFailed` | `reason` | 模块环、失败提示 |
| `reloadStarted` / `reloadCompleted` / `ammoConsumed` | `chargeTypeId, quantity` | 弹药数 |
| `destroyed` | `killerId, pos` | 爆炸、战报 |
| `commandApplied` / `commandRejected` | `commandSeq, reason` | 脚本调试；对应 8.2.7 的命令记录 |
| `docked` | 无；`sourceId` 为舰船，`targetId` 为空间站，`module=null` | 精确停靠时刻与身份 |
| `undocked` | 无；身份与 module 同 docked | 精确出站时刻与身份 |
| `resupplied` | `chargeTypeId, quantity`（实际交付的整数弹药数量）；身份与 module 同 docked | 补给完成与实际交付数量 |

C9 映射（#391）：`StationCombatSession.DrainEvents()` 一次消费既有 Kernel journal，返回
`StationEventBatch.Events`（完整原始 `DomainEvent[]`）和 `Lifecycle`（上述三个 kind 的强类型载荷）。
`StationDocked` / `StationUndocked` / `StationResupplied` 分别投影同名 `EveEvent`；新增枚举值只追加，
原有 `StationResupplied`、通用 `CommandAccepted` / `CommandRejected` 及其字段保持不变。
`Seq` 直接取 journal 的全局递增、从 0 开始的 `Sequence`（过滤后可以有间隔），`TimeUs` 直接取
运行期 `DomainEvent.TimeUs`。`SourceId` 由事实的舰船 EntityId 经 Partition 映射为 World GlobalId；
`TargetId` 为会话既有 Station GlobalId，外部文本身份使用 GlobalId 的 `gN` 格式；`Module` 为 null。
停靠/出站事实只在成功改变运行期停靠状态时发出，与通用接受事实同一微秒；拒绝不发成功生命周期事实。
补给事实只在服务完成时发出，`ChargeTypeId` 来自不可变准入配装，`Quantity` 直接取既有完成事实的
`Value`（准入数量上界 100000000，整数可精确表示），不取请求数量、不从库存总量或后续快照差值补算。
drain 不改变世界哈希；World/Kernel 快照已保存缓冲事实和事件序号，恢复后同样投影，不另存推断状态。
现有有界 C9 Host 边界现已由 #538 接入普通 ScenarioInput、CLI/MCP 和脚本准入；空间站配置保持单站、
单弹药类型和既有服务计时器的范围，不扩展跨星系、库存转移或其他未实现生命周期。

规则：

- `origin` 和 `impact` 由引擎给出。`origin` 是武器挂点，`impact` 是命中点，落空时是落空点。GUI 不推算。
- 战报按 `[timeUs, kind, sourceId, targetId]` 合并 `amount`，这和旧版 `combat-messages.js` 的做法相同。
- 新机制只加新的 `kind`，不改已有字段；`schemaVersion` 不变。GUI 不认识的 `kind` 跳过。

#### 8.2.7 TickRecord：每个 tick 的输入记录（复现的依据）

```jsonc
{
  "tick": 12,
  "commands": [{
    "commandSeq": 431, "owner": "red", "source": "script",   // script | manual | input
    "order": 0, "command": { /* Command */ }
  }],
  "scripts": [{
    "owner": "red", "cpuUsed": 3.2, "cpuLimit": 20, "bucket": 9800,
    "logs": ["…"], "fault": null,
    "memory": {"op": "set", "value": "…"}          // 或 {"op": "keep"}
  }],
  "scriptReplaced": [{"owner": "red", "bundleHash": "sha256:…"}]
}
```

##### 8.2.7.1 命令

#632 的 Host 模块命令使用 `{ship,action,module,target?,timeUs?,enabled?}`，其中 module 为真实槽位路径。
`deactivate` 立即确认并清除 desiredActive，已支付周期保留到结束（包括延迟维修交付），再停用。
`setAutoRepeat` 要求布尔 enabled；false 不重启下一周期，activate 不重置这个开关。
cycleStartUs 只在 cycling 时给出；deactivating 表示 cycling 且 desiredActive 或 autoRepeat 为 false。
毁灭/停靠仍立即清理。#638 接通批准的脚本槽位 API：ship.activate(address,target?)、
ship.deactivate(address) 与 ship.setAutoRepeat(address,enabled)，替代旧模块对象方法，无兼容别名。
H/M/L 为 1..8，R 为 1..3，仅映射真实槽位；未准入/空槽与 G 组地址保持 ERR_UNSUPPORTED。
活动目标选择仍属 #535 其余切片；此处目标型 activate 使用显式目标，不实现隐式选取。
运行槽按 desiredActive 去重；repeat 配置独立按最后成功调用去重。己方 maxLockedTargets 来自
TargetingApi.Maximum，locks 为可见已锁定 ID，locking 为可见获取的 targetId/startUs/completeUs；
lockSlotsUsed 是本船实际已占用槽数（含被隐藏的引用），用于按真实上限预留本 tick 的并发获取。
字段、目标引用均经过 #608 许可过滤，敌方不暴露这些状态。
实际 LOCK_LIMIT 命令拒绝只在本船可见的 commandRejected 事件上增加 code=ERR_FULL（-8），不转发原始 details。

- `commands` 是这一 tick 实际提交给 World 的全部命令，按执行顺序排列。
  - 来源包括：脚本意图、`apply` 的手动命令、`ScenarioInput.commands` 里预排的命令。
- 复现时，World 只消费这份命令记录，不重跑脚本，也不重读 `apply`，得到的每帧 `hash` 必须一致。
- 被 World 拒绝的命令也记录，并对应一个 `commandRejected` 事件。复现时，它们同样被拒绝。
- 记录粒度沿用第 7.1 节的规定："意图流只记录状态变化"。重复声明在 Scripting 层就已经过滤掉，不进这份记录。

##### 8.2.7.2 Memory

这一版选择保留历史脚本调试能力，和现有第 7.1 节的"意图流和 `Memory` 每 tick 随回放保存"一致：

- `memory.op = "set"`：本 tick 提交了新的 `RawMemory`，`value` 是全文。
- `memory.op = "keep"`：本 tick 没有变化。
- GUI 跳到任意 tick 时，往前找最近一次 `set`，就得到当时的 `Memory`。
- 体积控制：
  - 单个所有者的 `RawMemory` 上限沿用第 7.1 节（2 MB）。
  - 回放文件每 300 个 tick 写一个包含所有所有者 Memory 全文的检查点行，见 8.2.8，保证查找有上界。
- 复现战斗不需要 Memory，因为命令记录已经足够。保存 Memory 只是为了调试面板能看到当时的状态。

#### 8.2.8 回放文件 `.nfreplay.jsonl.gz`

文件是 gzip 压缩的 JSON Lines，每行一个对象，用 `type` 区分，按以下顺序排列：

1. 第 1 行：`{"type": "header", "manifest": …, "ruleSet": …, "input": ScenarioInput, "bundles": {"sha256:…": {"main.js": "…"}}}`
   - `input` 是 `open` 时的原始输入。
   - `ruleSet` 是 open 固定的完整不可变数据包，其内容哈希必须等于 `manifest.ruleSetId`；input 显式指定身份时也必须相同。
     input 省略身份时，复现仍选择 header 的规则集，不重新解析 Host 默认值。
   - `bundles` 收录初始脚本和每次已接受的 `apply` 代码包（包括尚未 step 的替换），按哈希索引。
     这些数据在准入时就按 8.2.2.1a 计费；拒绝的代码包不进表，已记录的旧包不因替换或预算拒绝而删除。
2. 第 2 行：`{"type": "tick", "tick": 0, "frame": Frame, "record": null}`
   - 这是 `open` 返回的 t=0 帧，没有输入记录。
3. 之后每个 tick 一行：`{"type": "tick", "tick": n, "frame": Frame, "record": TickRecord}`，n 从 1 开始连续递增，不能跳号。
4. 每 300 个 tick 后插入一行：`{"type": "checkpoint", "tick": n, "memory": {"red": "…"}}`
   - 记录每个所有者在 tick n 结束时的 `RawMemory` 全文。
5. 最后一行：`{"type": "footer", "ticks": N, "finalHash": "…", "completed": true}`
   - 会话没跑到 `durationSeconds` 就导出时，`completed: false`。

导出规则：

- 一次 `step` 返回多帧时，导出时按 tick 拆成多行。行的边界只由 tick 决定，和 step 的调用方式无关。
- 确定性承诺分两档：
  1. **无脚本会话**（R1 的范围，命令只来自 `input` 和 `manual`）：同一输入、同样的手动命令落在同样的 tick，无论分几次 step 跑，导出文件逐字节相同。
  2. **含脚本会话**：不承诺重新执行脚本得到相同文件。`cpuUsed`、`bucket` 是墙钟测量值，会随机器负载波动；脚本又可能根据 CPU 用量改变决定。这一点和第 7.1 节的现有规定一致。
     - 含脚本会话承诺的是：**录制下来的回放**，按其命令记录重放，帧、事件和哈希全部一致（见下面的校验）。

校验（`ne replay verify <file>`，CI 也调用它）：

1. 结构：
   - header、t=0 行、连续 tick 行、footer 都齐全；
   - `timeUs = tick × tickUs`；
   - 所有实体坐标都是有限值；
   - 每个非 manifest 实体都有 `spawned`，每个消失的子实体都有 `despawned`。
2. 规则集与版本（建立世界之前）：
   - 核对 `engineVersion`、`dataBuild`，并核对 header 数据包内容哈希、`manifest.ruleSetId`、input 的显式身份。
   - 验证当前引擎与静态库支持这份完整数据包，按它加载全部机制参数和覆盖项；不能只比较引擎/SDE 版本。
   - 任一身份、内容或兼容性不符就报 `VERSION_MISMATCH`，定位 `header` 及 JSON 路径，不硬跑、不用默认参数替代。
3. 复现：
   - 用 header 里的 `input` 与已验证的规则集建立世界，逐 tick 只喂 `record.commands`，不运行脚本；
   - 世界哈希检查：每帧的 `hash` 和 footer 的 `finalHash` 必须全部一致；
   - **输出内容检查**：重放时重新生成每个 tick 的 `Frame`（含 `events`、`activeEffects`），按规范化 JSON（键排序；数值一律用 IEEE double 的最短往返表示，Host 序列化时就这样写，不做舍入）与文件中的内容逐项比较，必须完全相同。
     - 世界哈希只能证明模拟状态一致；护盾值、命中位置、伤害事件这些输出由投影代码生成，可能单独出错，只有逐项比较能发现。
     - `record` 里的命令也要一致；`scripts` 里的 CPU、日志、Memory 是录制时的诊断数据，不参与比较。
   - **manifest 检查**：用 `input` 与已验证的规则集重新生成 manifest，和文件里的 manifest 比较：
     - 引擎决定的字段必须完全相同：`schemaVersion`、`engineVersion`、`dataBuild`、`ruleSetId`、`tickUs`、实体的 `kind/typeId/groupId/radius/base/modules`、`missingFields`、`degraded`。
     - 用户提供的字段必须和 `input` 里的一致：`id`、`team`、`name`、`seed`、`teams`（名称、颜色）。
     - `spawned` 事件里的 `EntityInfo` 属于 Frame，已经包含在上面的输出内容检查里。
   - footer 的 `ticks`、`completed` 必须和实际行数、是否跑到 `durationSeconds` 一致。
   - 不一致时报告第一个不同的 tick（manifest 记为 `header`）和 JSON 路径。

## 9. 比对框架与案例库

```
cases/
  fits/*.json         配装输入（EFT 或 FitInput）；来自 354 个击杀板代表性配装加专项配装
  combat/*.json       战斗场景
  ref/pyfa/*.json     Pyfa 输出，统一的统计量名称
  ref/legacy/*.json   旧引擎输出
  DEVIATIONS.md       参考判定表
  tolerance.json      各统计量容差
tools/capture/        生成参考的脚本（Pyfa 在独立 Python 环境里跑，旧引擎调它自己的 CLI）
```

- 参考文件只能由采集脚本生成，不手改。改参考的 PR 必须同时改采集脚本或 `DEVIATIONS.md`。
- `ne check` 输出一屏以内：静态/战斗/待判定的通过数，加上失败分组前 10 名。
  分组按"统计量 × 解释里贡献最大的效果"聚类，每组附一个最小复现案例 ID。
- 新增覆盖等于加案例数据，不需要写新测试代码。手写单元测试只用于 Kernel、DetMath 和难以经案例覆盖的边界。

#941 adds separate derived groups to ne check/JSON without changing legacy static/combat subtotals.
Each derived row runs the existing Host projection against retained fixture values before receiving a verdict;
only real numeric comparisons can earn a pass. Metadata-only/no-reference rows do not earn pass credit.
Groups report executed comparisons and reference gaps; --case derived/<group>/<sample-id> selects a row.
Capacitor usage compares native initial-cycle rates/cost/cycle, excluding negative native receipt rates.
Average compares only genuinely captured fitted capacity/recharge, NOT uncaptured average roots/stability.
Discrete retains the existing native schedule/outcome comparisons and the narrow #895 option-B 3824/3825
time boundary as an explicit reference gap; existing exact engine-schedule regressions remain mandatory.
Turret compares retained fitted attributes/probability/mean/damage, not synthetic scalar controls.
Missile/fighter groups currently have zero rows: this main contains no fitted reference fixtures for them.
No unmerged weapon-family fixtures are imported, and reference bytes/tolerances/bitwise records/12.1 are unchanged.
## 10. 现有代码怎么处理

| 代码 | 处理 | 理由 |
|---|---|---|
| `Kernel/Attributes`、`Kernel/Determinism`、`Kernel/Runtime` | 保留 | 通用、确定、已支持 guard/动态修饰/增量重算 |
| `Dogma` 通用编译器（`DogmaProgramCompiler`、`GraphValidation`、`RootClosure`） | 保留，迁入新 Dogma | 是修饰边到属性程序的通用桥 |
| `Dogma/Conditional`、`Dogma/Segmented`、`Dogma/Import` | 删除 | 只为复刻旧引擎"按根序报首错"的语义 |
| `Admission/EveStaticData` | 已由 `NEngine.Data` 重写 | 绑定 31 个固定子集文件 |
| `Admission/NativeFitting` 中 Selector、DeclarativeExpansion、InstanceBuilder | 已精简并迁入新 Dogma | 这部分是真正的通用逻辑 |
| `Admission/NativeFitting` 其余（逐效果 Validate、Qualification、Hull/Charge Validation、Graph/Qualification） | 已删除 | 复刻旧引擎报错顺序；由第 5 节第 3、5、6 步替代 |
| `Admission/Static`（快照 wire/hash） | 已删除 | 自造协议，无消费者价值 |
| `Admission/Combat` | 已并入 Rules.Eve，保留 Dogma 编译配装及 `FitResult` 求值 | 战斗场景准入；纯迁移，不改输入行为 |
| `Admission` 通用准入（Simulation、PhasePlan、SampleKey、FutureInput） | 已并入 Kernel，Admission 项目已删除 | 通用模拟输入边界，不含 EVE 名词 |
| `Rules.Eve/Combat` | 保留，按第 6 节修订 | 战斗样板 |
| `Host/Static` | 按第 8 节重写 | 绑定旧投影 |
| `tests/NEngine.Integration.Tests/NativeFitting`（13483 个文件，含 `.bundle`） | 删除 | 由案例库替代；`.bundle` 是 oracle 源码副本，改为只记提交号 |
| Kernel/DetMath/Combat 测试与差分 | 保留 | 战斗差分改为容差比较 |
| `scripts/board.py`、`scripts/workboard`、`scripts/ao_*`、`tests/tooling` | CI 就绪后删除 | PR + CI 替代登记与回执 |
| `docs/specs`、`requests`、`tasks`、`plan`、`archive`、`contracts`、`templates` | 移到 `docs/history/`，agent 不读 | 历史留在 Git |
| `.worktrees/` 下约 80 个旧任务工作树 | 核对无未提交改动后清理 | 占盘 |

Admission 的静态配装替换与通用、战斗准入迁移均已完成。
旧代码都在 Git 历史里，需要时可以找回。

## 11. 用程序守住的规则

| 规则 | 怎么查 |
|---|---|
| 零构建警告 | CI 构建 |
| JSON 仅在 `NEngine.Data` 导入及 `NEngine.Host/Cli/Mcp` 序列化边界 | 编译程序集命名空间检查与热路径 JSON 禁用 |
| Kernel 不含 EVE 名词，依赖只向下 | 项目引用 |
| 战斗热路径不分配 | 现有 `HotPathAnalyzer` 加每晚基准 |
| `ne check` 通过数不低于 main（棘轮） | CI 比较 main 的结果 |
| 确定性哈希不变，或在 PR 里显式更新 | CI |
| 每个 PR 手写测试新增行数不超过源码新增行数（`cases/`、`tests/fixtures/` 数据不计）；测试净减少（新增 ≤ 删除）不受此限 | CI 统计 diff |
| `test-fix` 仅豁免测试/源码比例：所有变更的源、目标路径均为 `tests/` 下测试路径（不含 `tests/fixtures/`），且 PR 正文含 issue 引用（`#N`、`owner/repo#N` 或 GitHub `/issues/N` URL） | CI 从 `GITHUB_EVENT_PATH` 读取正文，缺失事件或引用不豁免；PR 审查核实所引 issue 说明错误或不稳定测试；其他检查仍适用 |
| 不接受所有变更均为 `.md` 的 PR；路径全部属于 `cases/DEVIATIONS.md`、`docs/ARCHITECTURE.md`、`docs/script-api/**` 的组合，或带 `arch` 标签时，豁免此项；`AGENTS.md` 仍须用户批准并带 `arch` | CI |
| 不新增 `docs/` 下的 Markdown（`docs/ARCHITECTURE.md`、`docs/script-api/**` 除外）；不提交 `docs/requests/`、`docs/history/`、`evidence/`；上述例外不豁免其他路径检查，保护路径仍须 `arch` | CI |
| 参考文件只能由采集脚本改 | CI 核对改参考的 PR 是否同时改了采集脚本或判定表 |

## 12. 施工顺序

地基（架构负责人做）：

1. `NEngine.Data` 接口、导入器骨架、二进制格式。
2. 新 Dogma：实例、效果启用、通用修饰编译、注册表、`FitIssues`；用三个样板跑通 Rifter：
   一个通用效果、一个特殊效果、一个派生数值（DPS）。
3. 比对框架：案例格式、`ne check`、失败分组。
4. 运行方式：AO 项目配置、CI 工作流、主控说明、任务卡模板、首批任务卡。
5. 世界骨架（第 7 节）：分区、全局身份、归属与控制、命令/观察接口、库存与服务作业的类型和接口，
   各配一个最小实现。
6. 战斗：运动模块接入属性程序；100 舰基准接进 CI。

同时由 Sol 并行（不依赖地基细节）：Pyfa 的 Python 环境和 eve.db、Pyfa 采集脚本、
旧引擎采集脚本、仓库清理与归档、GitHub 仓库推送与自托管 runner。

以上已完成。之后由 coordinator 主跑：有 `ready` issue 先做；没有时从下面未完成的项里拆 1–3 个有边界的
issue（写明完成标志的哪一部分）。阶段 1 收尾和阶段 2 并行；阶段 2 内按顺序，前一项完成标志达成后再开下一项；例外：R1 不依赖 C9，可以和 C9 并行，但须在 C10 之前完成。

阶段 1 收尾（静态配装）：

| # | 工作 | 完成标志 |
|---|---|---|
| S1 | 工具生成 `effects-coverage.json`：所有已发布可装配类型（舰船、模块、弹药、无人机、植入体、增效剂、子系统、建筑物）引用的效果，分已实现、无属性作用、未实现 | CI 校验文件最新；未实现项按引用它的已发布类型数排序 |
| S2 | 按 S1 缺口从大到小实现效果，每个效果配采集生成的案例 | 按引用数加权覆盖 ≥ 99%，剩余项在文件里写明原因 |
| S3 | 争议值逐类判定（第 12.1 节），判定进 `cases/DEVIATIONS.md` 并编码进比对 | disputed = 0，或剩余项都是 `needs-user` |
| S4 | 案例扩充：每个已发布舰船组和建筑物组至少一个代表配装，含战略巡洋（子系统组合）、旗舰、超旗舰 | 每组 ≥ 1 例，全部 pass |
| S5 | 参考缺口审计：能补参考的补采集，不能补的按类写原因 | 每类 gap 都有原因 |

S4 的 category23 Starbases 按[用户裁决 #486](https://github.com/TDGOTT-K/NewFitlab/issues/486#issuecomment-6131103508)
以一个已记录的原生参考缺口完成：锁定 SDE3503375 的全部 26 个已发布组、195 个已发布类型，
Pyfa v2.68.0 与冻结旧引擎均不提供 Starbase 原生配装求值路径。组清单与 #486/#487/#488 的 API 证据
见 `cases/DEVIATIONS.md` 的统一条目。实际通过覆盖仍为 0/26，不计为通过案例；不伪造参考、不强制转换分类、
不修改参考引擎或第 12.1 节。其余组的 S4 完成标志不变。

阶段 2（战斗模拟）。每项先加 `cases/combat/` 场景和采集生成的旧引擎参考，再实现；
公开公式仅作独立验证，不生成 `ne check` 标准答案。无法采集的机制先记录参考缺口，
涉及游戏规则疑问时按第 12.1 节研究；规则判定不能替代可重现的参考采集。

C1 的单船打靶、双船对射、维修对抗已有真实旧引擎参考，不需要公式参考。
实际来源路径是 `tools/capture/combat/scenarios.json` 的 EFT 和初始条件，经
`tools/capture/combat/capture.py` 构建未修改的冻结旧引擎
`53ac75391ce1673a2fb591e676a351d10ef51c26` 并调用实际 EFT 导入，适配器
`tools/capture/legacy-combat/Program.cs` 调用 `EveBattleAssembler` 和 `Simulation`，使用同一 SDE 3503375，生成
`cases/combat/<id>.json` 与 `cases/ref/legacy/<id>.json`；完整请求、设置和原始事件保存在
`cases/ref/legacy/combat-raw/<id>.json`。生成器保留提交、SDE/DLL 指纹和场景/证据哈希；
`python tools/capture/combat/capture.py --validate` 可重采验证而不改既有文件。
`ne check` 经 `CombatProvenance.Validate` 校验来源与场景/参考一致，再以 `CombatCaseRunner` 执行场景，
用现有 `Comparer.JudgeStats` / `JudgeValue` 比对观测值；格式及指纹重建约定见 `cases/README.md` 的 C1 节。

| # | 工作 | 完成标志 |
|---|---|---|
| C1 | 战斗案例框架：场景格式、采集、`ne check` 战斗分组 | 单船打靶、双船对射、维修对抗三个场景通过 |
| C2 | 炮塔命中与伤害：追踪、射程与失准、命中质量与 wrecking、伤害进入防御层 | 近/远/高横向速度三档通过 |
| C3 | 导弹实体：发射、飞行、爆炸速度与半径 | 大小目标、快慢目标场景通过 |
| C4 | 无人机实体：放出、移动、攻击、回收、带宽 | 场景通过 |
| C5 | 毁灭与换目标：结构归零后锁定、循环、引用全部清理 | 多船混战无悬挂引用，哈希固定 |
| C6 | 电容战：中和、吸取、注入 | 场景通过 |
| C7 | 电子战：ECM、阻尼、干扰、扰断、网子、标记 | 每类至少一个场景通过 |
| C8 | 远程维修与远程电容 | 后勤场景通过 |
| C9 | 停靠出站、补给弹药与换弹 | 场景通过；停靠、出站、补给事件补进 8.2.6.2 |
| R1 | 战斗会话与回放（8.2）：`scenario.*` 方法和 combat-replay-v1 输出，只用已实现的 C1–C8 机制，不含脚本，命令只来自 `input` 和 `manual`；`ne replay verify` | (1) 所有能用真实配装和显式初始状态表达的 C1–C8 案例，均经公开 combat session 的 `open → step → verify`；其余合成案例仍由既有引擎回归测试覆盖；非默认规则集也按 header 身份复现，不受 Host 默认值变更影响；(2) 暂停后手动换目标再继续，导出的回放通过校验（世界哈希与输出内容都一致）；(3) 无脚本场景分 1 次和分 300 次 step，导出文件逐字节相同；(4) 同一 `opId` 重试 step/apply 拿回原结果、不重复执行，旧修订号的 apply 被拒，丢失响应后用 `opId` 或 `scenario.frames` 补回的帧与原帧相同；(5) 跳到任意 tick 的 `activeEffects` 与顺序推进一致，多来源网子各占一条；(6) 分别篡改回放中的护盾值、命中位置、manifest 的 `typeId` 和 `base` 值，`ne replay verify` 都报出位置和路径；同引擎/SDE 版本下篡改规则集身份、机制参数或覆盖项，在建世界前报 `VERSION_MISMATCH` 与 header 路径；(7) 初始数据超预算的 open 不创建会话；录制预算调小后耗尽，step 在 tick 边界停下返回 `RECORD_BUDGET`，导出的回放通过校验且无记录丢失；(8) 离线后仍有未实现被动效果的模块开启降级后照样被拒，合法降级的模块运行中被激活时命令被拒并进命令记录；(9) 含未实现机制的场景被拒并给出路径；(10) 跑长 step 时 close 按 8.2.2.2 取消并等待完整 tick，在途 step 响应完整且先于 close 响应，线程结束后才释放名额；其他会话及 `fit.evaluate` 延迟不受影响；(11) 100 舰 300 s 基准负载满足 8.2.5 体积目标 |
| C10 | 脚本运行环境与 Screeps 风格 API（第 7.1 节） | 示例脚本（锁定最近敌舰、接近、开火、`Memory` 记目标）经 CLI 和 MCP 跑通；经 `scenario.*` 跑通并导出回放，该回放通过 `ne replay verify`（不运行脚本，世界哈希与输出内容一致，不要求重新执行脚本得到相同文件）；初始脚本使 open 达到预算时原子拒绝且不占会话名额；不 step 而重复 apply 不同代码包或同包替换，新增包与替换记录在准入时计费，超预算拒绝不保留 source、不改变 tick/revision/Memory/已接受脚本或记录，拒绝后导出的既有回放仍完整且通过校验；死循环脚本在 `tickLimit` 处中止且 tick 正常完成；同一 CPU 基准脚本在两台机器上的 `getUsed()` 相差不超过 20%；满负载基准（10 个所有者用满 `limit`，以及一个打满单 tick 上限）在参考机上 tick 墙钟不超过 1 s |
| C11 | 性能：100 舰混合达到第 1 节目标 | 现有 CI 基准的 `mixed`（100 舰）单项结果达标（第 1、8 节） |
| C12 | 打开 `Capabilities.CombatAvailable` | C1–C11 完成 |

C10 的脚本机制缺口由 [#607](https://github.com/TDGOTT-K/NewFitlab/issues/607) 按原批准顺序跟踪。
#621 只合入第 1 项导航实现，不代表整个机制清单完成；其案例证据仍由 #630 验收。
以下各项是有边界的交付，不扩大原 C1–C9 的已验收切片，也不因 API 名称存在就算机制完成。

| #607 项 | 实现与验收跟踪 | 完成标志 |
|---|---|---|
| 1 导航 | #621 已合入；[#630](https://github.com/TDGOTT-K/NewFitlab/issues/630) 待验收 | orbit、keepAtRange、alignTo 的可观察运动有可重现参考证据；不可采集时明确记录参考缺口，规则疑问走第 12.1 节；自身回放不冒充独立参考 |
| 2 周期与锁定 | [#632](https://github.com/TDGOTT-K/NewFitlab/issues/632)，未完成 | 周期末停用与独立 auto-repeat；拟合/技能锁定上限（含大于 4）及各有计时器的并发获取，均有战斗案例 |
| 3 运行期无人机 | [#633](https://github.com/TDGOTT-K/NewFitlab/issues/633)，未完成 | 战斗中放出、回舱后再放出及改攻击目标，有生命周期、容量/带宽与目标失败案例；不是初始部署 |
| 4 过载与热量 | [#634](https://github.com/TDGOTT-K/NewFitlab/issues/634)，未完成 | 运行期开关结算真实属性，机架热量、模块热损伤及烧毁均有案例；未实现热量保持不可用，不报 0 |
| 5 跃迁运动 | [#635](https://github.com/TDGOTT-K/NewFitlab/issues/635)，未完成 | warpTo 的实际运动、指定距离到达及电容/扰断等拒绝路径有案例；现有扰断模块不算跃迁 |
| 6 无人机返回环绕 | [#636](https://github.com/TDGOTT-K/NewFitlab/issues/636)，四个独立原生案例；C20/O15 脚本接线余项 [#733](https://github.com/TDGOTT-K/NewFitlab/issues/733) | 返回母舰后留在太空环绕，可再次攻击；有运动与状态案例，明确区别于 returnToBay |

每项独立 PR，先按本节采集参考或记录精确参考缺口，规则疑问仍按第 12.1 节；
保留确定性回放回归、既有参考和性能门槛，`ne check` 通过数不低于 main。
只有六项机制及各自案例验收均完成才关闭 #607，不能用仅完成一项的 PR 关闭总项。
若继续拆分，父项必须保留每个剩余完成标志的独立 issue 链接，不能丢失范围。
[#535](https://github.com/TDGOTT-K/NewFitlab/issues/535) 只负责已实现机制的脚本接线；
接线在机制 PR 或明确链接的后续 PR 完成，尚缺机制的操作继续返回 `ERR_UNSUPPORTED`。
本清单不代表 API 已全部接通；导航/观察协议文字对齐另由 #631 跟踪。

C11 读取现有基准输出 `scenario=mixed ships=100` 的单项结果验收，范围限定为该 100 舰场景。
整套基准的 CI 守卫作为仓库准入继续独立执行，既有场景、阈值和失败条件保持不变。

C10 满负载墙钟切片（#507）由 `./ne.ps1 script-bench`（也属于 `ci`）验收：
`scenario_tick_10x20` 与 `scenario_tick_9x20_plus_100` 直接执行真实 `CombatReplaySession.Step`，
默认规则集的 8 workers / limit 20 / burstLimit 100 / initialBucket 0 不变。
100 艘 All V Dominix 分成 50 对互锁舰船、10 个所有者，每舰六门轨道炮和一个装甲维修器；
沿用现有基准 EFT，仅把使周期不能以整数微秒准入的 Magnetic Field Stabilizer II 换成 Capacitor Power Relay II。
10 tick 固定预热后，各保留 30 个满负载 tick，不丢弃样本、不延长预热、不重试至通过。
基础负载十个所有者均消费 20；突发负载九个消费 20，另一个每二十 tick 消费 100，
期间只用正常空闲 tick 充桶，不注入 bucket、不改配额；充桶 tick 同样受 1 s / 800 ms 门槛约束。
脚本复用 CpuCalibration 数值工作负载及生产 ScenarioScript/TickWatchdog；打满配额的超时按原语义
丢弃意图和 Memory，世界仍完成 tick。输出分别报告 script（含观察/结果处理）、kernel（World.AdvanceTo）
和完整 step 墙钟（含命令合并、投影、哈希、录制），每个 tick ≤1000 ms、script ≤800 ms 才通过。
open 的配装准入、校准及 isolate 构造不计入 tick；现有内核零分配、战斗和脚本基准门槛继续独立执行。
此切片只完成满负载墙钟标志，不宣称两机校准、MCP 或脚本替换/预算标志完成。

C10 脚本示例 MCP 切片（#509）完成：锁定最近敌舰、接近、开火和 `Memory` 示例经 CLI/MCP 跑通；
通过 `scenario.*` 导出后由 `ne replay verify` 验证，不重新执行脚本。本切片不代表其余 C10 标志或两机 CPU 校准完成。

R1(1) 按[用户批准的边界](https://github.com/TDGOTT-K/NewFitlab/issues/355#issuecomment-6112949144)
逐案例记账；替代配装的 smoke 回放不计入原案例通过。原始案例、参考和 `ne check` 门槛不变。
以下为固定 C1–C8 清单；公开通过项保留原 EFT、显式初始状态和命令意图，排除项仍走原引擎回归。
不得因 bug、未完成机制或测试失败增加排除；新增案例必须显式归类。

| 原案例 ID | R1 记账及具体依据 |
|---|---|
| `combat-firing-range` | 公开：原 Rifter 炮台配装、已锁定目标、主动炮台、弹药及初始距离。 |
| `combat-exchange` | 公开：双方原 Rifter 配装、互锁、主动炮台和弹药。 |
| `combat-repair-contest` | 公开：双方原维修器/炮台配装、零护盾、半装甲、主动维修与炮台。 |
| `combat-turret-near` | 公开：原三炮台配装、500 m 距离、损伤比例；原观测只在 t=0。 |
| `combat-turret-far` | 公开：同原配装及 12693.75 m 距离，不替换最佳射程/失准。 |
| `combat-turret-transversal` | 公开：同原配装、500 m 距离、目标初速度 (0,200,0)。 |
| `combat-missile-acceleration` | 排除：无舰体/配装身份；手设导弹质量 1000000、敏捷 3、速度 1000 m/s、飞行 4 s。 |
| `combat-missile-contact-at-expiry` | 排除：无配装身份；手设质量/敏捷及 1000 m/s、2 s 飞行，在 1600 m 精确接触。 |
| `combat-missile-expiry-before-contact` | 排除：无配装身份；同合成 2 s 飞行参数，在 1601 m 精确到期边界。 |
| `combat-missile-large-fast` | 排除：合成 1000 m 目标签名、456.25 m/s 初速度、零护盾/装甲/电容容量与手设武器。 |
| `combat-missile-large-slow` | 排除：合成 1000 m 目标签名、零初速度、零护盾/装甲/电容容量与手设武器。 |
| `combat-missile-light-expiry` | 排除：无配装身份；lockRange=1000000 m、零电容/护盾/装甲容量、伤害 100、周期 60 s、飞行 7.5 s。 |
| `combat-missile-quantized-down` | 排除：手设质量 1000000、敏捷 3、飞行 2.25 s 和 motionThrust，非真实拟合导弹；量化下界实验。 |
| `combat-missile-quantized-up` | 排除：手设质量 1000000、敏捷 3、飞行 2.25 s 和 motionThrust，非真实拟合导弹；量化上界实验。 |
| `combat-missile-small-fast` | 排除：合成 25 m 目标签名、456.25 m/s 初速度、零护盾/装甲/电容容量与手设武器。 |
| `combat-missile-small-slow` | 排除：合成 25 m 目标签名、零初速度、零护盾/装甲/电容容量与手设武器。 |
| `combat-drone-lifecycle` | 公开：原 Tristan/Hobgoblin II、放出数量、目标、6000 m 距离、20 s 回收意图。 |
| `combat-destruction-retarget` | 公开：原三艘 Rifter、原损伤、弹药、锁定与 8 s 换目标命令序列。 |
| `combat-neutralizer` | 公开：原 Arbitrator 双中和器、锁定、初始电量及射程内外控制。 |
| `combat-nos` | 公开：原 Arbitrator 双吸电器、锁定、双方初始电量。 |
| `combat-injection` | 公开：原 Rifter/Small Capacitor Booster II、Cap Booster 100 三发、零储备、初始电量。 |
| `combat-ecm` | 公开：原 Griffin/Ladar ECM II、Rifter 接收者、原锁定及低初始电量。 |
| `combat-sensor-damp` | 公开：原阻尼配装、接收者、锁定、初始电量及 25 s 停用意图。 |
| `combat-tracking-disruption` | 公开：原干扰器、online 炮台接收者、锁定及 21 s 停用意图；不激活接收炮台。 |
| `combat-warp-disruption` | 公开：原 Warp Disruptor II、锁定及 16 s 停用意图。 |
| `combat-stasis-web` | 公开：原 Stasis Webifier II、online Overdrive 接收者、锁定及 21 s 停用意图。 |
| `combat-target-painter` | 公开：原 Target Painter II、online 护盾扩展接收者、锁定及 21 s 停用意图。 |
| `combat-remote-armor` | 排除：beta/eft-6 已 active 且 target=unlocked，但 beta 只锁定 far；此合成负控制不满足 setup 的目标必须已锁定规则。 |
| `combat-remote-shield` | 排除：beta/eft-6 已 active 且 target=unlocked，但 beta 只锁定 far；此合成负控制不满足 setup 的目标必须已锁定规则。 |
| `combat-remote-capacitor` | 排除：beta/eft-4 已 active 且 target=zeta，但 beta 无任何锁定；此合成负控制不满足 setup 的目标必须已锁定规则。 |

原 R1 清单保持 17 个公开通过、13 个排除。下列各项单独记账，不增加原 R1 通过或排除数；
来源及 fixture 的全部 ID 均须恰好归类一次，不能按 schema 版本、前缀或分组忽略新案例。
`ReplayCorpus.ValidateAccounting` 同时守住 `ne check`（含单案例）、导出器与测试的边界；递归发现
`tools/capture/combat/` 全部 JSON 来源和 `cases/combat/` 全部 JSON fixture，不按 schema、前缀或组筛选。
`FixtureOnlyIds` 逐一列出十个 C3 排除 fixture（由 `missile_cases.py` 生成）、无参考的
`combat-station-resupply` 及自含来源的两份 cycle/lock 命令配置；仅这两份旧配置沿用文件名身份，
其余来源/fixture 必须有非空 ID，fixture ID 必须匹配文件名，重复、未知和缺失身份均失败。
`DerivedCases` 将无磁盘 fixture 的单个 counted warp 入口绑定到 `warp-audit-local-endpoint`；
五份 audit 来源另记辅助，不冒充五个 fixture 或额外通过。导航的独立公开覆盖仍保留原实验。
`GeneratedSourceCases` 则将十四个有磁盘 fixture 的 `--source-burnout` 配置逐一绑定到其已编写来源；
只免除不存在的独立 JSON 来源行，不免除任何一个 fixture 的存在、身份或唯一性检查。
`source_heat_scenarios.json` 实有十七行：十四个支持的冻结捕获来源、一个未支持的注电冻结捕获输入及两个被动邻件输入。
十四个派生烧毁配置加十四个原来源及两个被动输入，合计三十个 passing fixture，而非三十个已编写来源行。
注电冻结捕获输入只列入 `UnsupportedSources`，无原生 fixture、无参考和通过数，不计入原 R1 的十三个排除。

| 独立案例 ID | 记账及具体覆盖 |
|---|---|
| `combat-ammo-reload` | 独立：具名 C9 边界，不属原 C1–C8；[ReloadCombatTests](../tests/NEngine.Engine.Tests/ReloadCombatTests.cs) 与离线案例保留装填参考覆盖，不计原 R1 通过。 |
| `combat-station-resupply` | 独立：#340 单站 owner-rule fixture，无 capture source；不是 C1–C8 捕获或原 R1 通过。 |
| `combat-navigation-orbit` | 独立：公开 [Public_commands_match_captured_stationary_target_motion](../tests/NEngine.Engine.Tests/NavigationEvidenceTests.cs)，原 All 5 Rifter、双方静止、1500 m、1 s orbit(1000 m)、60 s 观测及导出复核；离线参考比对另保留。 |
| `combat-navigation-keep-outside` | 独立：公开 [Public_commands_match_captured_stationary_target_motion](../tests/NEngine.Engine.Tests/NavigationEvidenceTests.cs)，原 All 5 Rifter、双方静止、3000 m、1 s keepAtRange(1000 m)、60 s 观测及导出复核；离线参考比对另保留。 |
| `combat-navigation-orbit-moving` | 独立：仅离线 [Captured_motion_matches_and_a_changed_range_cannot_pass](../tests/NEngine.Engine.Tests/NavigationEvidenceTests.cs)；alpha 初速 (80,-40,0)、z=400，zeta 初速 (40,70,20)，双方初始 motionThrust=velocity/456.25 保持惯行；setup.place 仅设位置/速度，公开准入给初始推力零，不能忠实表达该控制；不计公开回放通过。 |
| `combat-navigation-keep-inside-moving` | 独立：仅离线 [Captured_motion_matches_and_a_changed_range_cannot_pass](../tests/NEngine.Engine.Tests/NavigationEvidenceTests.cs)；alpha 初速 (100,0,0)，zeta 初速 (40,70,20)、初距 500 m，1 s keepAtRange(1500 m)；双方初始 motionThrust=velocity/456.25 与 setup.place 的零初始推力不同；不计公开回放通过。 |
| `combat-drone-runtime-orders` | 独立：RuntimeDroneTests；冻结运行期放出、改目标、回舱后保留成员身份再放出，公开命令与回放另验。 |
| `combat-drone-runtime-rejections` | 独立：RuntimeDroneTests；未部署/返回中、重复放出及锁定/控制距离/缺失目标拒绝，拒绝改目标保留原任务。 |
| `combat-drone-runtime-count` | 独立：RuntimeDroneTests；拟合五机上限，返回期间占用、入舱后释放及另一组放出。 |
| `combat-drone-runtime-bandwidth` | 独立：RuntimeDroneTests；拟合带宽，返回期间占用及入舱后释放；不把成员命令聚合冒充原生原子组命令。 |
| `combat-drone-runtime-target-loss` | 独立：RuntimeDroneTests；目标消失结束任务但不自动回舱，可显式攻击存活目标；不含 #636 返回环绕。 |
| `combat-drone-carrier-deployed` | 独立：RuntimeDroneTests 逐项比对 796 项冻结观测；CarrierLossTests 保留原 All 5 Tristan 全在舱、1 s 放出、2 s 攻击 eta，三门 Rifter 炮 8 s 实际击毁载舰并公开 export/verify。公开槽位/成员随机身份不同，非全原生数值忠实回放；不增加原 R1 数字。 |
| `combat-drone-carrier-returning` | 独立：RuntimeDroneTests 逐项比对 799 项冻结观测；CarrierLossTests 保留 7 s 回舱、8 s 击毁的物理输入及公开生命周期/回放后果。原生随机身份无法公开表达，不计全原生数值忠实回放。 |
| `combat-drone-carrier-acquiring` | 独立：RuntimeDroneTests 逐项比对 559 项冻结观测；CarrierLossTests 保留原 8 s engage/击毁同边界与最初全在舱输入，另验待完成锁清除和公开回放。保留同一随机身份缺口，不增加额外审计或原 R1 通过。 |
| `combat-drone-orbit-journey` | 独立：RuntimeDroneTests 对原生1074项全比对；原拟合、12s 返回、30/60/90s 持续环绕、100s 无放出重攻击经公开 open/step/export/verify，并比较成员位置/速度/状态/order/目标及组资源；DroneOrbitTests 验证零分配。 |
| `combat-drone-orbit-bay` | 独立：RuntimeDroneTests 对原生788项及忠实公开回放比对；同拟合和12s 意图，returnToBay 入舱释放带宽，区别于仍 deployed 的 returnAndOrbit。 |
| `combat-drone-orbit-replacement` | 独立：RuntimeDroneTests 对原生828项及忠实公开回放比对；目标死亡、重复环绕、拒绝保留原任务、engage/回舱替代以及在舱/返舱中环绕拒绝。 |
| `combat-drone-orbit-owner-loss` | 独立：RuntimeDroneTests 对原生509项全比对及事件/状态逐位恢复；母舰23625000us 死亡后 orbit 清空为 null，成员 abandoned 留在太空减速、释放带宽。原生炮台随机身份不是公开 high:0，不计忠实公开弹道覆盖；DroneOrbitTests 另测公开 abandoned 生命周期、身份保留和 export/verify，不冒充同实验数值证明。 |
| `combat-heat-runtime-toggle` | 独立：仅离线 [Unchanged_capture_matches_every_observation_including_restore](../tests/NEngine.Engine.Tests/ThermalCombatTests.cs) 对原 schema20 的 461 项原生数值逐项比对并验证 snapshot/事件观测恢复，`CombatCases` 计一次通过；原来源 `heat_scenarios.json` 的 EFT、种子、全套 1/2/3/6/9/12 s 命令及 raw 均保留。原生随机身份 `eft-4` 不等于公开路径 `high:0`，公开 setup 无原生随机身份入口，故不计忠实公开回放；同文件 `Public_commands_observe_requested_applied_paid_cycle_and_replay` 是另一个控制（6 s 停用），不替代原实验或提供其独立数值证明。 |
| `combat-heat-self-burnout` | 独立：仅离线同一 [ThermalCombatTests](../tests/NEngine.Engine.Tests/ThermalCombatTests.cs) 对原 schema20 的 412 项原生数值及 snapshot/事件观测恢复比对；另有烧毁边界逐位事件/状态恢复与零分配回归，`CombatCases` 计一次通过。原 seed4065、`gun1` 随机身份及初始 0.1 HP 均保留；公开 setup 不接受模块初始耐久或原生随机身份，不计忠实公开回放，不以默认耐久/另一个随机样本替代。 |
| `combat-heat-neighbour-burnout` | 独立：仅离线同一 [ThermalCombatTests](../tests/NEngine.Engine.Tests/ThermalCombatTests.cs) 对原 schema20 的 1623 项原生数值及 snapshot/事件观测恢复比对，`CombatCases` 计一次通过；原 seed16503、`gun1`/`gun2` 随机身份、未激活 online 邻件 `gun2` 初始 0.1 HP 与烧毁后的三次拒绝保留。公开 setup 不能表达该初始耐久/原生随机身份，不计忠实公开回放，公共过载 smoke 不作替代。 |
| `combat-warp-native-local-endpoint` | 独立：`WarpCases` 对 [#724 保留并绑定的原生来源](../tools/capture/combat/warp_travel_scenarios.json) `warp-audit-local-endpoint` 全部九帧位置/速度/电容、离开/到达时刻与支付作原容差比对，计一次通过；[Public_travel_matches_native_snapshots_and_events_with_explicit_one_second_origin](../tests/NEngine.Engine.Tests/WarpTravelTests.cs) 保留原 All 5 裸 Rifter、500000 m 端点、零 offset，显式将原生 0 s 命令和全部观测平移至公开 1 s 后比对并 export/verify。此项为忠实独立公开覆盖，不增加原 R1 数字。 |
| `combat-cycle-end` | 独立：自含来源的旧命令配置，无单独来源 ID/schema；[CycleControlTests](../tests/NEngine.Engine.Tests/CycleControlTests.cs) 对实际原生 paid armor delivery 比对，保留原生立即清除 active 与缺少独立 auto-repeat 控制的精确参考缺口，不宣称全状态原生等价，不增加 `ne check` 或原 R1 通过数。 |
| `combat-parallel-locks` | 独立：自含来源的旧命令配置，无单独来源 ID/schema；[Parallel_acquisition_limits_cancellation_and_completion_match_unchanged_reference](../tests/NEngine.Engine.Tests/ParallelLockTests.cs) 对原生并行获取/限制/取消/完成进行公开比较及 export/verify，不增加 `ne check` 或原 R1 通过数。 |

以下 #719 schema21 三十项均仅为离线原生数值及 Simulation snapshot/事件恢复覆盖，
由 [SourceThermalTests](../tests/NEngine.Engine.Tests/SourceThermalTests.cs) 逐项原容差比对，
各有自己的 `CombatCases` fixture 和一次 `ne check` 通过，不增加原 R1 的公开通过数。
公开 setup 不能忠实表达原生模块初始 0.1 HP 和随机身份；不以默认耐久、另一个随机样本或公共 smoke 替代。
所有派生烧毁配置还逐位检查实际烧毁前后 snapshot/事件恢复及零 tick 分配，并非仅由支持标志推断。
导弹来源只比较 #147 裁决后适用的支付/热/来源字段，保留不兼容原生目标 HP 原值但不将其计作数值通过；
维修量仍遵守 #93 的叠加惩罚，未采用已知错误的冻结豁免。#727 no-stop 历史负证据原字节仍在 diagnostics；
正常合入 #753 后，`SourceThermalTests.Historical_no_stop_control_matches_full_native_source_and_snapshot_replay`
原地比对完整来源及 snapshot 恢复，沿用原 provenance/容差；不新增 fixture、`ne check` 或忠实公开通过数。

| 独立案例 ID | 记账及具体覆盖 |
|---|---|
| `combat-heat-source-missile` | 独立：仅离线/Simulation；导弹来源实时成本、周期、射程、适用来源字段及付费热切换。 |
| `combat-heat-source-local-armor` | 独立：仅离线/Simulation；本地装甲维修实时量、成本、周期及付费完成时点。 |
| `combat-heat-source-local-shield` | 独立：仅离线/Simulation；本地护盾实时量、成本、周期及显式 paid-stop 后回充，非 #727 长尾通过。 |
| `combat-heat-source-remote-armor` | 独立：仅离线/Simulation；远程装甲实时来源/接收者参数、射程及付费周期结束交付。 |
| `combat-heat-source-remote-shield` | 独立：仅离线/Simulation；远程护盾实时来源/接收者参数、射程及付费即时交付。 |
| `combat-heat-source-neut` | 独立：仅离线/Simulation；中和器实时量、成本、周期、射程及目标电容。 |
| `combat-heat-source-nos` | 独立：仅离线/Simulation；吸电器实时量、成本、周期、射程及双方电容。 |
| `combat-heat-source-transfer` | 独立：仅离线/Simulation；远程电容实时量、成本、周期、射程及实际交付。 |
| `combat-heat-source-ecm` | 独立：仅离线/Simulation；ECM 来源强度、成本、周期、射程及原生接收者观测。 |
| `combat-heat-source-damp` | 独立：仅离线/Simulation；阻尼来源实时属性与接收者锁距/扫描能力消费者。 |
| `combat-heat-source-disrupt` | 独立：仅离线/Simulation；干扰来源实时属性与接收炮台 tracking/optimal/falloff 消费者。 |
| `combat-heat-source-warp` | 独立：仅离线/Simulation；扰断来源实时属性及接收者 warpStatus 消费者。 |
| `combat-heat-source-web` | 独立：仅离线/Simulation；网子来源实时属性及接收者速度消费者。 |
| `combat-heat-source-painter` | 独立：仅离线/Simulation；标记来源实时属性及接收者签名消费者。 |
| `combat-heat-source-missile-burnout` | 独立：仅离线/Simulation；由 missile 来源派生，实际烧毁、后续 activate/overload 拒绝；付费飞行包另有规则回归。 |
| `combat-heat-source-local-armor-burnout` | 独立：仅离线/Simulation；由 local-armor 来源派生，实际烧毁、待交付维修取消与后续请求拒绝。 |
| `combat-heat-source-local-shield-burnout` | 独立：仅离线/Simulation；由 local-shield 来源派生，实际烧毁、来源清理与后续请求拒绝。 |
| `combat-heat-source-remote-armor-burnout` | 独立：仅离线/Simulation；由 remote-armor 来源派生，实际烧毁、待交付维修取消与后续请求拒绝。 |
| `combat-heat-source-remote-shield-burnout` | 独立：仅离线/Simulation；由 remote-shield 来源派生，实际烧毁、来源清理与后续请求拒绝。 |
| `combat-heat-source-neut-burnout` | 独立：仅离线/Simulation；由 neut 来源派生，实际烧毁、来源清理与后续请求拒绝。 |
| `combat-heat-source-nos-burnout` | 独立：仅离线/Simulation；由 nos 来源派生，实际烧毁、来源清理与后续请求拒绝。 |
| `combat-heat-source-transfer-burnout` | 独立：仅离线/Simulation；由 transfer 来源派生，实际烧毁、来源清理与后续请求拒绝。 |
| `combat-heat-source-ecm-burnout` | 独立：仅离线/Simulation；由 ecm 来源派生，实际烧毁、目标效果清理与后续请求拒绝。 |
| `combat-heat-source-damp-burnout` | 独立：仅离线/Simulation；由 damp 来源派生，实际烧毁、接收者消费者恢复与后续请求拒绝。 |
| `combat-heat-source-disrupt-burnout` | 独立：仅离线/Simulation；由 disrupt 来源派生，实际烧毁、接收炮台消费者恢复与后续请求拒绝。 |
| `combat-heat-source-warp-burnout` | 独立：仅离线/Simulation；由 warp 来源派生，实际烧毁、扰断效果清理与后续请求拒绝。 |
| `combat-heat-source-web-burnout` | 独立：仅离线/Simulation；由 web 来源派生，实际烧毁、接收者速度恢复与后续请求拒绝。 |
| `combat-heat-source-painter-burnout` | 独立：仅离线/Simulation；由 painter 来源派生，实际烧毁、接收者签名恢复与后续请求拒绝。 |
| `combat-heat-passive-absolute` | 独立：仅离线/Simulation；初始 0.35 资源，实际 extender/抗性/电池/双回充邻件烧毁，保留绝对资源锚并验证后续伤害/回充及恢复。 |
| `combat-heat-passive-clamp` | 独立：仅离线/Simulation；满资源对照，相同邻件实际烧毁，仅向减少后的容量裁剪再锚定，验证后续伤害/回充及恢复。 |

| 未支持冻结捕获来源 ID | 零通过数的输入边界 |
|---|---|
| `combat-heat-source-injector` | 未支持：**冻结捕获来源**；已编写输入，但 unchanged native assembler 拒绝过载来源准入；无原生 fixture/参考，不给 `ne check` 或原 R1 通过/排除信用。 |

#725 的注电运行期余项已由 #761 合入：来源资格采用上述 Pyfa/SDE 判定，热生命周期复用已接受的共享实现。
这不改变冻结 assembler 的拒绝证据；`tests/fixtures/injector-heat-lifecycle.json` 是编写的生命周期回归输入，
不是原生捕获、参考或额外通过信用，亦不证明冻结 assembler 接受过注电热捕获。
#726 已接通容量过渡并移除同架限制；普通结构原生消费者仍有参考缺口，8373.75 是推导值，不给原生捕获信用。

以下五个来源 ID 均由 `CombatProvenance.ValidateWarpAudits` 复用已有配置、原始压缩观测及绑定，
不重采数值；[WarpProvenanceTests](../tests/NEngine.Engine.Tests/WarpProvenanceTests.cs) 守住来源与单个 counted 入口。
它们均不作为独立 counted case，不给额外 `ne check` 或原 R1 通过数；保留原生成功、拒绝及差异，不将公开规则测试冒充同实验比对。

| 辅助来源 ID | 零额外通过数的证据用途 |
|---|---|
| `warp-audit-local-endpoint` | 辅助：仅支持上述一个 counted case 的原生端点参考及忠实公开比对；本来源自身不另计通过。 |
| `warp-audit-cancel` | 辅助：原生取消证据；`WarpTravelTests.Preparation_can_be_replaced_but_transit_cannot_be_teleported_or_cancelled` 使用其取消时刻，公开持久意图及 transit 拒绝仍是独立规则回归。 |
| `warp-audit-low-capacitor` | 辅助：原生低电量实际支付并到达的证据，`Timing_and_payment_match_actual_native_departure_samples` 抽查时长/支付；不将其写成拒绝或忠实公开全轨迹覆盖。 |
| `warp-audit-admission` | 辅助：原生 missing/short 路径与后续命令证据；公共短路径拒绝使用其原因，公开持久意图替换不宣称与原生后续命令逐项等价。 |
| `warp-audit-disruption-entry` | 辅助：原生 8 s 立即停用、8.1 s 离开证据；公开 cycle-end 停用的不同语义由 `Disruption_waits_for_actual_cycle_end_not_the_old_native_immediate_stop_contract` 明确分别断言，不冒充同轨迹通过。 |

### 12.1 游戏规则问题

1. 所有路径都遵守第 2 节的已知错误排除：已知错误的行为不成为标准答案，即使它是唯一有实现的一方。
2. 旧引擎和 Pyfa 一致，且不属于已知错误：直接采用。
3. 只有一方有实现（例如导弹飞行、建筑物只在旧引擎里有），且该实现不属于已知错误：采用它作为参考，置信度"中"，
   不需要另行证明它和服务器逐事件一致。不要求公开资料给出服务器内部的积分器、碰撞几何或事件顺序；参考给出的就是标准。
4. 唯一实现已知错误：不作为标准；issue 加 `needs-research`，研究会话按下述证据标准判定。
5. 两方都没有实现、SDE 没有修饰器、公开资料也没说它改属性：判定为"无静态作用"，置信度"中"，照常推进。
   不要求正面证据或证明"处理器从不写属性"这种无法证明的否定。以后发现反例，开 issue 回改。
6. 不一致、或会影响数值而以上都覆盖不了：issue 加 `needs-research`，由研究会话查公开资料自动判定。证据标准：至少一个一手来源
   （CCP 的 dev blog、patch notes、官方论坛 CCP 发言、SDE 数据本身），或两个相互独立且一致的二手来源
   （EVE University wiki、Pyfa/EOS 源码与注释、有数据的社区实测）。
7. 证据达到上述标准时（含第 3、5 条的判定），判定写成 issue 评论：问题、结论、每个来源的链接与引文、置信度（高/中）。
   issue 移除 `needs-research`，加 `auto-decided` 并回到 `ready`，可实施而不等待用户事前确认。
   影响参考比对的判定同时写进 `cases/DEVIATIONS.md`，依据栏注明"自动判定 #N"。
8. 研究后证据仍不够、或缺少只有用户能提供的输入时，才改为 `needs-user`，不进入 `ready`；
   评论写清查过什么、为什么不够和需要用户补充什么。它不是等待用户复查自动判定的标签。
   只有第 2、3、5 条都用不上、且影响可观察数值的问题才走这一步。
9. 用户随后复查 `auto-decided` 的 issue，确认或推翻判定；推翻时在 issue 里写"用户裁决"，
   coordinator 开 issue 回改实现及受影响的参考判定。此顺序是第 2 节的确认流程。
10. 本节的判定标准由用户批准。worker、coordinator 和审查会话不得自行收紧或放宽；认为需要改时，开 issue 加
    `needs-user` 说明理由，在用户回答前照现行标准执行。

## 13. 已确认

1. 正确性用容差比较（第 2 节）；Kernel、DetMath 和现有战斗差分保持逐位。
2. 第 10 节的删除清单。
