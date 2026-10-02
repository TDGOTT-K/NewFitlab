# T109 fdlibm 参考阅读依据

## 授权与实际来源

主控决定 69 及主线 `docs/requests/T900/supplemental-reading.md` 批准下列三个正文，
累计上限 20000 UTF-8 字节。实际已读 11262 字节，HTTPS 最终 URL 均与请求官方 URL 相同。
原包 60443 字节，加参考正文为 71705/300000 字节；没有增加冻结 EVE 正文。

| 文件 | 字节 | SHA-256 |
|---|---:|---|
| `e_atan2.c` | 3736 | `61dbf9edc927468280ccde872ecfb7cb1ea7cbaf6e1b28e7021c968abe5f7c6e` |
| `e_acos.c` | 3319 | `bc9fbb24c214030604c0df4c811370f37d511e0c72580767d8c81bd68b0c3a5a` |
| `s_atan.c` | 4207 | `8583c253aed6318dee2a48135e3f3b1328d838a390372a69414ac41eb5ce5ce1` |

三份原文件均标注版本 1.3、95/01/18，并保留相同 Sun 许可。
实现常数与原注释位模式、分支阈值、括号分组、平方根/除法次序和补偿项已逐项核对。
Atan2 的 NaN 高低字测试改成等价的显式比较；非 NaN 的符号位翻转用一元负号表达。
Acos 的重复多项式提取为私有 out 参数 helper，保持原表达式和求值次序。
不模拟 C 的浮点异常状态旗标；本卡验收结果的 double 位模式和 NaN 类别。

## 用途与边界

Atan2、Acos 与内部 atan 的移植依据为 fdlibm 5.3 原始实现。
现有阅读包只有 Exp/Log/Pow 移植，缺少本卡三个函数的原始表达式与许可正文。
授权范围仅为下列三个公开库参考文件；不增加冻结 EVE 引擎正文或其他函数。

| 文件 | 官方来源 | 用途 |
|---|---|---|
| `e_atan2.c` | `https://www.netlib.org/fdlibm/e_atan2.c` | 象限、符号零、无穷及比例约简 |
| `e_acos.c` | `https://www.netlib.org/fdlibm/e_acos.c` | 定义域、端点与分段有理近似 |
| `s_atan.c` | `https://www.netlib.org/fdlibm/s_atan.c` | Atan2 所需的内部 atan |

合计正文预算为 20000 UTF-8 字节；当前 packet 为 60443/300000 字节。
读取内容需保留 Sun 许可、精确来源、文件 SHA-256 与运算顺序。
不引入外部编译依赖、不调用平台反三角函数、不修改公共 API 或任务门控。
