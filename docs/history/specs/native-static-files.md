# 原生静态冷文件与 CLI

`EveNativeStaticFiles.Run(manifestPath,dataRoot,bindingPath,requestPath,queriesPath)` 接收五个明确路径。
封闭结果 `EveNativeStaticFileResult` 只有只读 `ExitCode` 和每调用独立的 UTF-8 `Output`。
`RejectArguments(field,detail)` 提供同格式参数拒绝；CLI 仅引用 Host。

读取顺序是 binding → manifest 路径提取 → 完整原数据文件 → T113 准入 → 原配装请求 →
queries → T117 → T118。manifest 和数据、请求的原字节直接传递；不重编码，不扫描或取子集。
绑定来自独立控制文件，不从 manifest 推导。已可提取路径的 manifest 由原 T113 验证身份、
布局、完整性、引用及来源；不能提取的 JSON/结构错误在 Protocol 阶段拒绝。

binding 严格包含 format/sourceCommit/buildNumber/officialArchiveSha256/manifestSha256。
queries 严格包含 selections 和 queries 数组，元素分别是 sourceId/effectId 与
itemId/attributeId/allowDeclaredDefault。字段必填且唯一，无未知字段；字符串、Int32、bool
严格检查。空数组及有序重复元素交原图准入，不自动补选择、根、默认或效果。
配装原请求结构与输入拒绝优先级由 T117 保留。

数据路径必须是规范相对斜线路径，拒绝绝对/父目录、驱动器/ADS、反斜线、空段、点段、
尾随点/空格、非法字符及 DOS 设备别名。数据根本身及根内通向文件的每个节点先检查
reparse/link 再读取；真实 junction 逃根和链接根均拒绝。
这是调用期间稳定的本地输入约定，不承诺防并发恶意替换的 OS 沙箱。

CLI 保留 foundation-demo；native-static 必填一次 --manifest/--data-root/--binding/--request/--queries。
未知、重复、缺失、空参数返回参数拒绝。stdout 直接写 Output，无 BOM、日志或附加换行。

| ExitCode | 输出 |
|---|---|
| 0 | State=Evaluated 且所有根 Success；直接 T118 JSON |
| 1 | 其他实际服务结果；直接 T118 JSON |
| 2 | Argument 或 Protocol 错误 |
| 3 | File 路径或 IO 错误 |
| 4 | 原 T113 Data 准入拒绝 |

服务前格式 native-static-file-error-v1，顶层 format/stage/error。
error 固定 category/path/line/bytePosition/field/id/detail/otherSource；未知字段显式 null。
category 固定 Argument、Json、Schema、DuplicateField、Path、Io 或原 Data 枚举。
JsonException.Path 为 field，实际文档路径为 path，line/bytePosition 保留原 0 基坐标。
Data 保留原 Path/Line/Field/Id/Detail/OtherSource，原 1 基 line 不归一，bytePosition=null。
OtherSource 保留 File 全部身份、Line、RawLine、Raw。外部 IO 与控制 JSON 仅捕获预期异常，
内部服务/数值异常不转换成成功或默认输出。

验收直接以 DOTNET_ROOT 启动已构建 Release CLI DLL，不在每例构建或还原。
真实 Rifter/Caracal 及实例/选择/根重排，经 ServiceAssertions 独立冻结同图逐字段/原位差分，
OutputAssertions 验证全部输出字段，实际 stdout 与 T118 字节完整比较。
固定控制涵盖 ±0/defaultBits、缺值/默认未授权/未知、fault 前后缀、Unsupported、输入/图拒绝、
semantic、身份/单位/多来源/五 Pending、独立 binding/损坏/缺文件/RecordConflict、
严格控制协议、无自动选择及真实链接拒绝；输入文件调用前后逐字节比较，无写回。

接口仅为本地只读冷计算，不是保存兼容、MCP/UI、完整静态产品、联网取数或运行注册。
