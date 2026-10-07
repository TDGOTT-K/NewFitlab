# 隔离数学补丁 oracle

## 身份与机械替换

默认消费者使用 oracle/raw，冻结提交为 d45e7547f6daba2a9d94707ac30d85b2e60b59c8，
detMathPatched=false。独立补丁存于 oracle/patched；诊断副本只存于工作树 .tools。
原始归档 SHA256 固定为 83ae3c32fcb3df2ded2993e681d3ee59be80f9218dd8e9b74da14f0851a94e3a。
工具核原版 commit、SDK、完整源码/输出集合，并逐文件比对固定归档原字节。
不修改旧仓库、原版导出、内核公开 API 或默认消费者路径。

消费主控批准的 oracle-math-consumption.md 十份源码，以及 hyperbolic-oracle-consumption.md
两份超曲源码。每份按批准 SHA256 校验，原字节复制到 patched Core 的 DetMath/ 子目录，
记录来源路径、字节数、SHA256、commit/blob，保留许可及 internal 入口；没有 Kernel DLL 依赖。
新增 Asinh/Log1p 精确绑定提交 e39c86f108f11ee05f8ddc41ba467e0ec3dd3749 及批准 blob/bytes。
不复制 CompiledSampleKey、运行状态或游戏模块。

固定 SDK 10.0.401 的 Roslyn helper 只输出语法位置、Math token 与参数数目，
不打印其他冻结正文；忽略字符串/注释伪调用，拒绝别名、静态导入、遮蔽与语法错误。
按 UTF-8 字节位置机械替换 Exp/Log/Pow/Sin/Cos/Atan2/Acos/Atan/Asinh 的接收者，
参数、括号、求值次序和其他字节不变。TargetLocking.cs:19 的 Asinh 也必须替换。
Attributes.cs 惩罚返回式用固定 StackingPenalty.ForRank(rank)；
原负 rank 校验及 STACKING_RANK 错误不变，不重新计算惩罚表。
其余 IEEE 基础操作和常数保留；未支持调用或重载一律拒绝，没有残留例外。

## 构建、封存与检查

```
./ne.ps1 oracle
./tools/build-patched-oracle.ps1
./tools/oracle-patch.ps1 -Action check -RequireOutputs
python scripts/board.py verify build
python scripts/board.py verify dotnet
python scripts/board.py verify patched-oracle
python scripts/board.py verify handoff
```

先生成/封存两套资产，再按上述顺序串行验收，预算为 180/180/60/60 秒。
build 必须退出后才启动同树 dotnet；验收过程中不生成、修复或重 seal 被绑定的资产。
patched-oracle 仅执行 check -RequireOutputs，前后均核完整身份、source_files 和 outputs。
board 显式绑定 patched 源集合（排除目录名 bin/obj）和全部输出（无目录名豁免）。
新增、删除、修改或嵌套输出污染均使证据失效；实际路径和计数取自完整清单。

oracle-patch 支持 inventory/apply/check/seal，默认 apply；目的地仅允许工作树 oracle/.tools
的独立子目录，禁止与原版重叠。幂等 apply 重建完整预期并核现存集合，拒错不自动覆盖。
RequireOutputs 必须同时具备 NEngine.Core.dll 和 deps.json，并核实际输出集合及每项 SHA。
清单记录每处旧/新 SHA、替换位置/计数、十二份来源、全部源和输出；重复 apply/build 原字节稳定。
patchVersion=2，blocking_remaining 为空、mathPatchComplete=true；
usableAsDifferentialReference=true 仅表达隔离数学参考候选资格，不是 T105 接受证据。
实际数学参考可用还须主控独立审查、集成接受以及四个 current suite。

SDK 默认工作树或冻结旧仓库的已验证 10.0.401；可用 -Dotnet 指定同版本宿主。
原版首次导出的 Git 所有权拒绝仅用进程内追加精确 safe.directory 解决，不改全局配置。
隔离 Core 使用原项目/锁文件、Release、单 MSBuild、RestoreLockedMode=true、
UseSharedCompilation=false，警告视为错误。任务包缓存与共享原生 HTTP 缓存沿用实际环境，
不改源、锁、审计、TLS 或门槛。

## 有界双轨断言

测试只加载预先封存的两个实际 assembly，以独立 load context 绑定 patched 数学方法。
重复构建及拒错测试在 .tools 独立副本执行，原版/补丁清单、全部源和输出前后均不变。
原版直接消费者涵盖惩罚表、炮台 Chance 和采样；数学原语的原版轨使用同一 Windows CRT。

- 惩罚 rank 0～199、10000、int.MaxValue 原位一致；负 rank 比错误类型、Code 和消息。
- Sin/Cos 沿用 T108 的 4096 固定输入、fdlibm SHA256 及 CRT ≤1 ULP；特殊值原位比较。
- Atan2/Atan/Acos 沿用 T109 固定种子与每入口 4096 输入、端点、比例、分段及 NaN 位。
- Asinh/Log1p 沿用 T111 七类固定断言：零/子正常/非有限位、NaN 符号/载荷、分段邻值、
  有限极值、固定 4096 Asinh 输入、逐位奇对称、Log1p 定义域及 27 个 Decimal 舍入参考。
  实际调用 patched assembly，普通值 ≤1 ULP，不以 Kernel 测试替代消费。
- Exp/Log/Pow 保留 DetMathTests 固定种子、范围、数量及全部特殊位断言。
  Pow(2,-1075) 按主控决定 159 单列：准确输入位、原版位=1、补丁位=0、两者有限、恰 1 ULP；
  既有特殊位及 Kernel tie-to-even 断言不变。
- 属性故障比类别和优先级：除零、非有限、单位冲突前的除零、左表达式先于右除零。
  64 个炮台值比数学精度，采样原位一致；此范围不是完整游戏等价。
- 十二份原字节/来源/许可/internal、Asinh 纯接收者替换、零残留、完整资产集合、
  重复构建清单稳定与拒错源/污染/缺 DLL 均实际断言，无跳过或降低容差。

生成 oracle、.tools、evidence/result/log/TRX 保留于工作树，不纳入源码提交。
Windows 固定数学通过不代表 Tan、完整 EVE、Linux/跨机器、100 舰性能或产品能力完成，
不解除领域迁移与运行注册门控。
