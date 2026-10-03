# T120：固定数字验收耗时阻塞

当前工作树为 D:/AI/Workspaces/NewFitlab/.worktrees/T120-1，分支 codex/t120-1，
基线 516e9e7b969be596990931fe765e079db5b14532。
源码门控与固定 Release build 通过；完整数字断言全部通过，但数字套件超过原 180 秒。
不能据此宣称有界验收通过，不增加预算或启动第三轮数字修复。
独立 handoff 在17.119秒退出失败，原因是全局 T020 阅读包超预算；本任务无权改该卡或门控。

## 最小复现

在上述工作树使用 global.json 的 SDK 10.0.401 和原锁文件，实际进程环境为：

```
NUGET_PACKAGES=D:/AI/Workspaces/NewFitlab/.worktrees/T120-1/.tools/nuget-packages
NUGET_HTTP_CACHE_PATH=D:/AI/Workspaces/NewFitlab/.git/workboard-dependency-http
python scripts/board.py verify dotnet
```

原生 NuGet service_index/vuln_index 的实测缓存 UTC 为 2026-10-03T14:24:18Z，
vuln_data_base/update 为 14:24:19Z。没有改源、锁、TLS、审计或警告级别。
raw 为原冻结 d45e7547f6daba2a9d94707ac30d85b2e60b59c8/530 源文件；
patched 为同源完整隔离资产/542 源文件、19 文件39替换，两者均在数字测试前完整封存。
数字测试之后未重建或修改参考资产。

`evidence/dotnet-b88581407b67/result.json` 与同目录 output.log、三份 TRX 保留原位：
exit_zero=true、inputs_unchanged=true；3 项目923实际执行、923通过、0失败、0跳过；
duration_seconds=185.764，not_timed_out=false，passed=false。
`evidence/build-f791e6dae3a6/result.json` 为当前源码的成功 build，8.289 秒，零警告、零错误。
证据不纳入源码提交，由主控检查生成回执和 current 身份。

主控决定363限定第二轮仅修正新控制夹具的来源选择，不删期望或降低门槛。
实际冻结依赖边显式断言 ship→ship 的 114→37→116，循环边显式断言 116→116，
原来源包装同一对象、实际 Apply、Unsupported索引、早fault遮蔽、冻结DOGMA_CYCLE与读取停止均保留。
当前无失败断言；剩余问题是固定数字套件的耗时，提交仅供有界审查，不构成主线接受。

## 原 TRX 的有界耗时定位

以下秒数直接读取原三份 TRX 的 UnitTestResult.duration，不是重跑或额外计时：

| 用例（Integration.Tests 内） | 秒数 |
|---|---:|
| OraclePatch.OraclePatchTests.RepeatedPatchAndBuildCheckTheWholeSetAndKeepIdenticalManifest | 66.6467544 |
| Static.StaticSnapshotQueryTests.FourNativeSnapshotsMatchFrozenBaseInBoundedBatches，Caracal all skills | 19.9200195 |
| NativeFitting.Graph.EveNativeGraphAdmissionTests.RealPlansUseIndependentFrozenSelectionAndOrderedNumericRoots，Caracal | 10.0406082 |
| Graph.Explanation.ExplanationUnsupportedTests.UnsupportedCycleRetainsIndexAndEarlierFaultMasksItsStatus，false | 0.8234724 |
| Graph.Explanation.EveNativeExplanationTests.SourceThenRankingFaultsPrecedeConflictingAssignment，false | 0.6990333 |
| Graph.Explanation.ExplanationUnsupportedTests.DepthDependsOnOrderedRootCacheAndExplanationKeepsThatContract，true | 0.4735583 |

新增解释用例33项均通过，TRX duration 总和8.9595745秒，最慢0.8234724秒。
用例可能并发，耗时总和不能当作套件墙钟分解；不能从这张表直接断定全部超时原因。
最慢旧用例涉及隔离补丁测试，它不重建本任务预封存的 oracle/raw 或 oracle/patched。
旧测试/helper 不在本任务修改或诊断正文阅读范围内，交主控定向核查。

新增用例源码调用点与成功 TRX 可确定：28次 EffectFixture 创建/独立控制 SdeStore 导入，
1次共享 ExplanationRealFixture 的真实 SdeStore 导入，真实4个重排用例复用此 store。
新增路径显式调用38次 NativeGraphOracle.Assemble、72次冻结 DogmaEvaluator 构造；
这些是按有限用例和调用点推算的次数，不是运行时性能计数器，也不是旧套件初始化次数。
生产解释没有旧 DLL 或冻结初始化。原参考封存各一次，测试后未重建。

固定数字工具 session 已结束，exit0，三项目 TRX/check_trx 完整。
工具 shell 的 Get-Process 全量名称枚举未发现 dotnet/testhost 进程。
Win32_Process 的命令行/父子树查询被当前执行身份拒绝访问，不能据此提供完整进程树证明；
无可见残留数字执行进程，没有擅自终止其他任务进程。

## 独立 handoff 阻塞

最小复现为同树 `python scripts/board.py verify handoff`。
原回执在 `evidence/handoff-ea9191a75861/result.json`，日志在同目录 output.log：
17.119秒，exit_zero=false、not_timed_out=true、inputs_unchanged=true。
tools/check_handoff.py 的全任务 packet 检查在 scripts/workboard/model.py:222 拒绝，
精确错误为 `ValueError: read packet too large; split task: T020`。
T120 自己的 packet 为204642/260000字节，缺失原文件集合为空。
T020 卡/阅读预算与 handoff 工具不在本任务允许修改范围；不改预算、不绕过检查，不重跑。
本请求补入失败定位后，handoff 的原文档输入已变化，原失败回执保留用于诊断，不能当 current 通过。
