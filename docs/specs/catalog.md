# 冻结机制与需求覆盖目录

本目录给出机制、政策和需求的后续去向，不实现机制，不表示产品可用。
机器目录为 [mechanisms.json](mechanisms.json)，能力分母来自
[requirements.json](../plan/requirements.json) 的 27 项；R01～R15、P01～P06、Q01～Q03、M01～M03 均保留。
EXP-GAP-916～919 单独保留，未定阶段。冻结资产、准备测试和任务数量均不换算产品完成率。

## 证据与读法

冻结提交是 `d45e7547f6daba2a9d94707ac30d85b2e60b59c8`，由 `./ne.ps1 oracle` 导出并构建，
SDK 为 10.0.401；原版 oracle 未打 DetMath 补丁。文件名索引为 `rg --files oracle/raw/src`，
含 530 个文件、521 个 C# 文件。索引与两份正文的 SHA-256 记录在机器目录中。
文件数只描述这份导出，不证明它含旧项目全部 UI、适配器或产品流程。

只读了 `Simulation.cs` 和 `Attributes.cs` 正文；其余路径只核对冻结文件名。
阅读包 `python scripts/board.py packet T101` 为 162119/300000 UTF-8 字节。
没有新增旧源码正文阅读；后续需要正文时由主控补入相应卡包，不沿候选路径通读。

机器目录的 `entry_anchor` 中 S 是冻结 `Simulation.cs`，A 是冻结 `Attributes.cs`；
数字是该冻结文件的行号。路径存在和主干调用存在，并不能证明被调用函数的完整语义。
S 的类型注释明确写有 synthetic teaching profile；A 默认 `Verification` 也是 synthetic。
真实 EVE 图/接收器仍需限定正文与 oracle 差分，不能把通用属性或采样测试当机制验收。

| 状态 | 含义 |
|---|---|
| frozen | 已定位冻结候选文件/入口；旧完整语义未必核验，新引擎能力仍未验收 |
| missing | 限定索引和两正文未建立完整能力证据；相关路径不能充当等价实现 |
| deferred | 明确后置而保留；阶段/小卡可以待细化，不能删除需求 |

当前目录有 48 行：38 行 frozen、3 行 missing、7 行 deferred。
其中两行仅保留采矿/探索旧资产，未确认产品阶段，不增加或减少 27 项能力分母。
这不是对旧引擎全部机制的穷举，也不是对新引擎完成数量的统计。
每行包含冻结路径、分层归属、阶段、任务入口、候选夹具和未明项。
`frozen_paths` 对 missing/deferred 行仅是相关线索；未定位时保留空数组，不编造源码。
`task_route` 指已有准备/首批入口，后续完整实现仍由主控拆小卡；它不扩大那些卡的允许路径。

## 需求去向

| 需求 | 目录入口 | 后续入口与未定项 |
|---|---|---|
| R01 | attribute-model | T103/T107：真实配装、技能、实例身份/来源/单位 |
| R02 | mutations | T107：深渊变异、实例隔离 |
| R03 | pilot-augmentation | T107：脑插/增效剂及消费边界 |
| R04 | fitting-transactions | T107：编辑/预览/撤销/取消及并发版本冲突 |
| R05 | fitting-legality | T107：安装硬限制与 CPU/PG 可编辑警告分离 |
| R06 | fitting-legality | T107：资源差量；校准超限编辑策略未定 |
| R07 | attribute-model、static-explanations | T103/T107：结构化公式、单位及来源 |
| R08 | workbench-jobs、performance | T106/T107：静态迭代和战斗性能分别验收 |
| R09 | workbench-jobs | T107 调查后拆无头/CLI/MCP 一致能力与进度小卡 |
| R10 | script-decisions、control-visibility、target-lock-sensors | T101/T102：观察/Memory/意图/多实体；脚本兼容未定 |
| R11 | boundary-clock、motion-propulsion、navigation-transit | T102/T201：三维运动、相对角速度与采样时钟 |
| R12 | boundary-clock、checkpoint-replay、determinism | T102/T106：完整 EVE 续跑/分叉/固定随机流/批量种子 |
| R13 | causal-research | T102/T106：时间/空间/因果查询和反事实领域适配 |
| R14 | fitting-persistence | T107：草稿/预览/保存、未知字段；格式兼容未定 |
| R15 | static-explanations、workbench-jobs | T107：UI/无头读数一致及完整/部分结果 |
| P01 | control-visibility、target-lock-sensors | T102/T203：持续多舰接管/交还、视野与资格；命令时延未定 |
| P02 | editable-scenario | T102：独立可编辑派生剧本；瞬态保留/历史精度未定 |
| P03 | station-basics | T101/T102 后拆阶段二站闭环小卡，不能推到阶段三 |
| P04 | gates-structures-station-expansion | 阶段三：星门、建筑、扩展站服务 |
| P05 | cross-system-combat | 阶段四：跨星系战斗 |
| P06 | script-matches-ranking | 四阶段之后：脚本对战、匹配与排位 |
| Q01 | performance | T106 后固定 B1/B2；100 舰加附属实体，每 tick 最大 ≤1000ms |
| Q02 | determinism | T104/T105/T108/T109/T106：完整数学、补丁 oracle 与跨机器位证据 |
| Q03 | attribute-model、static-explanations、rules-trace | T101/T103：默认 EVE、派生规则、按需重放解释 |
| M01 | turrets～damage-defense 六行 | T204 是首批炮台/伤害入口；导弹/炸弹/特殊武器仍须小卡 |
| M02 | drones、fighters、fighter-services | T205 是基础无人机入口；舰载机/成员/多能力/服务仍须小卡 |
| M03 | 电子战、模式、远修、资源/维护等十一行 | T202/T203 是首批入口，不能覆盖全部复杂机制 |

## 六类人工核对

| 类别 | 冻结证据 | 候选夹具与仍需核验 |
|---|---|---|
| 炮台 | S:496 激活；S:666 TurretResolved；Turrets.cs 文件名 | 固定种子/序号、三维角速度/射程、零距离拒绝；公式/采样域正文未读 |
| 导弹 | S:351 在途循环；S:378 应用；S:1133 运动；MissileApplication.cs 文件名 | 发射后效果变化、AOE/到达/到期/目标离场同刻；寿命/应用/事件逐位差分 |
| 无人机 | S:735 Reconcile；S:919 控制资格；S:977 发射/召回；Drones.cs 文件名 | 主人+5 架独立实体，任务/召回/死亡/离场；带宽、控制范围、返航正文未读 |
| 舰载机 | S:401 成员伤害；S:660 攻击；S:956 服务；Fighters.cs 文件名 | 编队/成员、多能力/冷却/损失/召回/服务；不能当成放大的无人机 |
| 控制/视野 | S:225 阵营观察；S:913 revision/归属/空间资格；Sensors.cs 文件名 | 持续接管多舰直到交还；全知可见不授权行动或脚本全知；完整新政策证据 missing |
| 站服务 | S:899 意图 switch；S:956 是舰载机服务；AmmoCargo.cs 文件名 | 阶段二出站→耗弹作战→停靠→无限补给→再出站，服务耗时可配置；完整站基线 missing |

导弹主干在检查 `ReadyToImpact` 前处理范围伤害、到期和目标不在场。
炮台主干在激活取样后发出解析事件，再汇入同刻伤害分组。
这些只是已读主干事实；嵌套调用、来源故障优先级和同刻冲突仍由 T102/T106 的固定夹具核验。

空间站的缺口不会以 `ServiceFighter`、船内 `ReloadAbility` 或普通 `SpatialTransit` 填补。
P03 已确认无限供给、可配置服务耗时，必须留在阶段二；P04 才扩展完整建筑和站功能。
新政策没有等价冻结基线时，后续卡需先固定政策规格与有界断言，不能编造 oracle 差分通过。

## 后置和范围边界

| 保留项 | 相关冻结线索 | 去向/缺口 |
|---|---|---|
| EXP-GAP-916 地点/战前做点 | Navigation.cs、WarpEntry.cs | 后置、阶段未定；导航不证明地点/书签流程 |
| EXP-GAP-917 跃迁舰队成员 | SpatialTransit.cs、CarriedEntities.cs、GroupMicroJump.cs | 后置、阶段未定；附属携带/群体微跳不是舰队成员跃迁 |
| EXP-GAP-918 共享机库补给 | FuelStorageAccounts.cs、FighterService.cs、AmmoCargo.cs | 后置、阶段未定；共享燃料/舰载机服务不是机库补给，也不能并入 P03 |
| EXP-GAP-919 逃生舱与战斗接续 | OrdinaryShipDestructions.cs、Model.cs | 后置、阶段未定；死亡记录不证明舱/控制接续，BreacherPod 不是逃生舱 |

采矿/收集/打捞/晶体和黑客/定向扫描/探索探针保留在两行冻结资产中。
本目录不因旧文件存在而擅定其产品阶段，也不删掉线索。
持续世界、单机玩家模拟器、自动优化、远程算力和社区插件平台仍是扩展方向，不是当前确认范围。
部署及首要工作流仍待产品决定，不从 CLI 样板推导最终交付形态。

## 后续验收边界

本卡的 build、dotnet、handoff 是目录交付的工程检查，不是 EVE 战斗、性能或跨机器验收。
语义检查需逐项核对 27 项能力映射、四项 EXP-GAP、每行字段/真实冻结路径及六类证据层级。
后续旧语义夹具必须固定输入、种子、序号、字段、边界和运行预算，逐位比数值、逐序比事件，
故障比较类别及优先级；不得以容差、警告、跳过或自写期望公式替代冻结 oracle。
最多两轮针对性修复仍不能判定时，提交最小复现和 blocker，由主控处理。
目录评审后由主控生成未覆盖的小卡；未拆分能力仍留在分母，纵切注册门控不因本目录自动开启。
