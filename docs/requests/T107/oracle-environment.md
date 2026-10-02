# T107 冻结 oracle 构建环境

工作树：`D:/AI/Workspaces/NewFitlab/.worktrees/T107-1`；分支：`codex/t107-1`；
施工基线：`5f967d8c65760f06b1278660901c23b298e0c831`。

当前 oracle 已用同一固定 SDK 和未改源码的导出生成，原 `./ne.ps1 oracle` 校验通过。
固定 build/dotnet 已在主控刷新后的原生缓存和隔离编译进程中实际通过；
契约变更影响的 dotnet 及最终 handoff 证据由交接消息给出，不把通用套件当产品差分。

固定入口 `./ne.ps1 oracle` 首次因冻结源所有权校验失败。按主控决定 39，
仅通过进程环境追加精确 `safe.directory=D:/AI/GPT6/N号引擎-维护-0.201-r45`；
没有修改全局 Git 配置或旧仓库。

同进程再次运行后导出与还原成功，编译失败：

```text
CSC : error CS2012: 无法打开
D:/AI/Workspaces/NewFitlab/.worktrees/T107-1/oracle/raw/src/src/NEngine.Core/
obj/Release/net10.0/NEngine.Core.dll 以进行写入：Access to the path is denied.
0 个警告，1 个错误；oracle build failed。
```

首次失败入口：保留原固定 SDK、锁文件与两个 NuGet 缓存变量；在同一 PowerShell 进程
追加上述精确 safe.directory 后执行 `./ne.ps1 oracle`。原失败时尚无 DLL 文件，
obj/Release/net10.0 目录存在，其 ACL 只读检查没有发现显式 Deny。
不推定权限根因，不自行改 ACL、工具、SDK、审计或门槛。

隔离编译诊断保留原导出，仅给固定 10.0.401 SDK 编译添加
`-p:UseSharedCompilation=false`，12.43 秒成功，零警告、零错误。
命令为固定 SDK 的 dotnet.exe build，加原路径、Release、-o oracle/raw/bin、-m:1、
--nologo、-v:minimal 和上述单个编译隔离参数。没有改源码、ACL、锁、审计或固定套件。
这支持共享编译进程权限冲突的线索，不证明完整根因，也不替代工程固定验收。

既有 `tools/oracle_manifest.py write --source` 在相同 SDK/PATH 下记录产物来源后，
原 `./ne.ps1 oracle` 通过，commit 为冻结 d45e7547，sdk 为 10.0.401，source_files 为 530，
detMathPatched=false。ORACLE.json、原 tar、源码和 bin 原位保留；没有删除资产或补丁数学。
原入口在恢复进程中也通过；首次工具 shell 的 safe.directory 未继承，
按主控 39 仅追加同一精确进程条目后复核成功，没有改全局配置。
正式 EVE 差分与跨平台等价仍不由这项 provenance 校验推出。

导出 tar SHA-256：
`83ae3c32fcb3df2ded2993e681d3ee59be80f9218dd8e9b74da14f0851a94e3a`。
DogmaGraph.cs SHA-256：
`4e46675756f66e809feb691443eacdb69d9492d9fa32fc6154fa0c142bed07c9`。
Serialization.cs SHA-256：
`7fd533c746bdfec9107e02a88d4023350846a3edb934da6e442e741e5dfcf6da`。

两份源码的 blob 已独立核对冻结提交对应路径，均一致：DogmaGraph.cs 为
`91b3f771a73f2326dc5f4e06d73203ee8627570f`，Serialization.cs 为
`83a5e9730cd75303f6f94150ad605e6ae46bb6be`。这证明源码来源，不证明 oracle 编译成功。

## 保留的还原失败最小复现

`python scripts/board.py verify build` 实际执行失败，原始回执为
`evidence/build-ff6646314284/result.json`，日志为同目录 `output.log`。
耗时 9.46 秒，未超时，输入未变，退出非零。
全部 14 个项目还原时发生 NU1900：无法从原源 `https://api.nuget.org/v3/index.json`
加载服务索引以取得漏洞数据。包缓存和 HTTP 缓存均为启动消息 44 的实际指定路径；
没有修改源、锁、TLS、审计、警告或固定验收命令。

这是还原环境失败，不能当作源码或测试通过。失败回执原位保留；
主控按正常账户、固定 SDK、原源与锁文件刷新缓存后才有界复验，不手写缓存回应。

当前共享原生 service_index/vuln_index/base/update 实测 LastWriteTimeUtc 为
2026-10-02 08:00:28 UTC，符合主控 70、86 的刷新决定；没有修改缓存内容或时间。

## 固定 dotnet 的失败

`python scripts/board.py verify dotnet` 同样实际执行失败于 14 个项目的 NU1900 还原错误。
原始回执为 `evidence/dotnet-87cf5e306e82/result.json`，日志为同目录 `output.log`。
耗时 9.279 秒，未超时、当时输入未变；total=0，asserted_tests=false，test_projects=false。
零测试不能算通过或零跳过的验收证据。此回执生成后 oracle/契约输入又有变化，
它保留为原始失败复现，不冒充 current 的有效通过证据。

## 当前验收进程

实际 NUGET_PACKAGES 为本工作树 `.tools/nuget-packages`，NUGET_HTTP_CACHE_PATH 为
`D:/AI/Workspaces/NewFitlab/.git/workboard-dependency-http`。在每个固定 verify 的同一
PowerShell 进程中按主控 70、86 设置 `UseSharedCompilation=false`，SDK 仍由 global.json
固定 10.0.401，原命令仍使用 RestoreLockedMode；源、锁、TLS、审计、警告和测试门槛不变。

固定 build 的真实通过回执为 `evidence/build-e8406c62067f/result.json`，40.14 秒，
零警告零错误、exit_zero/not_timed_out/inputs_unchanged 全部为 true。
build 不采集本文或 static-contract 的输入，无代码变更不重复执行。
契约定稿前 dotnet 回执 `evidence/dotnet-d182841d6441/result.json` 实际执行 128 个断言测试，
全部通过、零失败零跳过，20.043 秒；后续 static-contract 修改使该回执过期，
最终使用契约定稿后的 dotnet/handoff 回执，旧通过与失败回执均不删除、不入源码提交。
