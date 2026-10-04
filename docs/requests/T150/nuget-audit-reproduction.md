# 固定Probe还原的审计连接复现

工作树T150-1，固定SDK10.0.401；NUGET_PACKAGES为本树.tools/nuget-packages，
NUGET_HTTP_CACHE_PATH为D:/AI/Workspaces/NewFitlab/.git/workboard-dependency-http。
主控942批准首Probe窗口，原raw530/patched542检查与数字前首次1081Seal真实通过。

```powershell
& 'D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet/dotnet.exe' build `
  docs/requests/T150/Probe.csproj -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false
```

首执行6.89秒退出1，11项目NU1900：获取包漏洞数据时无法加载原源
https://api.nuget.org/v3/index.json服务索引。原输出为.tools/T150-probe-build1.log。
没有完成编译、没有测试或公开捕获；原失败不作为成功验收证据。

首执行工具进程两缓存与启动一致，锁文件SHA256为
8d27049ebb65f0d8578946da57f71bd79a8431bf5d2f7837ad93ca9699ac9769，与T142同图原锁逐字节一致。
原生HTTP四文件实际UTC时间为2026-10-04 10:02:07–08；执行者未写HTTP响应或改时间。
故障已用共享消息945报告主控，恢复须先由主控正常原生预热并放行；不盲重跑、
不改TLS/源/锁/audit/警告，不重新封存或重建参考资产。原失败日志保留。

主控947使用实际两缓存、固定SDK和原Probe项目原生locked force/no-cache restore成功；
24锁SHA均未变，原HTTP副本在.tools/T150-http-before-repair，四原生HTTP文件刷新到
2026-10-04 10:51:50–51 UTC。恢复后的.tools/T150-probe-build2.log实际30.42秒、
零警告错误；三公开捕获及只读来源检查通过。原失败仍是失败，不追认，首次Seal仅Check。

完整solution的首次还原独立复现为`python scripts/board.py verify build`，
evidence/build-19d30c80f4e6/result.json及output.log保原失败：12.059秒退出1，
未超时且输入未变。source gate通过；Mcp、Cli、Architecture.Tests、Kernel.Tests四个
不在Probe项目图中的项目NU1900，其余10项目up-to-date。定向58/58真实通过不能替代完整构建。
共享消息964请求主控对整个NEngine.slnx进行原生锁定还原；执行者不盲重试、不降门槛。

主控967原生还原整个NEngine.slnx成功，14项目包含上述四项，24锁SHA未变；旧HTTP副本
另保.tools/T150-http-before-full-repair，四原生文件刷新至2026-10-04 11:33:02–03 UTC。
既有源码、三冻结对象和58定向测试输入未变；首两NU1900失败均保留，不将失败追认为通过。
