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
当前环境获取该页面返回 HTTP 403，配置名尚无已获取页面作证。
本机 `codex exec --help` 确认支持局部配置覆盖；epoch 3 的 Python HTTPS 默认验证请求已返回 200。
子进程使用 `NUGET_PACKAGES=<本任务工作树>/.tools/nuget-packages`，
在持久请求中记录该非敏感路径；不改变 HOME、用户全局配置或其他会话的环境。
模型、认证、固定 SDK 和 RestoreLockedMode 保持既有配置。

## Windows TLS 与依赖预热

epoch 3 的 `evidence/build-b17f990af66c/` 记录 Schannel `SEC_E_NO_CREDENTIALS`；
网络已可用，Windows TLS 凭据故障仍存在。主控正常账户可完成 HTTPS 和原 NuGet 锁定还原。
主控用固定 SDK、原包源和锁文件预热独立 `.tools/worker-dependency-packages`；
包归档由 NuGet 按锁哈希验证、正常解包，不从未经核对的旧解包目录推导完整性。
共享 HTTP 缓存为当前仓库 `.git/workboard-dependency-http`，保留 NuGet 原生服务索引和漏洞元数据。
NUGET_HTTP_CACHE_PATH 指向该仓库缓存，已纳入共享 Git 目录的最小授权。
T101 早先任务 HTTP 目录含执行者保存的镜像响应诊断，保留该目录但不用于验收；
恢复验证和后续运行统一使用独立的仓库原生 HTTP 缓存。

launch 仅在任务包缓存尚不存在时复制主控的依赖种子；恢复已有缓存时不覆盖。
持久请求记录种子来源、实际是否复制及两类缓存路径，开工 handoff 核对实际工具进程环境。
主控以实际服务索引、漏洞元数据及其原生时间核对预热，过期时正常刷新；不伪造新鲜时间。
包种子预热不保证稍后验收时 HTTP 缓存仍新鲜。长任务在进入固定验收前通过 board 告知主控，
核对实际缓存时间；若受限账户无法正常刷新，由主控正常账户用固定 SDK、原源和锁文件还原，
取得新的原生服务索引及漏洞数据后再告知执行者立即进入固定串行验收。
共享缓存刷新前保留原目录；真实 NuGet 获取的新文件按原生时间复制，不手工延长缓存寿命。
同类依赖失败只允许有因恢复，不能把反复刷新、重派或幸运重试当作连接修复。
缓存不能证明 Schannel 永久修复。验收仍完整执行锁定还原、包审计、构建和测试；
签名、审计或缓存刷新失败必须保留，不改源、不禁 TLS/审计、不忽略警告。

## 有界验证

离线 launch 回归核对网络设置、工作树内缓存路径和共享 Git 目录授权。
实际 subprocess 回归验证请求中的环境确实传入子进程，而非只写进回执。
开工 handoff 必须记录实际工具 shell 的两类 NuGet 缓存变量，以核对 CLI 没有过滤。
复制回归核对种子、文件内容和原生时间；恢复回归核对已有任务缓存不被覆盖。
固定 build、dotnet、tooling、handoff 复验；真正下载/构建仍由恢复后的唯一 T101 试运行证明。
完整试运行通过前不扩大并发。
