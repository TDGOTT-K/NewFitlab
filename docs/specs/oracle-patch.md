# 隔离数学补丁 oracle

## 身份和消费边界

默认 oracle 是 `oracle/raw`，冻结提交为
`d45e7547f6daba2a9d94707ac30d85b2e60b59c8`，`detMathPatched=false`。
补丁目标独立存放在 `oracle/patched`；测试的拒错副本只存放于工作树 `.tools`。
工具不修改旧仓库、原版导出、内核公开 API 或默认消费者的路径。

原始归档 SHA256 固定为
`83ae3c32fcb3df2ded2993e681d3ee59be80f9218dd8e9b74da14f0851a94e3a`。
工具先验证原版 commit、SDK、完整源码集合和输出集合，再从该归档逐文件核对实际源字节。
不能通过同时修改原版源码及其自报 manifest 哈希绕过归档身份。

补丁使用主控批准的 `docs/requests/T900/oracle-math-consumption.md` 中十份数学文件。
每份按批准 SHA256 校验，原字节复制到 patched Core 的 `DetMath/` 子目录；
记录来源相对路径、字节数、SHA256、最近修改 commit 及 Git blob。
fdlibm 许可随原字节保留，Sin/Cos/Atan2/Acos/Atan 仍为同 assembly 的 internal 方法。
不复制 CompiledSampleKey 或运行状态，不增加 NEngine.Kernel DLL 依赖。

## 机械替换

`tools/oracle-patch.ps1` 用固定 SDK 10.0.401 的 Roslyn 编译并运行
`docs/requests/T105/OracleSyntax.cs`，只输出语法位置和 Math token，不打印其他冻结源码正文。
忽略注释与字符串中的伪调用；记录 UTF-8 字节位置、原始行号、方法及参数数目。
别名、静态导入、Math 类型遮蔽或语法错误拒绝，不用不完整正则猜测调用。

只将已实现且参数数目匹配的 Exp/Log/Pow/Sin/Cos/Atan2/Acos/Atan 接收者替换为
`global::NEngine.Kernel.Determinism.DetMath`。参数、运算括号、求值次序及其他字节不变。
`Attributes.cs` 的惩罚返回表达式改为固定 `StackingPenalty.ForRank(rank)`；
原来的负 rank 校验及 `STACKING_RANK` 错误原样保留，不重新用 fdlibm 计算表。
其余 IEEE 基础操作和 Math 常数保持原版。

语法清点发现 `TargetLocking.cs:19` 的单参数 Math.Asinh 尚未实现，
主控消息 153 批准暂保留该处，详情见 `docs/requests/T105/remaining-math.md`；
本卡完整补丁参考接受须等 T111 缺口补齐。
它不能被近似公式替换，也不能被基础操作清单隐藏。
任何未覆盖数学调用都必须进入 `blocking_remaining`；
补丁的 `usableAsDifferentialReference` 保持 false，不能作为全引擎确定性差分判据。

## 命令与回执

```
./ne.ps1 oracle
./tools/oracle-patch.ps1 -Action inventory
./tools/build-patched-oracle.ps1
./tools/oracle-patch.ps1 -Action check -RequireOutputs
```

`oracle-patch.ps1` 支持 inventory/apply/check/seal，默认 apply；
`-Raw` 仅供原版拒错副本验证，`-Destination` 只允许工作树 oracle/.tools 的独立子路径，
不得与原版重叠。SDK 默认使用工作树 `.tools/dotnet` 或冻结旧仓库的已验证 SDK，
`-Dotnet` 可指定同版本宿主；版本不等于 10.0.401 拒绝。
原版首次导出如遇 Git 所有权拒绝，仅在命令进程追加精确的冻结源 safe.directory，
不更改用户全局 Git 配置。

build-patched-oracle 只构建隔离 Core，使用原冻结项目及锁文件，Release、单 MSBuild 进程、
`RestoreLockedMode=true`、`UseSharedCompilation=false`，警告视为错误。
使用任务自己的 NUGET_PACKAGES 与共享原生 NUGET_HTTP_CACHE_PATH，不改源、锁或审计。

补丁 `ORACLE.json` 记录原 manifest SHA、归档 SHA、每处原/新源码 SHA、替换位置及计数、
十份复制来源、完整补丁源码集合和产物 SHA。未构建时 outputs 为空，
`check -RequireOutputs` 拒绝未封存产物。幂等 apply 重新构造完整预期集合并核验现有 manifest、
全部源码及已有输出；混合源、多余源码、缺文件或污染输出拒绝，不以目录存在冒充成功。
失败保留产物诊断，不自动删除或覆盖错误副本。

语法 token 清单保存在 `.tools/T105-syntax/inventory.json`，
拒错副本和子进程日志保存在 `.tools/T105-rejections/`、`.tools/T105-processes.log`。
原版/补丁构建资产及 board 的 result/log/TRX 都是工作树生成资产，不纳入源码提交。

## 有界双轨验收

`tests/NEngine.Integration.Tests/OraclePatch/` 实际构建补丁并以两个独立 assembly load context
加载原版及补丁 NEngine.Core.dll。数值调用绑定构建产物中的数学方法，不以 Kernel DLL 替代。
原版直接消费者涵盖惩罚表、炮台 Chance 和采样；其余数学原语的原版数值轨使用
原冻结 Math 调用所消费的同一 Windows CRT。它不是新增游戏引擎的等价证明。

- 惩罚 rank 0～199、10000 和 int.MaxValue 按 64 位比较；负 rank 比错误类别、Code 和消息。
- Sin/Cos 沿用 T108 的 4096 固定输入，核原始 fdlibm SHA256，另比原版 CRT ≤1 ULP。
- Atan2/Atan/Acos 沿用 T109 的固定 SplitMix64 种子和每入口 4096 输入；
  包含全部象限、端点、子正常比例、分段邻值及带符号/载荷的 NaN。
- Exp/Log/Pow 沿用 DetMathTests 的种子、范围与有界样本，不扩大随机样本；普通值 ≤1 ULP。
- 特殊值含正负零、非有限位和域外值，按原始位比较，不能改成 IsNaN 或容差。
- 额外有限样本 Pow(2,-1075) 按主控决定 159 单列：原版位=1、补丁位=0、两者有限且恰 1 ULP；
  原输入位及每条轨道的输出位均准确断言，既有特殊值和内核 tie-to-even 断言不变。
- 原版/补丁属性故障测试比类别和优先级：除零、非有限结果、单位冲突前的除零，
  以及左侧表达式故障先于右侧除零；64 个炮台普通值只验证数学消费精度，采样逐位一致。
- 十份原字节/许可/internal/无 Kernel 依赖、重复补丁和构建、原版未变、拒错源/混合源/污染集合
  均有实际断言；失败不能变成警告、跳过或放宽 ULP。

固定验收为 board verify build/dotnet/handoff，套件时间上限不变。
Windows 数值通过不代表 Asinh、Tan、完整 EVE、Linux、跨机器或产品能力已完成，
也不解除领域迁移与运行注册门控。
