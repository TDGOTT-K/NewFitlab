# 原生初始解释的只读文件与 CLI

`EveNativeStaticFiles.ExplainInitialEvaluation(manifestPath,dataRoot,bindingPath,requestPath,queriesPath)`
接收五个显式 string 路径，返回原封闭 `EveNativeStaticFileResult`，Output 每调用独立拥有。
CLI 命令 `native-static-explain` 使用与 `native-static` 相同的解析器，五个选项分别是
`--manifest`、`--data-root`、`--binding`、`--request`、`--queries`，必填且各一次。

两入口共用一次参数检查和完整冷加载流程：独立 binding → manifest 路径 → 全部原文件 →
T113 数据准入 → 配装原请求字节 → queries。原文件、路径、严格控制协议和错误优先级不变。
不自动补选择、根或默认授权。数据根及其文件路径上的实际 reparse/link 节点拒绝读取。
调用期间输入须保持稳定；不承诺抵御并发恶意路径替换。

外部文件异常边界之后，解释入口仅调用一次原 Host ExplainInitialEvaluation 服务和一次
T121 Serialize。没有普通 Evaluate、再次构图或重放；内部数值异常不被文件 catch 接收。

| 退出码 | stdout |
|---|---|
| 0 | State=Evaluated 且全部根 Success，直接 T121 JSON，沿用原 All 空根语义 |
| 1 | 其他实际解释结果，直接 T121 JSON |
| 2 | 原 Argument/Protocol 拒绝，原 file-error-v1 |
| 3 | 原 File 路径/IO 拒绝，原 file-error-v1 |
| 4 | 原 T113 Data 拒绝，原 file-error-v1 |

stdout 原样写 Host UTF-8 字节，无 BOM、日志、包装或附加换行。实例/图拒绝、fault、
Unsupported、预筛缺值/未知/默认未授权和未读取后缀保留真实状态。解释保存完整 events/slots/reads，
拓扑预计算不成为实际根读取。五项资格始终 Pending。非有限算术尝试保留 T121 原 null/Bits/Class。
原错误位置、detail、来源及 OtherSource 原字节保持；foundation-demo 和 native-static 保留。

验收使用 DOTNET_ROOT 下固定 SDK 启动已构建 Release CLI DLL。真实 Rifter/Caracal 和实例、
选择、根重排经现有独立冻结图/解释断言验证，再与原 Host 解释及完整 T121 字节比较。
控制覆盖符号零、缺值/默认/未知、fault 成功前缀和未读取后缀、Unsupported、输入/图拒绝、
空根/空编译根/无选择、合法 ±MaxValue 加法的真实非有限及原 NON_FINITE 冻结断言。
路径、协议、Data 和优先级反例逐字节对照普通 Run，真实新 CLI 验证链接拒绝、非 ASCII/空格路径
和输入前后逐字节不变。旧命令原测试及独立来源/所有权断言继续执行。

这是本地只读初始计算解释入口，不是保存兼容格式、MCP 服务器、联网取数、运行历史或完整配装资格。
