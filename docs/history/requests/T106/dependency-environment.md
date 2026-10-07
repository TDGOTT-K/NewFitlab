# 锁定还原与原生审计缓存的最小复现

状态：主控决定 182/183 已完成原生缓存预热；首次失败回执保留，固定验收仍取 current 证据。

在 T106 工作树的实际工具 PowerShell 中运行：

```text
NUGET_PACKAGES=D:/AI/Workspaces/NewFitlab/.worktrees/T106-1/.tools/nuget-packages
NUGET_HTTP_CACHE_PATH=D:/AI/Workspaces/NewFitlab/.git/workboard-dependency-http
UseSharedCompilation=false
python scripts/board.py verify build
```

`evidence/build-aa481f59e8ed/result.json` 记录 9.492 秒、退出 1、未超时、输入未变。
源码门控通过；十四项目还原报 NU1900，漏洞数据获取无法加载官方服务索引，警告按错误处理。
没有进入编译或测试，不把该构建称为通过。原 output.log 和 result.json 保留。

只读复现 `curl.exe --head --connect-timeout 10 --max-time 15 https://api.nuget.org/v3/index.json`
退出 35，Schannel AcquireCredentialsHandle 返回 SEC_E_NO_CREDENTIALS。
共享缓存实际包含 service_index、vuln_index、vuln_data_base、vuln_data_update 四个原生文件；
修改时间 UTC 12:20:59，失败构建开始 UTC 13:03:41，相差 42 分 42 秒。
这是实际年龄及连接故障证据，不把年龄本身当作已经证明的全部 NuGet 失败原因。

问题及实测信息见共享 board 消息 179～181。恢复只消费主控正常账户原生 NuGet 的预热，
然后顺序运行原固定 build/dotnet；不手写 HTTP 响应或时间，不改源/SDK/锁/审计/TLS/警告，
不使用跳过还原的替代命令充作固定验收。

决定 183 确认固定 SDK 10.0.401 对主线十四项目的原生
`dotnet restore NEngine.slnx --locked-mode --disable-parallel` 退出 0，共享 HTTP 缓存已刷新。
任务两缓存路径不变；本工作树消费该明确环境修复，保留原 NU1900 及 Schannel 最小复现。
