# Asinh / Log1p 来源与阅读边界

## 官方原字节

两份文件均通过启用默认证书校验的 Python urllib 读取。
最终 URL 与请求 URL 完全相同，未重定向；字节数与 SHA-256 在解码前计算。
版本标记均为 `1.3 95/01/18`。

| 文件 | 请求及最终 URL | 实际字节 | SHA-256 |
|---|---|---:|---|
| s_asinh.c | https://www.netlib.org/fdlibm/s_asinh.c | 1606 | cc132bc1e6aa37453adfaecd7d13600356f6a4d34d68301f8e3381e1efcf51f3 |
| s_log1p.c | https://www.netlib.org/fdlibm/s_log1p.c | 5298 | f72f255a022fad06c3fe222ad90f961ac5624958373a4fbdae9df3f344135373 |

合计 6904/20000 字节。任务固定 packet 为 58674/300000 字节，两参考计入后为 65578 字节。
另按 AGENTS 首次阅读客户沟通规范；没有读取旧 Core 正文或额外库文件。
机器配置只核对 T111 允许路径、固定套件、SDK 和实际缓存，未修改任务图或台账。

## 原许可

两份原文件的通知如下，完整保留在两份 C# 移植源码中：

```text
Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved.

Developed at SunSoft, a Sun Microsystems, Inc. business.
Permission to use, copy, modify, and distribute this
software is freely granted, provided that this notice
is preserved.
```

## 移植核对

Asinh 保留 `ix >= 0x7ff00000`、`ix < 0x3e300000`、`ix > 0x41b00000`、
`ix > 0x40000000` 的高字判断、huge 加法、ln2 常数与三段公式的括号和求值顺序。
`fabs`、`sqrt`、`__ieee754_log` 对应已有 `Abs`、`Sqrt`、`Log`；没有修改其源码。
两个严格大于判断不能重写成对完整 double 的 `x > 2` 或 `x > 2^28`。

Log1p 保留有符号高字分支、微小量二阶项、`1+x` 的残差 `c/u`、
`hu < 0x6a09e` 归一化、hu==0 快径、七项嵌套多项式和分拆 ln2 的恢复顺序。
所有常数按原十进制字面量与十六进制位模式核对；没有使用普通 `Log(1+x)` 替代。
原可变静态零改为局部常量，C# 局部变量的初始零仅满足 definite assignment，
适用分支均在读取前按原算法赋值。入口保持 internal，未新增公开 API。

## 独立 Log1p 参考

`HyperbolicTests.cs` 的固定 Log1p 有限参考以 Python Decimal 160 位精度计算：
按原始 double 位解码 x，`Decimal.from_float(x)` 得到精确输入，
在十进制域计算 `(Decimal(1) + x).ln()`，最后仅一次转换为 double 并记录原始位。
因此微小 x 不经过会丢失输入的二进制 `1+x`。
这些参考覆盖正负微小阈值、约简阈值、残差路径、2^53、-1 的域内邻值和最大有限值。
有限参考检查保持 ≤1 ULP；零、微小返回值、非有限值与 NaN 使用原始位比较。
此参考是数学移植校验，不是冻结 EVE 差分或跨平台验收。
