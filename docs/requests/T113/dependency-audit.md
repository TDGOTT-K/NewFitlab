# T113 依赖审计连接与缓存

本工作树使用固定 SDK 10.0.401、原 NuGet 源和锁文件，保留 TLS 校验、审计及警告门槛。
主控决定 218 已修复原生共享缓存供给，恢复使用同一工作树、分支和既有产物。
原 NU1900 回执保留供故障定位，不作为当前通过证据。

## 最小复现

首轮连接故障的最小复现在
`D:/AI/Workspaces/NewFitlab/.worktrees/T113-1` 的实际工具 PowerShell 中：

```
python scripts/board.py verify build
curl.exe --head --max-time 15 https://api.nuget.org/v3/index.json
```

原固定 build 退出 1，10.763 秒，未超时、输入未变化。
14 个项目均报 NU1900（警告按错误）：获取包漏洞数据时出错，无法加载官方服务索引。
原始回执与完整日志为 `evidence/build-e2fa4229f727/result.json` 和同目录 `output.log`。
独立 curl 退出 35：Schannel `AcquireCredentialsHandle` / `SEC_E_NO_CREDENTIALS`。
这提供了连接身份问题的独立线索；没有通过禁用 TLS、审计、锁或警告来试图取得通过。

实际环境：

- `NUGET_PACKAGES=D:/AI/Workspaces/NewFitlab/.worktrees/T113-1/.tools/nuget-packages`
- `NUGET_HTTP_CACHE_PATH=D:/AI/Workspaces/NewFitlab/.git/workboard-dependency-http`

共享原生 service_index/vuln_index/base/update 已由主控使用固定 SDK、原源、locked restore
正常获取，实际原生时间为 2026-10-02T17:44:55Z；旧缓存由主控保留于 prior-t113-213。
锁文件没有变化。执行者不手写响应、不修改缓存时间；问题通过共享 board 处理。

## 验收前提

本工作树 raw oracle 与 patched oracle 已按固定工具构建、封存并检查，均零警告/错误。
源码长度门控通过。取源工具只读固定 31 个 Git objects，原 bytes/SHA/blob 和固定清点已核对。
这些事实不能代替新冷准入的编译、逐记录断言或固定套件。
raw/patched 既有完整封存不重建；固定 build 真正退出后串行 dotnet、handoff。
验收以工作树中的当前回执为准；全部生成证据留原位，不纳入源码提交。
再次发生依赖获取故障时保留最小复现，交主控有界处理，不重复刷新或降低门槛。
执行者仅提交本卡允许产物，由主控独立评审、集成、复验和接受。
