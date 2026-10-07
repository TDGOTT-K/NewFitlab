# binary64 的 Sin 与 Cos

## 内部消费契约

`DetMath.Sin(double)` 与 `DetMath.Cos(double)` 是 internal 入口，位于
`src/NEngine.Kernel/Determinism/Trigonometry/DetMath.Trig.cs`，不增加 Kernel 公开 API。
全部有限 binary64 输入均可使用，包括次正规数、正负零和正负最大有限值。
结果按原始 fdlibm 分支及 IEEE binary64 运算生成；不调用平台超越函数、FMA 或分配每次调用的堆内存。

- `Sin(+0)=+0`、`Sin(-0)=-0`，`Cos(±0)=1`。
- 无限值和 NaN 都执行原始包装函数的 `x-x`；NaN 保留符号和载荷，signaling NaN 被静默化。
  Windows x64 的两个无限输入均得到位模式 `0xfff8000000000000`。
- 这两个纯数学函数不生成游戏规则故障类别，不定义游戏故障优先级。
  原始 C 的浮点异常标志及 errno 不属于 managed 接口。

## fdlibm 实际行为

入口根据去掉符号的高 32 位选择分支，`ix <= 0x3fe921fb` 时不约减，
直接向内核传入 `x` 和 `+0`。该范围包含 `0x3fe921fbffffffff`，略大于实数 pi/4，
与原始包装一致。非有限值先返回 `x-x`，其他输入使用已验收的
`ArgumentReduction.Reduce(x, out high, out low)`。
内核分别接收两段余项，不先相加、不丢弃 low；象限取带符号返回值的 `n & 3`。

| 象限 | Sin | Cos |
|---|---|---|
| 0 | kernel sin | kernel cos |
| 1 | kernel cos | -kernel sin |
| 2 | -kernel sin | -kernel cos |
| 3 | -kernel cos | kernel sin |

Sin 内核保留原始 13 次多项式及带尾项的补偿表达式。直接输入使用原始 `iy=0` 分支，
约减输入使用原始 `iy=1` 分支，即使 low 恰好是零也不改变求值路径。
Cos 内核保留原始 14 次多项式和 `qx` 补偿：高字小于 `0x3fd33333` 时直接补偿，
高字大于 `0x3fe90000` 时 `qx=0.28125`，其余以高字减 `0x00200000`、低字为零构造 qx。
两个内核的高字小于 `0x3e400000` 时按原始 `(int)x==0` 返回 x 或 1。
所有常数、括号、乘加及减法顺序保持原始表达式，不进行代数重新结合。

## 来源与许可

来源为 Netlib fdlibm，四份文件标识均为 `@(#)<文件名> 1.3 95/01/18`。

| 文件 | 官方地址 | SHA-256 |
|---|---|---|
| k_sin.c | https://netlib.org/fdlibm/k_sin.c | `75d391f3c124806ce14893cd038ae5dd10663e40430ffa174d5fddcb33012167` |
| k_cos.c | https://netlib.org/fdlibm/k_cos.c | `841086c75288f3f9fef03bae2a9dc24e99c3cdb2035e170c69452013a7b5befc` |
| s_sin.c | https://netlib.org/fdlibm/s_sin.c | `4d5edb75368e4f8e0ac18682d3ae4b6944ba06801637cf0df6f378d6211f4c81` |
| s_cos.c | https://netlib.org/fdlibm/s_cos.c | `bdcbea3c83b2d4aa521b9a5341f3e58b8cb9c8d326fcc4abb715f3704cf17799` |

四份正文合计 9339 字节；基准所需七份固定约减/辅助原始输入合计 24963 字节，
使用主控批准的 T104 参考脚本，不增加 EVE 或其他数学函数正文。
派生源码保留以下许可，下载资产保留完整原始通知：

> Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved.
> Developed at SunSoft, a Sun Microsystems, Inc. business.
> Permission to use, copy, modify, and distribute this software is freely granted,
> provided that this notice is preserved.

## 固定数值检查

`tests/NEngine.Kernel.Tests/Determinism/TrigTests.cs` 包含实际断言：

- 正负零、次正规数、最小正规数及两个无限值、四个带符号/载荷的 quiet/signaling NaN。
  特殊值均比较原始 64 位，不用 `IsNaN` 代替符号、载荷和静默位检查。
- 68 个固定正值参考行及由原始 C 逐位核对的负值对应行，覆盖内核高字阈值、
  pi/4、pi/2 及其倍数邻居、象限切换、中值/大值约减分界、大值与三个最大有限值。
- 4096 个固定输入：`index=0..511`，指数编码 `index*2046/511`，四个尾数
  `0`、`0x123456789abc0`、`0x123456789abcd`、`0xfffffffffffff`，每个取正负号。
  包含次正规数和最大有限值；按输入次序对 `(input bits, sin bits, cos bits)` 的小端 24 字节行
  计算 SHA-256，与原始 C 的固定摘要逐位比较：
  `18A7D96632A896FEC0768F60045F195A7E1E6E77DA1D80BA9C1EEF602021FAEE`。
- 同一批 4096 输入另与平台 Sin/Cos 检查普通值 ≤1 ULP；该数值移植检查不替代原始 C 位模式。
- 预热后 100 次最大有限值的 Sin/Cos 调用，检查结果位及零次调用堆分配。

独立复现命令为 `python docs/requests/T108/check_reference.py`。脚本逐文件校验 SHA-256，
直接编译未修改正文的原始 C；仅用宏重命名导出/辅助符号和选择小端访问。
GCC 使用 x64 SSE2、`-O0 -ffp-contract=off -fno-strict-aliasing -fno-builtin`。
固定测试不联网、不动态生成期望值。生成资产位于 `.tools/T108-fdlibm-reference/`，不纳入源码提交。

脚本用 450 位 Decimal 的 Machin 公式独立计算 pi，在完整数值范围约减，再用 120 位 Decimal
Taylor 级数计算参考 Sin/Cos，检查上述固定输入和边界参考的最近 binary64 结果 ≤1 ULP。
`receipt.json` 记录源文件哈希/字节数、编译命令、固定摘要和精度检查结果。
可选 `--dotnet-root <固定 SDK 所在目录>` 用 10.0.401 csc 编译实际源码，
逐行比对 4238 个 managed/C 结果，并保留输入/输出二进制及 `managed-receipt.json`。
隔离诊断不替代固定 build/dotnet/handoff、分析器和 API 快照检查。

本规格对应内部数学基础，原始 C 数值参考不代表 EVE 游戏差分或补丁 oracle。
公开入口评审、Tan、EVE 消费、Linux 和异构机器一致性仍由相应任务验收。
