# 有限差分夹具与领域投影目录

`tests/fixtures/catalog/manifest.json` 固定八项基础夹具、来源 SHA-256、投影字段、边界和预算。
20 是夹具上限；B1/B2 是不可运行的性能候选，不计入这八项，也没有伪造输入或结果。
通用 schema、逐位比较器与有界运行器继续使用 `NEngine.Testing`。

## 可运行范围与判据

| 夹具 | 比较两侧 | 固定边界（微秒） | 实际覆盖 |
|---|---|---|---|
| attribute-relay-four-boundaries | 冻结 DogmaEvaluator / 编译图→Sample 模块→结算→只读属性 | 1/2/3/4 | SetBase、增加/改变/删除动态修改器后的 ship/1 根值 |
| paid-effect-renewal | 提交的参考记录 / 新运行的原版 oracle | 0/1000000/2000000 | 到期保护参与成本取样、续费和开始/结束事件次序 |
| paid-effect-renewal-no-ammo | 同上 | 0/1000000 | 弹药与电容同时不足时 NO_AMMO 优先 |
| renewal-warp-entry | 同上 | 0/1000000 | 续费失败后速度上限、进入资格、支付及实际离场 |
| two-team-decisions | 同上 | 0/1000000 | 两队先完成观察/决定，再应用动作 |
| aoe-missile-arrival | 同上 | 0/1000000 | 到达候选先被 AOE 摧毁，未产生命中 |
| bomb-fuse-aoe | 同上 | 0/1000000 | 同刻脉冲先毁脆弱炸弹，幸存炸弹引爆 |
| mutual-lethal-tail | 同上 | 0/1000000 | 双方伤害取样后死亡及重装/效果/锁尾处理 |

属性项复用原四边界测试的输入源码及其 SHA，而非新增战斗机制；没有随机采样，seed 为 null。
补充适配器使用同一 GraphFixture、四个操作与真实 EngineSession，只为访问真实根值进行字段变异。
原测试仍实际执行。单次成对比较最多四边界、五秒，不以自写期望数值代替旧求值器。

七项参考记录原字节来自已接受的 T102 提交 `c9b6dd23c5a406bb859b4c55861f09d098927d61`。
目录引用原 manifest 和七份 input/oracle 对，逐项绑定 SHA，不复制、改写或重新捕获它们。
来源固定 `d45e7547f6daba2a9d94707ac30d85b2e60b59c8`、SDK 10.0.401、detMathPatched=false。
原回归验证捕获时 DLL 身份；当前原版 DLL 与实际 ORACLE.json、被冻结的源码哈希另行核验，
不要求不同工作路径的重建 DLL 等于捕获时 DLL。七项 seed 均为 102，单次最多三边界、十秒；
合计十五个边界。固定 dotnet 套件另提供 180 秒外层预算。

这七项是 reference_record_regression：一侧加载固定记录，另一侧真实运行冻结 Simulation。
它们没有独立新 EVE 战斗 adapter，不能改称新 EVE 领域等价。T110 仍 blocked，正式注册关闭。
属性项属于真实成对属性差分，其 Sample 模块也不代表 EVE 战斗已迁移。

## 投影来源和覆盖

目录 `projections` 列出字段名、ScalarKind、来源成员、身份与集合次序。
来源入口限定为原 AttributeBoundaryDifferentialTests、GraphFixture、BoundarySnapshot、
OracleBoundaryAdapter 和 BoundaryFixtureData；这些文件的字节身份一并绑定。
边界时间直接取 World.TimeUs，运行器要求等于请求边界；属性时间取实际推进的事件边界。

| 投影 | 来源与身份 | 次序 |
|---|---|---|
| attribute | DogmaEvaluator 的 ship/1 Value / EngineSession 注册属性根槽 | 单根状态 |
| state | World 的 revision/决策时刻/事件序号，以及 Simulation 边界数/预算状态 | 单边界状态 |
| ships | World.Ships，Id；资源、能力速度、空间状态、位置/速度/命令三轴 | 身份 ordinal |
| abilities | Ship.Abilities 与 Capabilities.Abilities，ship/ability；资源、周期、重试/重装 | 身份 ordinal |
| effects | World.Effects，Id；规则/通道/状态、时间、激活 ordinal、事件序号及 cause | 身份 ordinal |
| missiles / bombs | World.Missiles / Bombs，Id；存活、到达/引信、伤害和位置 | 身份 ordinal |
| locks | Ship.Locks / LockProgress / CompletedLocks，ship/target | 身份 ordinal |
| commands | World.Commands 的 key/value，命令身份及 hash | 身份 ordinal |
| warpRequests | World.WarpRequests，Id；状态和完整进入/支付取样 | 身份 ordinal |
| spatialTrips | World.SpatialTrips，Plan.Id；状态和完整行程 | 身份 ordinal |
| repairs | World.Repairs，Id；四个行字段仅有来源，实际集合全部为空 | 身份 ordinal |
| observations / decisions | FixtureController 的真实 Observation / Decision，team/time | 原始序列 |
| events | Simulation.Events，Sequence；类别/原因/cause、数值和完整载荷 | 累计原始序列，保留重复 |

这是这八项夹具需要的投影，不是完整 WorldState 或持久文件契约。
边界 schema 固定为 `BoundaryShape.Schema` 的 t102-frozen-boundary-v1；属性 schema 固定为
attribute-root-v1。两者都独立于实际值和保存记录的 Keys，不能随两侧缺字段一起缩小。
Keys 只用于核对独立字段目录与实际快照字段一一对应。

数值按原始 binary64 比较，含正负零和 NaN payload；不加容差、不把差异降为警告。
来源中的可空数字使用原适配器的值加 present 字段；不重新解释原默认值。
Observation、Decision、重试、跃迁取样、行程及完整 CombatEvent 使用现有精确 JSON 序列化，
其中 double 为 16 位十六进制位串，整个有效 JSON 文本参与比较。
嵌套差异报告在对应载荷字段，例如 `warpRequests[0].paymentJson`，不伪称比较器会给出叶路径。

## 有限变异断言

变异只作用于新运行的真实 oracle 快照副本，不改变冻结输入、参考记录或适配器。
原边界 schema 有 109 个字段：105 个有真实行/状态可测，维修行的四字段没有可运行覆盖。
105 个字段逐项删除，断言精确 ProjectionContractException.Path；逐项改变真实值，
断言不相等、唯一差异及其实际路径。整数/double 翻转一位，布尔翻转，普通文本改值。
属性根在四个真实边界同样删除 value 和改变一位，断言 `state.value`。

七个 JSON 字段使用目录固定的真实夹具/边界/叶路径：
retryAtUs、maximumSpeed、budget.requiredGJ、travel.timing.totalSeconds、
ownedShips[0].velocity.x、intents[0].velocity.x、事件 amount。
有效 JSON 中只删除该真实叶，或只改变其整数/位串；恢复该叶后必须与原 JSON 结构完全一致，
证明不是追加坏字符串或改变其他值。载荷字段整体缺失另按固定 schema 拒绝。

十三个集合逐项省略均断言精确错误路径，实际为空的集合优先使用真实空快照。
repairs 全部为空，只证明该集合不可省略；不制造维修行，不声称维修机制或尾分支覆盖。
真实累计事件换序必须失败；真实 NO_AMMO 类别、ammo=0、cap=0 一并断言其优先级。
共享比较器的缺/增字段、错类型、重复身份、正负零、NaN、事件换序及截断反例保留并运行。

## 性能候选和未完成范围

B1 的目标为 100 舰，每舰五架无人机：500 附属实体、600 总实体。没有真实输入或结果，
actualInput/actualCounts/results 均为 null、status=blocked，不把目标数填成已运行数。
B2 的目标舰数为 100，混编构成和附属实体数须从未来实际输入统计；当前为 null、blocked。
两者保留十秒预热、三百秒样本，以及每个一秒模拟 tick 最大墙钟时间 ≤1000 ms 的门槛。
准备样板吞吐、基础夹具执行时间不替代 B1/B2 性能数据。

跃迁夹具是受控常量图而非 SDE 配装，未验受扰/部分支付/到达；导弹未验 defender 或寿命优先级；
维修尾分支、完整重复端点语义、其他机制、Linux/异构机器和完整 DetMath 仍未覆盖。
T106 的固定验收只证明目录来源、已有基础比较及投影反例；主控集成复验后才接受本卡。
