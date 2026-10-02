# T109 原版 oracle 构建环境

## 当前固定验证

主控决定 69 批准三个 Netlib 参考补读，刷新原生 NuGet 缓存，
并要求命令进程 `UseSharedCompilation=false`。
实际 service_index/vuln_index/base/update 时间为 2026-10-02 08:00:28 UTC，
由正常 NuGet 生成；执行者未手写缓存或改时间。

最终源码验证：

- `evidence/build-c314591b1945/result.json`：9.588 秒，零警告零错误，三个检查均 true。
- `evidence/dotnet-ec4686100e8d/result.json`：18.677 秒，135/135 实际执行，零失败零跳过，
  `asserted_tests/all_passed/no_skips/test_projects` 均 true。

保持固定 SDK、锁文件、原源、TLS、审计与警告门槛。
当前没有已知执行阻塞；历史失败回执保留原位，不删除或当作 current。

## 当前原版产物

原版 oracle 已通过 `./ne.ps1 oracle` 校验：冻结提交
`d45e7547f6daba2a9d94707ac30d85b2e60b59c8`，SDK 10.0.401，530 个源码文件，
`detMathPatched=false`。没有删除或修改冻结源码、导出包、公共工具或 ACL。

隔离编译只在命令进程设置 `UseSharedCompilation=false`，使用相同固定 SDK，
`RestoreLockedMode=true`、Release、`-m:1`，零警告、零错误。
现有失败导出保留原位，用已有 `oracle_manifest.py write` 记录真实已编译产物的来源，
再运行原 `./ne.ps1 oracle`，返回 `Verified existing frozen raw oracle`。
来源生成器所在进程只追加固定 SDK 的 PATH 和旧源精确 safe.directory，不改全局配置。
默认共享编译曾报 CS2012；隔离成功是共享编译进程权限问题的线索，不作为完整根因证明。

## 最小复现

工作树为 `D:/AI/Workspaces/NewFitlab/.worktrees/T109-1`，
基线为 `5f967d8c65760f06b1278660901c23b298e0c831`。
`NUGET_PACKAGES` 为本工作树 `.tools/nuget-packages`；
`NUGET_HTTP_CACHE_PATH` 为共享 Git 目录 `workboard-dependency-http`。

1. 执行 `./ne.ps1 oracle`，Git 对固定旧源报告 dubious ownership。
2. 仅在该命令进程追加 `safe.directory=D:/AI/GPT6/N号引擎-维护-0.201-r45`，
   不写全局 Git 配置，再执行 `./ne.ps1 oracle`。
3. 原版源码导出与还原成功，编译报 CS2012，零警告、一个错误。

失败文件：
`oracle/raw/src/src/NEngine.Core/obj/Release/net10.0/NEngine.Core.dll`。
错误：`Access to the path ... is denied`。
执行者没有修改冻结资产、ACL、构建脚本或验收门槛。

## 影响

原版产物已经齐备，当前完整 build/dotnet 已通过。
仅 T109 数学测试不依赖原版 oracle，可用独立数值探针定位数值问题。

## 固定 build 的依赖审计阻塞

`python scripts/board.py verify build` 的原始失败回执为
`evidence/build-6d0b3aa0c79c/result.json`，日志为同目录 `output.log`。
源码行数/宽度门控通过；14 个项目的锁定还原均报 NU1900，
无法从原 `https://api.nuget.org/v3/index.json` 获取漏洞数据。
9.275 秒结束，未超时、输入未变，零警告、14 个错误，尚未进入编译。
执行者未更换源/锁、关闭 TLS/审计、改警告级别或手写 HTTP 缓存。
该失败发生于主控原生共享审计缓存刷新之前；没有重复同一失败还原。

完整 `python scripts/board.py verify dotnet` 的首次失败回执为
`evidence/dotnet-da78979adea3/result.json` 与同目录 `output.log`。
9.123 秒结束，未超时、输入未变；原始套件实际测试数为 0，
`asserted_tests=false`、`test_projects=false`，不能把零失败/零跳过误当通过。
该调用仅完成卡内必须执行的首次 dotnet 固定套件，没有循环重试。

## 独立数值诊断

命令 `./docs/requests/T109/math-probe.ps1` 使用固定 10.0.401 SDK 的 csc，
引用当前锁定的 xunit.v3 3.2.2 断言库并直接编译本卡真实源码和测试。
7 个真实测试方法逐项调用并通过，含 4096 组输入的三个入口与特殊值逐位断言。
这是依赖故障期间的补充诊断，没有降低完整套件或分析器门槛，
不能当作 board dotnet/current 或 EVE 差分。
