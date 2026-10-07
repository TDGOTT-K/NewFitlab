# T104 独立工作树验收环境

执行身份为 `worker-T104` / epoch 1；基线
`5f967d8c65760f06b1278660901c23b298e0c831`，分支 `codex/t104-1`。
工作树 `D:/AI/Workspaces/NewFitlab/.worktrees/T104-1`，Git common-dir
`D:/AI/Workspaces/NewFitlab/.git`，共享消息已通过 inbox 读回。
主控决定为消息 38、75；隔离编译与冻结资产审核依据为主线
`docs/requests/T900/isolated-worker-compilation.md`。

## 固定依赖与原生审计缓存

实际工具 shell 的环境为：

- `NUGET_PACKAGES=D:/AI/Workspaces/NewFitlab/.worktrees/T104-1/.tools/nuget-packages`
- `NUGET_HTTP_CACHE_PATH=D:/AI/Workspaces/NewFitlab/.git/workboard-dependency-http`

主控以固定 SDK、原源、锁定还原刷新原生缓存。实际四个文件 service_index、vuln_index、
vuln_data_base、vuln_data_update 的 UTC 写入时间为 `2026-10-02T08:00:28.168～.653Z`。
执行者只核对新鲜度，未改源、锁、TLS、审计、警告级别，未手写响应或缓存时间。

同一工具进程设置固定 SDK PATH 和 `UseSharedCompilation=false` 后，原固定套件真实通过：

- `evidence/build-de9ca7da56c3/result.json`：37.385 秒，Release，0 警告、0 错误。
- `evidence/dotnet-6fb1a248fc01/result.json`：21.447 秒，132/132 测试，0 失败、0 跳过，
  真实断言及三个测试项目完整性检查通过。

两份通过回执均未超时、输入未变。完整原始日志/TRX 保留在相同目录，不纳入源码提交。
较早的 NU1900 失败回执及日志也保留：`build-465656182052`（9.251 秒，14 项目还原失败）
及 `dotnet-909307143602`（9.252 秒，实际 0 测试，`asserted_tests=false`）。
该失败的最小复现是原生索引/审计缓存过期时运行相同固定命令；这些回执不能充作通过证据。

## 冻结 oracle 与编译进程

本工作树原版 oracle 有效，原 `./ne.ps1 oracle` 已实际校验通过：冻结提交
`d45e7547f6daba2a9d94707ac30d85b2e60b59c8`、530 个源码文件、SDK 10.0.401、
`detMathPatched=false`。卡内 `Turrets.cs` 正文只读取该冻结导出。
主控独立逐文件复核已确认全部 530 个源码与冻结清单一致，export.tar 与冻结归档 SHA-256
`83ae3c32fcb3df2ded2993e681d3ee59be80f9218dd8e9b74da14f0851a94e3a` 一致。
共享编译曾在本树的 Core obj DLL 报 CS2012，独立编译进程以相同固定 SDK 构建成功，
10.89 秒、0 警告、0 错误；这是执行环境线索，不推定完整根因或修改源码。

固定 SDK 须在当前进程 PATH 优先于系统 SDK；生成目录不完整时保留原位，
先完成真实构建，再使用项目既有 `oracle_manifest.py write` 记录真实资产，最后由原命令校验。
主控消息 38 已授权只在进程中追加精确旧冻结源 `safe.directory`：

```powershell
$t104Count = 0
if ($env:GIT_CONFIG_COUNT) { $t104Count = [int]$env:GIT_CONFIG_COUNT }
Set-Item ('Env:GIT_CONFIG_KEY_' + $t104Count) 'safe.directory'
Set-Item ('Env:GIT_CONFIG_VALUE_' + $t104Count) 'D:/AI/GPT6/N号引擎-维护-0.201-r45'
$env:GIT_CONFIG_COUNT = [string]($t104Count + 1)
$t104Sdk = 'D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet'
$env:PATH = "$t104Sdk;$env:PATH"
$env:NENGINE_DOTNET_ROOT = $t104Sdk
$env:UseSharedCompilation = 'false'
& "$t104Sdk/dotnet.exe" build oracle/raw/src/src/NEngine.Core/NEngine.Core.csproj `
    -c Release -m:1 -o oracle/raw/bin -p:RestoreLockedMode=true -p:UseSharedCompilation=false
python tools/oracle_manifest.py write
./ne.ps1 oracle
```

未修改 ACL、冻结源码、公共构建工具或门控；没有手写来源 manifest、删除失败导出或读取可变 HEAD。
来源证明与原始产物保留在 `oracle/raw/`，不纳入源码提交；这不是 EVE 场景差分。

## 独立数值诊断

`check_reference.py` 编译哈希固定的原始 Netlib C，固定 59 个正值边界行及负值对应行，
另加 8032 个指数/尾数/正负号输入和 6 个特殊值。
`--dotnet-root D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet` 的 10.0.401 隔离诊断
已执行 8156 行 managed/C 逐位比较，没有差异；原始资产保存在
`.tools/T104-fdlibm-reference/`，不纳入提交。
这项结果不能代替固定项目构建、完整测试和主线集成复验。
