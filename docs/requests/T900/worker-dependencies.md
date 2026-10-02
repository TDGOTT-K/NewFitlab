# T900：真实执行环境的锁定依赖下载

状态：主控已审定的局部连接修复，不降低编译、测试或依赖版本要求。

## 证据与原因

T101 epoch 1 的 `evidence/build-4b112a81facb/output.log` 记录 NU1301：
Windows 沙箱账户访问 api.nuget.org:443 的套接字被当前网络策略阻止。
该账户的全局包目录为 `C:/Users/CodexSandboxOffline/.nuget/packages/`，
并非主控已经填充的用户缓存；首次 worktree 构建没有依赖，无法完成锁定还原。
原日志和失败回执保留，不改警告级别、SDK、锁文件、恢复容差或测试阈值。

## 允许路径与决定

`scripts/workboard/dispatch.py`、`scripts/worker_process.py`、`tests/tooling/test_transport.py`、
`docs/COORDINATION.md` 和本卡。
本次调用显式配置 `sandbox_workspace_write.network_access=true`，保留 workspace-write。
配置参考入口为 [官方配置参考](https://developers.openai.com/codex/config-reference)。
当前环境获取该页面返回 HTTP 403，配置名尚无已获取页面作证；
本机 `codex exec --help` 确认支持局部配置覆盖，网络设置是否生效仍以恢复运行实测为准。
子进程使用 `NUGET_PACKAGES=<本任务工作树>/.tools/nuget-packages`，
在持久请求中记录该非敏感路径；不改变 HOME、用户全局配置或其他会话的环境。
模型、认证、固定 SDK 和 RestoreLockedMode 保持既有配置。

## 有界验证

离线 launch 回归核对网络设置、工作树内缓存路径和共享 Git 目录授权。
实际 subprocess 回归验证请求中的环境确实传入子进程，而非只写进回执。
开工 handoff 必须记录实际工具 shell 的 NUGET_PACKAGES，以核对 CLI 没有过滤该变量。
固定 build、dotnet、tooling、handoff 复验；真正下载/构建仍由恢复后的唯一 T101 试运行证明。
完整试运行通过前不扩大并发。
