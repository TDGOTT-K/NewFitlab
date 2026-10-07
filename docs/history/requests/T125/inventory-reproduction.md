# 离线清点入口的最小反例

首次执行固定SDK下 `dotnet run --project docs/requests/T125/Inventory.csproj -c Release --no-build -- <cwd>`，
本人入口对 `Path.GetFullPath` 的反斜杠结果与未规范化的含正斜杠资产根比较，
触发 `InvalidOperationException: file outside original asset directory`。
资产根与具体文件现都先用GetFullPath，仍检查目录边界；没有删除断言或更改原资产。

第二个本人入口反例是错误地把规格四份输入中的520/523实例数套给本卡两个限定请求，
触发 `InvalidOperationException: real admitted instance count`。
真实公开准入结果为16/19；清点不以猜测数量作期望。
现验证真实plan的pilot/ship前缀、实例唯一身份、输入/data身份、原effect数量/原序/default，
完整统计写入清单，不将request.items或snapshot替代实例。
spec数量误用不是生产准入失败，不改变固定套件或冻结期望。

上述工具未捕获异常触发Windows异常进程残留，后续复制其Inventory.exe/dll出现
MSB3026（10次）、MSB3027/MSB3021（2错误）。这些失败不能算零警告构建。
只在核实本树Inventory.exe路径或已加载本树Inventory.dll后终止对应自己的进程，
不终止共享SDK或测试进程。离线入口现明确将异常打印并退出1，生产代码不变。
修复后离线入口重建为0警告/0错误，真正双准入生成及`--check`原字节复验退出0。

Windows缩进序列化曾输出CRLF，Git按仓库属性规范为LF；
同内容的工作树与提交SHA因此不同，不能用旧物理字节hash核主控checkout。
入口现在在序列化结构换行处统一LF（字符串值中的转义不改写），
写UTF8无BOM；`--check`仍严格比较完整原字节，没有忽略换行或放宽差异。
清单LF原字节与首次提交的Git blob相同，只修复生成器及文档中的准确身份。

纯机器定位曾误把同一行其他方法调用算为声明，已限定声明头；
Supplement中的Modifier是本地bool函数，用准确本地声明匹配。
封存使用write_bytes兼容本机Python，不以write_text的新版newline参数处理原字节。
这两类工具错误未产生错误清单/正文载体，不更改冻结文件或读取未授权正文。
