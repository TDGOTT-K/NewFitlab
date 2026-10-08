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
  这是唯一的记录手续。真正改变游戏规则理解的条目交用户确认。
- 旧引擎已知错误的行为，不作为标准答案。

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
   技能、植入体、舰船、已装填弹药按 passive 处理。不为单个效果写启用判断。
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
7. **派生数值** `FitStats`：读最终属性的纯函数，算 DPS/齐射、EHP（各伤害类型和全向）、
   维修量与持续坦度、电容稳定性、速度/起跳时间、锁定时间、传感器强度、无人机带宽等。
   每个数值对应案例库里的一个统计量名称。
8. **解释**：属性程序本来就知道每个槽有哪些修饰；解释由它直接导出
   （来源物品、效果、运算、是否受惩罚及惩罚位次），不另写一套解释计算器。
9. **编辑**：改配装就整体重编译，目标 10 ms 以内；暂不做跨编辑增量。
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

## 8. Host 与性能

- `EngineSession`：`LoadStatic(build)`、`EvaluateFit(FitInput) → FitResult`
  （属性、FitStats、FitIssues、解释）、`RunScenario(...) → 事件流和快照`。
  CLI 和 MCP 只负责序列化；输出 JSON 的 schema 由 Host 定义，供 EVE-FitLab 使用。
- 性能门槛（CI 每晚跑，超限即失败）：

| 项目 | 门槛 | 设计目标 |
|---|---|---|
| 加载静态库 | 1 s | 0.3 s |
| 单个配装求值 | 10 ms | 2 ms |
| 100 舰战斗，每个 1 s tick | 1 s | 0.2 s（给脚本留余量） |
| 战斗热路径每 tick 分配 | 0 | 0 |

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
| 每个 PR 手写测试新增行数不超过源码新增行数（案例数据不计） | CI 统计 diff |
| 不接受只改文档的 PR（`DEVIATIONS.md` 和 `docs/ARCHITECTURE.md` 除外） | CI |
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

之后由 Sol 主跑：按 `ne check` 的失败分组和 `effects-coverage.json` 的缺口领任务，直到通过率和性能都达标。

## 13. 已确认

1. 正确性用容差比较（第 2 节）；Kernel、DetMath 和现有战斗差分保持逐位。
2. 第 10 节的删除清单。
