# T101 执行环境与权限边界

当前执行身份为 `T101 / worker-T101 / epoch 5`，由主控恢复原工作树；
执行者不再次认领，不改任务卡、任务图、LEDGER、公共门控或主分支。
实际工具进程身份为 `tdgott\codexsandboxonline`。
cwd 为 `D:/AI/Workspaces/NewFitlab/.worktrees/T101-1`，branch 为 `codex/t101-1`，
基线为 `7073de238d4b10b39da2f935939741f539472daa`。
Git common-dir 为 `D:/AI/Workspaces/NewFitlab/.git`，git-dir 为其 `worktrees/T101-1`。

## 共享消息与 Git 权限

共享消息写入已验证：本连接 startup handoff 为消息 32，消息 33 读回确认；
主控决定 8 的往返探针 `T101-3-reply` 已由消息 10 明确确认。
epoch 1 的 `sqlite3.OperationalError: attempt to write a readonly database` 不再是当前消息阻塞。
消息通道与 Git 元数据需要分别验证，不能把前者成功写成后者也已修复。

保留的 Git 拒写最小复现：

```powershell
git add -- docs/specs/mechanisms.json docs/specs/catalog.md docs/requests/T101/execution-permissions.md
```

```text
fatal: Unable to create 'D:/AI/Workspaces/NewFitlab/.git/worktrees/T101-1/index.lock': Permission denied
```

只读检查确认没有遗留 `index.lock`；故障时 git-dir 的 ACL 有显式 Deny 写入规则。
只读 `TokenRestrictedSids` 查询确认三组能力 SID 同时属于真实执行身份。
瞬时 ACL 清除曾被下一工具调用重新施加拒写规则，不能作为持续修复证据。
主控决定 31 已在 launch 中显式授权 common-dir 和实际 git-dir，保持 workspace-write；
本连接真实 `git add` 三份允许产物已退出 0，另一工具调用可读暂存区，结果已写入消息 34。
执行者不修改 ACL、不迁移 Git 元数据；只暂存和提交本卡产物。
最终提交 HEAD、跨工具调用结果和当前验收证据记录在共享 handoff。
集成与 accept 仍由主控独立完成。

## 固定依赖与审计

启动时 `NUGET_PACKAGES` 为任务内 `.tools/nuget-packages`。
固定验收按主控决定 19、31 在同一命令进程改用全新 `.tools/nuget-packages-prepared`；
36 个版本由主控使用正常账户、固定 SDK、原 NuGet 锁定下载并正常解包，旧缓存保留。
共享原生 HTTP 缓存为 `D:/AI/Workspaces/NewFitlab/.git/workboard-dependency-http`；
两个指定目录均由真实执行进程验证可读写，验收不使用用户缓存作为可写还原目录。

旧任务包缓存的元数据与锁一致、复制文件 SHA-256 一致只证明复制结果，不能代替 DLL 完整性验证。
NuGet 的规范化内容哈希不能与签名 ZIP 整体 SHA-512 混写；验收仍执行 SDK 的锁定还原和审计。

保留的 Schannel 故障回执为 `build-b17f990af66c`，16.166 秒、未超时、输入未变。
失败发生在还原阶段，零警告、14 个错误，未执行 .NET 测试：

```text
NU1301: The SSL connection could not be established.
Authentication failed: 安全包中没有可用的凭证
```

独立网络最小复现：

```powershell
curl.exe --head --connect-timeout 10 --max-time 15 https://api.nuget.org/v3/index.json
```

```text
schannel: AcquireCredentialsHandle failed: SEC_E_NO_CREDENTIALS (0x8009030E)
```

Python 默认证书校验的 HTTPS 可请求该接口，但得到到 `nuget.azure.cn` 的 HTTPS 重定向。
相关下载记录在 `.tools/nuget-http-cache/download-receipt.json`，不能把不同响应当原源审计证据。
该手工下载缓存未用于验收；主控决定 19 已提供 NuGet 自己生成的独立 HTTP 元数据缓存。
其正常还原使用固定 SDK、原源、`--locked-mode --force`，没有手写响应或修改审计/TLS 策略。
固定套件使用该原生缓存，完整执行还原、审计、构建和测试，不把手工响应充作通过证据：

```powershell
$env:NUGET_PACKAGES = 'D:/AI/Workspaces/NewFitlab/.worktrees/T101-1/.tools/nuget-packages-prepared'
$env:NUGET_HTTP_CACHE_PATH = 'D:/AI/Workspaces/NewFitlab/.git/workboard-dependency-http'
python scripts/board.py verify build
python scripts/board.py verify dotnet
python scripts/board.py verify handoff
```

NuGet 源、SDK 10.0.401、锁文件、TLS 校验、NuGetAudit、警告级别和测试门槛保持原定义。
失败回执不能充当 Release 构建或实际断言已通过；不关闭审计、不跳过测试。

## 冻结源访问

`./ne.ps1 oracle` 已验证现存冻结导出，提交为
`d45e7547f6daba2a9d94707ac30d85b2e60b59c8`，530 个文件，未打 DetMath 补丁。
只追加命令进程的精确旧源信任目录，保留连接已有配置，不修改用户全局 Git 配置：

```powershell
$t101GitConfigCount = 0
if ($env:GIT_CONFIG_COUNT) { $t101GitConfigCount = [int]$env:GIT_CONFIG_COUNT }
[Environment]::SetEnvironmentVariable("GIT_CONFIG_KEY_$t101GitConfigCount", 'safe.directory', 'Process')
[Environment]::SetEnvironmentVariable("GIT_CONFIG_VALUE_$t101GitConfigCount",
    'D:/AI/GPT6/N号引擎-维护-0.201-r45', 'Process')
$env:GIT_CONFIG_COUNT = [string]($t101GitConfigCount + 1)
./ne.ps1 oracle
```

正文阅读限于任务包中的 `Simulation.cs`、`Attributes.cs`；其他旧源码仅核对冻结文件名。
packet 为 162119/300000 UTF-8 字节；没有追加旧正文阅读。

## 原始证据位置与 scope

以下路径均相对工作树根；原始回执和日志保留在 `evidence/`，不纳入源码提交。
四份 epoch 1 回执由主控从临时 `docs/requests/T101/evidence/` 原样恢复，八个文件哈希不变。
当前不存在该临时归档；不能继续把证据路径写成相对 requests 目录。

| 原始回执目录 | 事实 |
|---|---|
| `evidence/build-4b112a81facb/` | NU1301 套接字访问失败，未通过构建 |
| `evidence/build-3bf7d46dbeaf/` | NU1900 审计请求失败，未通过构建 |
| `evidence/dotnet-fec4169a3cc1/` | NU1900，实际测试数 0，未通过测试 |
| `evidence/handoff-39cd060146fc/` | 原始命令通过；文档已变化，不能当当前证据 |
| `evidence/build-b17f990af66c/` | Schannel/NU1301 失败，未通过构建 |
| `evidence/build-445beb7a7318/` | 使用指定原生缓存的固定 build 通过，21.251 秒，输入未变 |
| `evidence/dotnet-8e7dc081ef79/` | 固定 dotnet 通过，25.337 秒，实际 128/128 通过，零失败、零跳过 |

旧 worktree 的 scope 会把 verify 生成文件误判为越界；主控已修复其工具。
按决定 5 使用主控新版 scope，不合并工具到执行基线、不移动或删除证据来过门控：

```powershell
python D:/AI/Workspaces/NewFitlab/scripts/board.py --root D:/AI/Workspaces/NewFitlab/.worktrees/T101-1 scope T101 --base 7073de238d4b10b39da2f935939741f539472daa
```

新版 scope 识别有效生成回执不等于验收通过；验收仍只认可当前输入、完整日志及实际断言的证据。
执行者只提交两份 specs 与本专属 requests 文档；主控独立核对语义、集成复验后 accept。
