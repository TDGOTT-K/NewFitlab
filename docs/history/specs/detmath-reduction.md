# binary64 的 pi/2 约减

## 内部消费契约

`NEngine.Kernel.Determinism.Reduction.ArgumentReduction` 是 internal 静态类。
入口为 `int Reduce(double x, out double high, out double low)`，不增加 Kernel 公开 API。
T108 的三角函数内核可直接在同一程序集调用，保留两段余项分别使用，不能先相加再传给内核。

- 返回 fdlibm 的带符号倍数 `n`；大值路径仅返回带符号的 `n mod 8`，不代表完整商。
  象限统一取 `n & 3`，不能用负数 `% 4` 直接索引。
- 余项表示为 `high + low`；两段各自的原始 64 位均属于确定性结果。
- 支持全部有限 binary64，包括次正规数、正负零及正负最大有限值。
  不做输入夹紧、先取 `% (2*pi)` 或按游戏场景缩小数值范围。
- 不约减路径返回 `high=x`、`low=+0`、`n=0`，包括 `x=-0`。
- 无限值返回 `n=0`，两段均为 `x-x` 的 NaN；NaN 输入通过同一运算传播并静默化。
  此基础数学函数没有游戏规则故障分类或故障优先级；游戏数值准入仍由相应准入器负责。

## fdlibm 实际行为

比较使用去掉符号后的高 32 位 `ix`，与原始 C 完全一致：

| 条件 | 路径 |
|---|---|
| `ix <= 0x3fe921fb` | 原样返回，不约减 |
| `ix < 0x4002d97c` | 特殊的正负一个 pi/2；靠近 pi/2 时使用第二段补偿 |
| `ix <= 0x413921fb` | 中值路径，取消有效位后按需进行第二、第三次补偿 |
| 其他有限值 | 三个 24 位输入块与 2/pi 分块乘积，重算必要的低位，恢复两段余项 |
| `ix >= 0x7ff00000` | 无限值与 NaN |

高字判断并非精确实数 pi/4 判断。不约减区间的正端点是位模式
`0x3fe921fbffffffff`，略大于 pi/4；这属于原始 fdlibm 的分支语义，不能擅自“修正”。
同理，中值路径以表中的高字阈值为准，不使用原始 C 注释里的近似范围作为额外限制。

大值内核固定原始 `prec=2` / `jk=4`，保留 C 的算术次序、进位、反向求和和重算条件；
不包含没有调用者的单精度/四倍精度分支。66 个 24 位 2/pi 块保持完整（1584 位），
支持 binary64 的最大指数，而不是只保存几个 double 近似常数。
四个 20 项临时工作区及三个输入块在栈上；常数表是只读 span，无每次调用的堆分配。
位访问使用已有 DetMath helpers，幂二缩放使用已有 `ScaleB`，取整使用已有 `Floor`。
实现无平台三角函数、FMA、重新结合的表达式或可变静态状态。

## 来源与许可

来源为 Netlib 的 fdlibm C 发布文件，主文件标识分别为
`@(#)e_rem_pio2.c 1.4 95/01/18` 与 `@(#)k_rem_pio2.c 1.3 95/01/18`：

| 文件 | 官方地址 | SHA-256 |
|---|---|---|
| e_rem_pio2.c | https://netlib.org/fdlibm/e_rem_pio2.c | `3a08dd4a38f9f9fc9478a33ca05cb81a6566f1010ab14412e97cae091bede16b` |
| k_rem_pio2.c | https://netlib.org/fdlibm/k_rem_pio2.c | `5796209ea3fe1af88e22badeaed0f6a6aa923914e097e227c410527cb5815740` |

每份派生源码保留以下许可通知，原始 C 的完整通知保留在参考下载中：

> Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved.
> Developed at SunSoft, a Sun Microsystems, Inc. business.
> Permission to use, copy, modify, and distribute this software is freely granted,
> provided that this notice is preserved.

## 可复现数值检查

`tests/NEngine.Kernel.Tests/Determinism/ReductionTests.cs` 固定以下有界检查，不使用数值容差：

- 59 个正值参考行及逐位验证过的负值对应行：零、次正规数、pi/4 与 pi/2 相邻值、
  3*pi/4 的象限切换、源码分支阈值、2/3/7/31/32/33/32768/524288 倍 pi/2 的相邻值、
  大值及三个最大的有限值。直接比较商及 high/low 的原始位。
- 指数 20～1023，每个指数使用四个固定尾数（覆盖一、二、三个输入块），再取正负号，
  合计 8032 行。对完整 `(input bits, n, high bits, low bits)` 小端序列逐位生成 SHA-256，
  与原始 C 的固定摘要比较；同时检查结果有限及原始 fdlibm 内核区间。
- 两个无限值、四个带符号/载荷的 quiet/signaling NaN，比较精确 NaN 位。
- 预热后 100 次最大有限值约减，验证商及每次调用没有堆分配。

参考复现命令是 `python docs/requests/T104/check_reference.py`。
脚本逐文件校验 SHA-256，然后直接编译未改正文的 C；辅助的 floor、scalbn、fabs、copysign
也来自固定 Netlib 文件，不调用平台三角函数。GCC 使用 x64 SSE2、`-O0`、
`-ffp-contract=off -fno-strict-aliasing -fno-builtin`，仅通过宏重命名辅助符号和指定小端访问。
测试行不在套件运行时联网生成；脚本用于独立复核固定基准，生成资产位于
`.tools/T104-fdlibm-reference/`，不纳入源码提交。原始文件及命令/哈希保存在该目录的 `receipt.json`。

脚本的可选 `--dotnet-root <固定 SDK 所在目录>` 用 10.0.401 csc 编译实际约减及已有 helpers，
逐行比较 8156 个 managed/C 结果，保存 `managed-receipt.json` 与输入/结果原始二进制。
这项隔离诊断不还原第三方包，不替代项目分析器、API 快照测试或固定 build/dotnet/handoff 套件。

参考脚本另以 450 位 Decimal 的 Machin 公式独立计算 pi，对 8032 行检查实数最近商的象限、
余项符号及区间。这项检查不能替代 high/low 的逐位 C 参考，二者同时保留。

此规格对应约减基础函数。冻结炮台源码 `Turrets.cs` 使用平台 Pow，不暴露 pi/2 约减结果；
原始 C 参考不是 EVE 游戏差分，也不是补丁 oracle。完整 Sin/Cos/Tan、Linux/异构机器一致性
及 EVE 消费行为均需要后续对应任务验收。
