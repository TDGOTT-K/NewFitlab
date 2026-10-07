# 确定性 Asinh 与补偿 Log1p

## 入口与来源

`DetMath.Asinh(double)` 与其辅助 `DetMath.Log1p(double)` 均为 internal。
源码位于 `src/NEngine.Kernel/Determinism/Hyperbolic/`，不修改内核公开 API。
Asinh 使用既有的 `Abs`、`Sqrt` 与 `Log`；所有计算仅用 binary64 基础算术和位拆装。

算法来自官方 Netlib `s_asinh.c` 与 `s_log1p.c`，均标记 `1.3 95/01/18`。
两份源码保留完整 Sun Microsystems 通知与来源 SHA-256。
原始 URL、实际 6904 字节、SHA-256、许可和移植对应关系见
`docs/requests/T111/fdlibm-source.md`。
不使用平台 Asinh、Log1p、Log 或 FMA，不改写已接受的 Log/Exp/Pow/反三角源。

## Asinh 数值语义

非有限输入按 `x+x` 传播：无穷保留符号，NaN 保留符号与载荷并设置 quiet 位。
绝对值高字小于 `0x3e300000` 时返回原输入，保留正负零、子正常值和微小值原始位。
其余有限值先计算非负幅度，最后按原输入高字符号恢复奇对称结果。

原算法的三段按绝对值高字比较，而不是按完整 double 比较：

| 高字条件 | 原求值式 |
|---|---|
| `ix > 0x41b00000` | `Log(Abs(x)) + ln2` |
| `ix > 0x40000000` | `Log(2*t + 1/(Sqrt(x*x+1)+t))`，`t=Abs(x)` |
| 其余 | `Log1p(Abs(x) + t/(1+Sqrt(1+t)))`，`t=x*x` |

2 和 2^28 的同高字低位仍使用下段；实际切换位分别为
`0x4000000100000000` 与 `0x41b0000100000000`。
大输入分段避免平方溢出，最大有限输入的输出仍有限。
所有常数、括号、补偿和乘加次序保留原算法，不作代数重排。

## Log1p 数值语义

Log1p 计算 ln(1+x)，保留小 x 在二进制 `1+x` 中消失的贡献。
微小输入直接返回 x 或使用原二阶项；约简时保留加法残差 `c/u`，
使用原七项嵌套多项式，并以 ln2 的高低部分恢复指数贡献。

正负零与小于 2^-54 的输入原位返回，+∞ 原位返回；-1 返回 -∞。
小于 -1 的输入返回算术 NaN，不夹紧、不抛异常、不改为默认值。
NaN 沿原分支算术 quiet，并保留单 NaN 的符号与载荷。
内部 helper 完整保留 fdlibm 的定义域行为，不增加公开入口或属性故障政策。

## 有界断言

`HyperbolicTests.cs` 包含七项实际断言测试：

- Asinh 的正负零、最小/最大子正常值、最小正常值、微小输入和正负无穷按原位比较。
- 正负 quiet/signaling NaN，含高字与低字载荷，两个入口均按原始位比较。
- Asinh 的 2^-28、2、2^28 与两处实际高字切换位及相邻 double，覆盖正负结果。
- 有限极值、子正常值和普通值的 ≤1 ULP 验证及逐位奇对称检查。
- 固定 SplitMix64 种子 `0x5441115a17c0ffee`，恰好 4096 个 Asinh 输入。
  逐一覆盖 2047 个有限指数的正负两轮，另两样本保持固定；每项与本机平台 Asinh 距离 ≤1 ULP。
- Log1p 的零、微小消去、无穷、-1 与域外值的原位断言。
- 27 个独立 Decimal 160 位舍入参考，覆盖 Log1p 分段邻值与残差恢复，距离 ≤1 ULP。

ULP 距离在 double 位模式的单调序上计算，失败报告输入位、参考位、实际位和距离。
样本固定，不无限追加随机输入，不放宽精度，不跳过断言。

## 验收范围

固定工程套件为 build、dotnet、handoff，证据由 board verify 保存于工作树。
有效验收须保持源码/输入指纹 current，零警告、零失败、零跳过且实际执行全部测试。
固定 build 与 dotnet 已通过正常项目编译、分析器和三个完整测试项目，
共 175/175 个实际测试通过，零失败、零跳过；本卡七项测试全部执行。
工程前置原版 oracle 的精确进程配置与原始失败复现见
`docs/requests/T111/oracle-environment.md`。
平台 ULP 与 Decimal 校验仅证明有界数学移植结果；
不等于 EVE 消费差分、完整 DetMath、补丁 oracle 或 Linux/跨机器验收。
T105 的原字节消费补包由主控在接受后按固定 commit/blob/SHA 发布。
