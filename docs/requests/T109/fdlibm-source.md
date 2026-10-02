# T109 fdlibm 最小参考阅读包

## 用途与边界

Atan2、Acos 与内部 atan 的移植依据为 fdlibm 5.3 原始实现。
现有阅读包只有 Exp/Log/Pow 移植，缺少本卡三个函数的原始表达式与许可正文。
请求主控补入下列三个公开库参考文件；不增加冻结 EVE 引擎正文或其他函数。

| 文件 | 官方来源 | 用途 |
|---|---|---|
| `e_atan2.c` | `https://www.netlib.org/fdlibm/e_atan2.c` | 象限、符号零、无穷及比例约简 |
| `e_acos.c` | `https://www.netlib.org/fdlibm/e_acos.c` | 定义域、端点与分段有理近似 |
| `s_atan.c` | `https://www.netlib.org/fdlibm/s_atan.c` | Atan2 所需的内部 atan |

合计正文预算为 20000 UTF-8 字节；当前 packet 为 60443/300000 字节。
读取内容需保留 Sun 许可、精确来源、文件 SHA-256 与运算顺序。
不引入外部编译依赖、不调用平台反三角函数、不修改公共 API 或任务门控。

## 不依赖扩包的工作

准备固定输入、特殊值逐位断言、规格边界和原有固定验收环境。
扩包决定由 board inbox 获取。
