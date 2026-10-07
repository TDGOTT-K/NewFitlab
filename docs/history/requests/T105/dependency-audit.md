# 固定构建的 NuGet 审计复现

命令：python scripts/board.py verify build；固定 SDK 10.0.401 和锁文件。
失败回执 evidence/build-67f1c8401534/result.json（9.265 秒）及 output.log 原位保留。
十四项目 NU1900：无法加载 https://api.nuget.org/v3/index.json 服务索引获取漏洞数据。
实际包缓存为本树 .tools/nuget-packages，HTTP 缓存为共享 Git 的 workboard-dependency-http。
exit_zero=false、not_timed_out/inputs_unchanged=true；不能按通过或 current 验收复用。
主控原生刷新后固定构建可恢复；current 验收仍以本树实际回执为准，不据缓存年龄推定失败原因。
执行者不手写缓存、不关闭审计、不改源/锁/TLS/警告或时间门槛。
