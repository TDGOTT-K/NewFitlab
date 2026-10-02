# 静态能力迁移边界

## 适用范围与证据等级

本文是 T107 的迁移调查与验收设计。机器清单见 `docs/contracts/static-contract.json`。
职责标签不构成新增公开 API，也不代表配装、CLI、MCP 或 UI 已经交付。
已确认方向来自 `ARCHITECTURE.md`、`docs/plan/requirements.json` 和主控决定 39；
旧行为只以冻结提交 `d45e7547f6daba2a9d94707ac30d85b2e60b59c8` 的已读源码为依据。
十六份冻结来源均用 git hash-object 与冻结提交的对应 blob 精确核对；
其 SHA-256、blob 和读取范围保存在机器清单，不以旧仓库当前 HEAD 作为来源。
构建环境状态见 `docs/requests/T107/oracle-environment.md`；源码调查不能替代运行差分。

初始包覆盖 DogmaGraph.cs 和 Serialization.cs；主控决定 70、88 批准十四份补读来源，
保守总包 256406 / 300000 字节，范围见 `docs/requests/T107/read-package.md`。
EveFitting.cs 仅读静态模型、安装、编译片段；未读 helper 不作为旧行为已证明的依据。
阶段一 R01～R09、R14～R15 全部保留，产品验收状态仍为 not_accepted。

## 原始属性、解释与文件入口

| 来源锚点 | 已观察职责 | 可独立迁移的边界 |
|---|---|---|
| DogmaGraph.cs:3～53 | 属性定义、物品实例、修改器、公式、trace/step | 实例身份与来源映射；原始属性和指标单位分开 |
| DogmaGraph.cs:63～92 | 图身份/有限值/引用/公式结构准入，取得图副本 | 在冷路径准入并取得所有权，不搬入热路径重复检查 |
| DogmaGraph.cs:101～202 | 单属性、全部属性和已有 trace 查询 | T103 接真实图/有序根，复用已有编译桥梁 |
| DogmaGraph.cs:205～229 | 常量、引用、二元公式和正值域 | 保留公式结构、读依赖次序、数值位和故障类别 |
| DogmaGraph.cs:232～261 | item/ship/char/other/structure 与五种 selector | EVE 规则适配器解析作用域；Kernel 不识别舰船 |
| Serialization.cs:10～23 | camelCase、重复/未知字段拒绝、64 层、非 null 文档 | 外部格式准入，与运行内部状态分开 |
| Serialization.cs:24～54 | 同目录临时文件替换；规范 JSON SHA-256 | 文件保存适配；JSON hash 不代替逐字段/逐位差分 |
| FittingCompiler.cs:16～166、FittingEditor.cs:6～89 | synthetic catalog、实例编译和纯编辑包装 | 与原生 EVE 类型、数据绑定分开，不能冒充真实 SDE 配装 |
| EveFitting.cs:8～40、172～257、259～465 | 原生输入、静态查询/编译、实例/人物来源 | 保留已绑定数据、遗漏技能政策、安装状态、查询完整性 |
| EveFitting.cs:720～739、814～865、1034～1053 | 安装限制、资源行、实例基值来源 | 安装准入与资源警告分离；类型模板 helper 的隔离仍需差分 |
| EveMutations.cs:23～124、EveImplants.cs:14～42、EveBoosters.cs:23～73 | 原生实例变异、脑插资格、显式副作用规划 | 单实例覆盖、原始来源、单位与确定输入，不引入消费随机过程 |
| EveEditor.cs:94～194、RevisionKernel.cs:19～67 | 原生候选、版本、历史、保存/丢弃和请求重放 | 同一候选及快照身份；事务故障按执行优先级比较 |
| FittingStore.cs:7～25、EveSessionStore.cs:9～66 | 协作锁内读取/转换/写入 | 仅成功且非重放写入；逻辑保存快照与会话文件写入分开 |
| EveCompiledFit.cs:9～47、EveMetricReadouts.cs:3～162、EveFitValidity.cs:5～14 | 图快照、有来源的指标读数、有效性投影 | 不把合法性、保存权限、指标可用性和运行准入合成一个布尔值 |

冻结求值器可见限制为 2048 个物品、50000 个修改器和唯一身份；这些是旧入口约束，
不是新产品舰数承诺。默认值必须有限，界限引用必须为已定义正属性 ID。
公式深度/节点上限来自未在初始包中的 DogmaGraphCopy；不猜其常数。

单属性求值先查成功缓存，再查物品/属性，再查访问栈（128）和循环，再取显式值或声明默认值。
修改器按 Operation、Id ordinal 排序；先依次求出所有来源，再计算惩罚和执行各操作。
非 stackable 属性的惩罚按组及增益/减益分别排名，幅度降序、Id ordinal 打破平局。
赋值操作 -1/7 只有来源原始 64 位相同才允许重复；+0 与 -0 冲突。
操作后才查询下界、上界；下界大于上界报 DOGMA_BOUND_RANGE；有效界限产生派生步骤。
依赖按 ordinal 排序；步骤保留实际操作顺序、effect/source 身份、公式、惩罚、before/after。

故障优先级是控制流顺序，不能只比较错误集合：来源默认值缺失、来源循环或公式失败可先于
目标赋值冲突；来源成功后，惩罚的除零又可先于赋值冲突。公式先左后右，首个故障终止。
原始算术非有限值的具体 fault 来自 AttributeEvaluator，未读其实现时不猜错误码。
成功缓存及根查询顺序影响递归边界；不能用最大 DAG 深度提前替代所有旧行为。

EvaluateAll 只主动查询物品显式属性与被修改属性；默认属性没有因此全部列出。
includeUnusedSkills=false 只跳过 category 16 的主动根查询，依赖仍可读取技能。
结果为求值器已有全部成功 trace；之前的查询及依赖缓存也在其中，失败不会回滚已完成缓存。
新结果完整性必须绑定请求根集合，不能用 trace 数量推断配装完整。

DogmaScope 对已准入舰船上下文的 structureID 返回空；未知 domain/function、缺失过滤器、
无效 context 和非舰船结构上下文明确报错，不能把不支持场景解释成零加成。
Wire 拒绝未知字段是旧解析器事实；它不替客户决定新文件的未知字段保留或迁移政策。
Wire.Write 的替换不能单独证明跨进程版本冲突保护、撤销或断电耐久性。

## 真实静态入口与保留语义

FittingCompiler 仅支持 schema 1、verification=synthetic 的目录；该入口的技能、变异和
资源逻辑不能替代 EveFitting 的原生 EVE 路径。原生请求为 schema 1，要求固定 BuildNumber、
OmittedSkills=untrained；技能等级 0～5，必需技能也以零级进入图，来源区别于显式技能等级。
舰体、module、charge、skill、implant、booster 有独立图身份；装备与弹药 OtherId 双向绑定。
Online/Active/Overheated 是固定静态输入，静态加成不代表运行时已付款或战斗资格。

EveMutations 接受 native-mutated-instance-v2 的绝对变异数值，不是百分比或随机种子。
Apply 先核验版本、集合形状和有限数值；Resolve 核验官方映射、同组/类别和 effect family 后，
Apply 再核验原生资格、结果类型、完整属性集合及闭区间，最后才修改传入实例。
来源带 instance/base/mutaplasmid/attribute 身份，
结果类型的技能需求和元数据覆盖原类型；不将其当服务器物品认证。
边界用十进制 round-trip 源值精确乘积再一次转 double，不能改成 a*b、epsilon 或 clamp。
此文件只写目标节点，类型模板是否完全隔离仍由未读 EveSourceTemplates 与 T103/T106 夹具证明。

永久脑插要求 category 20、显式 331 槽位 1～10、unit 136，非增效剂；重复槽位进入 Errors。
增效剂要求 category 20/group 303、显式 1087 槽位 1～32 及正持续时间；重复槽位也进入 Errors。
EnabledSideEffects 是静态规划选择：省略为 []，显式 null、重复或非本物品 effect ID 拒绝。
概率必须显式、有限、unit 127、在 [0,1]；持续时间由 unit 101 毫秒转秒。
只应用声明选择的副作用，不在静态查询中抽签，也不宣称药效已实际触发。

安装槽位/重复槽位、炮台/发射器硬点、maxGroupFitted、maxGroupOnline、maxGroupActive
各有独立检查和错误；maxGroup* 的正数限额取最小、零表示该项不限制。
槽位或硬点容量为零仍拒绝对应安装，不能套用 maxGroup* 的零限额语义。
离线装备仍占安装位置，rig 不可离线。CPU 为 ship/49 对 ship/48，PG 为 ship/15 对 ship/11；
校准为所有安装 rig 的 1153 之和对 ship/1132，不因离线而扣掉。超限返回 RESOURCE_EXCEEDED。

| 层面 | 冻结旧行为 | 迁移边界 |
|---|---|---|
| 默认原生编辑提交/逻辑保存 | 静态覆盖完整且仅有 SKILL_REQUIRED 错误可提交；其他安装错误拒绝；资源警告不拒绝 | 安装硬限制与 CPU/PG 可编辑警告保持；缺技能保存不授予使用资格 |
| 显式诊断草稿 | AllowIncompleteDraft=true 可保存分析 Errors 或不完整覆盖，解析/结构异常仍抛出 | 单独标明诊断草稿，不能用其 Committable=true 宣称配装合法或放松安装要求 |
| 校准超限 | 旧编辑器视为警告，可保存；旧 Compile 拒绝 RESOURCE_EXCEEDED | 记录旧事实，新校准编辑/提交策略仍待客户决定 |
| Validity | Errors 加 RESOURCE_EXCEEDED 是阻塞；有阻塞 invalid，否则覆盖不足 partial/IsValid=null | 不用 invalid 禁止编辑，也不用可保存宣称 valid；partial 不补 false/零 |
| 普通 Compile | 拒绝静态覆盖不足、任意 Errors 或 RESOURCE_EXCEEDED | 仅代表固定图准入；内部 online-transition 的溢出例外不开放为普通入口 |
| 读数可用性 | available/unavailable、Reason、Basis、Source/Dependency keys、SourcePaths、ExcludedSources | 零值可用与缺失分开；覆盖完整不证明所有公开指标可用 |

InspectAttributes 对 1～256 个唯一有序查询逐行保留状态；默认值需要 AllowDeclaredDefault。
未知定义、未知实例、不完整覆盖下未证明的属性、求值失败各有不同 reason。
EveCompiledFit 保留自身图及分析副本，ExportGraph 返回图副本、来源身份、图/配装/trace hash
与有序 EvaluationKeys；EvaluateBase 按原分析根读取已观察默认值，不能用 EvaluateAll 替换。
缓存 helper 正文未读；迁移只保留明确的 key/绑定和成功 trace 语义，不声称缓存已验证等价。

## 事务与文件兼容边界

原生 EveEditor.Preview 先验证会话/来源/现有草稿，再检查 open 和 revision，然后改候选副本；
BuildPreview 使用同一个 context 分析 before/after，返回 CandidateHash、BaseRevision、两份分析、
资源和指标差量。PreviewInput 可用零命令查看显式诊断草稿；普通编辑仍要求 1～128 命令。
资源取前后 ID 并集；缺失读数保留 null、State/Reason，不能补零或把比较标成完整。
Execute 的候选准入使用无附加 context 的固定分析，再按指定 context 投影结果；有上下文预览
不保证一定能提交，后续验收必须区分两者，只有同输入/同 context 的对应值和 trace 比较一致。

RevisionKernel 的顺序是：状态结构 → requestId → 操作内容 hash → 已有 receipt 的冲突或重放 →
open/revision → receipt 数量 → 非 apply 的 commands → 操作及候选检查 → revision+1/receipt。
外层 EveEditor 的 header、来源绑定、现有草稿验证发生在上述顺序之前。
相同 requestId 与内容即使 expectedRevision 已旧也可重放；不同内容先报 REQUEST_CONFLICT，
不能先统一报 STALE_REVISION。重放返回当前会话副本和原 AppliedRevision/AppliedFitHash，
不是把会话倒回首次结果；无新 revision、历史或 receipt，存储也不重写文件。

apply 推入 undo 并清空 redo；undo/redo 先校验目标再换栈；save 只将 Working 复制到 Saved。
discard 恢复 Saved 或 Initial 并清空历史：有 Saved 时仍 open，无 Saved 时变 discarded。
它是一个新的带 receipt 的事务，并增加 revision，不能用“取消预览”代替；预览取消只需丢弃候选。
会话文件在成功 apply/undo/redo 等之后也写入 Working；saved 快照只有 save 操作更新。
因此“草稿不污染保存”指不改逻辑 Saved；不能误写为磁盘会话文件永远不保留草稿。
history 上限 1000、receipt 上限 10000 是旧入口边界；任何失败保留原输入，溢出也不吞掉。

FittingStore.Locked 用同一 .lock 文件的 FileShare.None 保护整个 read/execute/write；
EveSessionStore 的 Inspect/Preview/Export 也使用该锁，Execute 仅在非重放成功时写入。
原生导入/创建有 requestId 内容及 initial hash 校验；文件已存在不直接覆盖。
这是所有参与者遵守该锁时的保护，不能推出非协作写入、断电耐久或跨机器文件系统保证。
原生读取拒绝 reparse point，并引用 EveLibrary.MaximumSessionBytes；本包未读文件库，
不猜该常数或库迁移语义。

原生 EveFitDocument schema 1 保留 Source(BuildNumber/ArchiveSha256/IndexSha256/RuleVersion)、
FitHash、Snapshot(saved/working) 和 AllowIncompleteDraft；Import 校验 hash、snapshot 和完整绑定，
saved 导入建立 Saved，working 导入建立未保存会话。无 Saved 的 saved 导出报 NOT_SAVED。
通用 synthetic EditSession/Catalog/Blueprint 与原生 document/session 是不同格式；
同为 schema 1 不表示互通。读取到的版本拒绝不能扩大为客户已经取消其他历史格式兼容。

## 需求、职责与迁移依赖

| 需求 | 建议职责边界 | 保留字段/行为与阻塞点 |
|---|---|---|
| R01 | 静态输入准入 → EVE 图适配 → Dogma 编译 | ship/module/charge/skill 实例 ID、type、owner/location/other、Origin、UnitId；T103 真实适配 |
| R02 | 实例覆盖 → 独立静态图 | 完整绝对变异值、官方映射/范围、实例来源；类型模板隔离需 T103/T106 差分 |
| R03 | 人物静态输入 → 加成来源 | 独立脑插/增效剂槽位、明确副作用选择及概率/单位；静态规划不抽签 |
| R04 | 编辑事务 → 预览 → 版本化提交 | 副本候选、校验上下文、取消预览与 discard 分开；请求重放优先于版本冲突；保留历史 |
| R05 | 安装准入与资源诊断分离 | 安装数量为硬限制；CPU/PG 超限仍允许编辑，给明确警告；不得统一变成编译拒绝 |
| R06 | 同版本资源读数与差量 | CPU/PG/校准 before/after/delta 与来源；校准超限是否阻止编辑待客户决定 |
| R07 | 原始 trace → 结构化指标解释 | 公式 AST、原始单位与物理单位转换、来源、步骤、故障；T103/T106 差分 |
| R08 | 有版本缓存与性能证据 | 记录编译/求值/解释/序列化耗时、分配与缓存命中；静态响应阈值未由本卡指定 |
| R09 | Host 静态服务 → CLI/MCP 薄适配 | 相同输入/根/版本的结果及错误一致；作业进度/取消与领域结果分离，未发布工具 |
| R14 | 草稿/预览/逻辑保存 → 会话文件适配 | Working 可持久化但不改 Saved；明确导出 snapshot；旧格式/schema/未知字段政策未决 |
| R15 | 同版本结果投影 → UI/无头消费者 | 值、解释、资源诊断和完整/部分结果一致；标明请求根、已完成根、失败位置 |

建议将静态服务分成输入准入、EVE 图适配、计算/解释、事务、文件五个职责。
Admission 负责外部结构与所有权；Dogma 负责通用图；Rules.Eve 负责 EVE 安装、技能、单位与来源；
Host 负责统一调用与版本，CLI/MCP 依照架构仅依赖 Host。当前不新增实现或更换 UI。
热路径使用已准入身份和枚举；JSON、字符串格式/来源展示与文件 I/O 留在冷路径。

计算结果应绑定引擎、规则集、规则数据、输入身份与编辑 revision；预览、值、解释、资源诊断
引用同一候选快照。原始 double 逐位比较；展示舍入不反向参与计算。
缓存只可在上述身份及请求根/顺序一致时复用；不能沿用跨版本的成功 trace。
部分结果应同时给缺失根、失败类别/位置及已完成根，不能把空值填 0 或标成完整。
以上为迁移约束建议，现有桥梁的真实覆盖缺口仍由 T103/T106 的小卡处理。

## 客户未决与可独立推进项

| 未决项 | 真正影响 | 取舍前可继续 |
|---|---|---|
| 已存配装/剧本与脚本版本兼容承诺 | 要支持哪些历史版本、往返和迁移；未知字段保存/拒绝策略 | 盘点现有格式，保留原始输入与版本，不切换保存入口 |
| 校准超限编辑策略 | 超限候选可编辑警告还是提交硬拒绝 | 输出准确校准读数/差量，独立保持安装硬限制与 CPU/PG 警告 |
| 交付部署与首要工作流 | 本地/其他交付方式及用户首先完成的任务 | 统一无头服务职责和场景，不替客户选择 UI 或发布方式 |

本卡不取消上述兼容能力，也不因为这些未决项停止纯计算、解释和事务现状调查。
依赖未决项的实现与对外承诺在该点停住，由主控汇总真实产品问题。

## 八个代表性静态验收场景

这些是后续有界场景，尚未实际执行产品断言。每场景固定夹具、查询顺序、字段和退出条件，
必须绑定冻结源码与数据哈希。共同断言：double 原始 64 位、整数/身份/枚举精确相等，
故障同时比类别、位置与首发优先级；不能仅比较 hash、容差、摘要或警告数量。

| 场景 | 固定输入与操作 | 必需断言 | 来源与依赖 |
|---|---|---|---|
| S01 基础静态值 | 固定 build 的舰/装备/弹药/技能，显式/遗漏零技能、显式/默认属性，固定有序根 | 实例/OtherId、值位、Origin/UnitId、EvaluationKeys、默认值读取资格；缺默认值不补零 | EveFitting:259～440、EveCompiledFit:39～47、DogmaGraph；T103/T106，真实数据夹具待绑定 |
| S02 两实例变异隔离 | 两件同 result type 均具完整合法变异；只改一件 rolls；另测少字段、越界、缺 mutation 及十进制边界 | 另一实例和类型基值不变；完整属性/来源精确；输入/映射/属性集合/bounds 首发故障；动态类型缺变异拒绝 | EveMutations:23～124、EveFitting:339～345；T103/T106、官方 dynamicItemAttributes 数据 |
| S03 脑插与增效剂 | 同人物/技能；替换脑插、重复槽位；增效剂副作用 []、显式选择、null 各一项 | 槽位/资格错误、来源/作用域及值位；概率和毫秒→秒；null 与 [] 不混同、无随机消费 | EveImplants、EveBoosters、EveFitting:410～465；T103/T106 |
| S04 预览与事务 | 预览候选、取消、apply/save/undo/redo/discard；双编辑者同 revision；同 ID 同/异内容重试 | 副本隔离、同 context 值/trace 位；request conflict 先于 stale；重放不增版/写盘；有/无 Saved 的 discard | EveEditor:101～141、RevisionKernel:19～67、EveSessionStore:62～65；事务适配待拆卡 |
| S05 安装与资源 | 数量/位置/硬点边界，CPU/PG 等于/超过上限；已安装 rig 校准；正常/诊断草稿各一项 | 安装硬拒绝、CPU/PG 警告可保存；Validity/Compile/保存分开；资源/delta 位及缺读数 null；校准新策略未定 | EveFitting:720～739、814～865、EveEditor:186～193、EveFitValidity；T103/T106 |
| S06 解释与故障次序 | 小图覆盖赋值 ±0、来源故障与后续冲突、惩罚分组平局、下/上界；固定查询顺序 | trace 所有字段及有序步骤；来源先于冲突、左先于右；缓存深度边界与首发故障一致 | DogmaGraph:101～229；T103/T106；算术 fault 细节需依赖证据 |
| S07 一致无头与部分结果 | 同快照/根经 Host/CLI/MCP；全成功、后根失败、默认值未授权、不完整依赖；重复查询计时 | 同版本值/trace/读数 State/Reason/Basis/依赖与排除来源；失败/完成根显式，进度不冒充完整；固定性能样本 | EveFitting:208～234、EveMetricReadouts、DogmaGraph:196～202、ARCHITECTURE；T103/T106，Host 未发布 |
| S08 文件与草稿 | synthetic/native 格式分开；字段换序、未知/重复/null/过深；同锁竞争，working/saved 导出及绑定/hash 失配 | parser 类别、数组次序、成功事务写盘/重放不写盘；apply 不改 Saved、discard 恢复；NOT_SAVED/源失配及导入重试错误次序 | Serialization、FittingStore、EveSessionStore、EveEditor:153～185；持久适配小卡、兼容决定 |

S05 校准超限策略、S08 新格式兼容政策只能在客户决定后补对应通过条件。
其余边界、差分字段与最小失败夹具可先固定，不必暂停整张迁移任务。
结构化指标公式 AST 的入口在未读 helper 中，不能把 readout 的 Basis/引用当完整 AST 已交付。
S01～S08 的具体 SDE 类型/数据 hash 和领域运行回执由后续小卡绑定；本卡不伪造执行记录。

## 验收口径

固定工程套件为 board verify build、dotnet、handoff；原始回执留在工作树，不入源码提交。
现有通用/有限属性断言只能证明其覆盖范围，不能替代上述八场景的真实 EVE 产品验收。
失败保留最小复现与 blocker，最多两轮针对性修复，不关闭审计、跳过断言或放宽数值门槛。
主控按实际 diff/语义独立评审、集成复验后接受 T107；此接受也不把需求状态改为产品已可用。
