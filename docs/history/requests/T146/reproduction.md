# T146复现与阅读边界

消费任务packet与ordinary-charge-host-binding合同、LEDGER相关Host/配对/组合参考条目。
原T142/T145捕获、期望、比较器及公共fixture保持只读；生产只改三个Host文件。
原控制仅按合同演进四个精确旧测试，不改变用户fault、公式、索引、前缀或来源。
主控决定906及当前main的ordinary-charge-host-focused-fix合同限定
InstallationBoundary的唯一MissingDogma方法；当前main任务卡/机器写域优先原树卡，
执行者不改工作树治理文件。OrdinaryBoundary两个下游请求去charge，显式原bytes保持，
只末尾普通辅助控制用独立去charge请求。所有原断言/公共fixture/冻结参考保持。

## 有界补读

| 路径 | 窗口与理由 |
|---|---|
| NativeFitting/Application/ApplicationFixture.cs | 完整文件，识别原合成default9000及请求charge |
| NativeFitting/PilotMissileDamage/PilotDamageFixture.cs | 完整文件，保101/charge/212及公式原用途 |
| Host/Static/Ordinary/Numeric/NumericFixture.cs | 完整文件，复用已有资格metadata完成 |
| NativeFitting/ChargeValidation/ChargeControls.cs、ChargeStructureFixture.cs、ChargeStructureTests.cs | 完整文件，复用已验前缀/Unsupported真实输入 |
| Host/Static/Ordinary/Groups/GroupHostAssertions.cs | 完整文件，核同图原session来源接法 |
| Host/Static/Ordinary/Installation/InstallationHostAssertions.cs | 完整文件，复用安装诊断与原来源断言 |
| Host/Static/Ordinary/OrdinaryWorkflowTests.cs | 完整文件，确认十二全图/全根回归实际入口 |
| Host/Static/Ordinary/Numeric/NumericHostBudgetTests.cs | 1–95，保256预算/129链回归入口 |
| Host/Static/Ordinary/Numeric/NumericHostFailureTests.cs | 1–60，核资格失败字段 |
| NativeFitting/StateValidation/StateAssertions.cs | 1–75，核状态来源断言 |
| NativeFitting/QualificationReference/CalibrationCases.cs | 1–155，核原31680 rig请求与规划控制 |
| Host/Static/Ordinary/Installation/InstallationBoundaryTests.cs | 1–55，定位实际写域外安装缺dogma失败 |
| src/NEngine.Admission/NativeFitting/Qualification/EveOrdinaryQualificationModels.cs | 1–110，核原失败结果类型 |
| src/NEngine.Admission/NativeFitting/Instances/EveFitInstancePlan.cs | 1–120，核gyro的Active/Overheated原载体 |
| src/NEngine.Admission/NativeFitting/Effects/Application/EveOrdinaryEffectDispatch.cs | 完整文件，识别无charge普通应用真实边界 |
| ne.ps1、Integration.Tests.csproj | 固定SDK/锁/无共享编译、定向TRX与raw引用 |
| docs/requests/T144/reproduction.md、T145/reproduction.md | 参考原check/首次Seal顺序与来源合同 |
| tools/build-oracle.ps1、oracle-patch.ps1 | 1–40/1–30，仅核原check参数，不重建 |

表内测试路径相对tests/NEngine.Integration.Tests。未新增机制族或展开冻结旧源码正文；
旧语义直接消费未修改参考。T145六源码SHA与窗口由原identity固定测试实际核查。

补读文件SHA256与上表展开路径一一对应（实际读取时字节；安装控制原字节保首轮快照）：

| 文件 | SHA256 |
|---|---|
| ApplicationFixture.cs | 36a863320e204e2954c8849c9ea9b56d3fedf069ef78acf747f8c943a4bda469 |
| PilotDamageFixture.cs | 0d50469ee4ede3a87f87492b01c6988744782b11d8995e4fd3bfe53ff400859d |
| NumericFixture.cs | f8724afb0ebf2e26187cc2051972cfd69987fcb8dcaaf799b8b453cdf6f8ff5d |
| ChargeControls.cs | 055110046a7f07df0e683233f59c85a6cd066f1cb4eebf070965d5a557df9d60 |
| ChargeStructureFixture.cs | 57ca6b1bc68a527c5b5f0b8ffe2ac97f19455c5afdc68442de1db3ae073ebf2f |
| ChargeStructureTests.cs | 1de53c66b93d766741118bc015c74d3f35499661d81dac93251fcc12ce66c747 |
| GroupHostAssertions.cs | 4543f70c673923dfb1e35433428915f1e8abb10f0b0c7c8b37869c039ae53fb9 |
| InstallationHostAssertions.cs | 7017c562630c023f7c169a51b32a65c03b269379fa9b2b0603ca8b550583d26d |
| OrdinaryWorkflowTests.cs | 4a7e507beae0169f53fa92ea28250effaa045a0353c048237ae6aa0f2e38dba0 |
| NumericHostBudgetTests.cs | d419ac6f7eb54e0bf27685880ebfeeb9952e21eacc55926a1ff69f0d394cc8e3 |
| NumericHostFailureTests.cs | 3226dad4d04c8096c8cd54e6710fd36c5dedc26d3f7fa445b420cd9457ac4716 |
| StateAssertions.cs | b40db9fc15375847f402220106ec144831948a115c764b4726e2323ff112cea7 |
| CalibrationCases.cs | f74432466ba73043b2abe6ce7ab9748afa0cb5087cd9cce37a8adab3d47c6eed |
| InstallationBoundaryTests.cs | db72ad97017322183b06dfcb357e093afeb3a0b785c5af4e8c0905a090627a2d |
| EveOrdinaryQualificationModels.cs | 129dde871532c2043e39fd967e8ed3c9db83348c26df6082db0f618cb76083b1 |
| EveFitInstancePlan.cs | 702404754252f2e1882c0ce751387922c970a54aa30a2b43a629b5789cb2b230 |
| EveOrdinaryEffectDispatch.cs | 60eee2706e91934910bffb46cf8ba4fd6f1f742a6b666724588444285100ba38 |
| ne.ps1 | ce4981e4270e6f06fd7cdd36a50e41b785ad75ef852201a8a0180f8ad29c6fca |
| Integration.Tests.csproj | 8b6aea3723d700434d2edb06fd9198f813485fd20b567dba7bc7a0af7acf68f1 |
| T144/reproduction.md | a80ed81e8b096b5b9c51f67c9f651ef670741879bb6908840fa36c05755bb783 |
| T145/reproduction.md | 545418626fd7854aa56d167522c65f4df1172a9fd017aed984f8b1a298e36d4c |
| build-oracle.ps1 | 8b2d0fb66004b3dd5d79e5008554460a3349764198cf0dd160f3fe1f3a1a4f2c |
| oracle-patch.ps1 | 16303431e979c8dd4d14d7f9cdb6e0a6cf86064f2f33723ff5d7062bbf3a44ff |

## 验证入口

参考资产由主控完整无覆盖复制。数字前原check通过后首次Seal，之后只Check；
不得重建、覆盖或数字后补Seal。固定SDK/锁/源/audit/TLS与两实际缓存保持。

    python tools/oracle_manifest.py check
    pwsh -NoProfile -File tools/oracle-patch.ps1 -Action check -RequireOutputs
    pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Seal
    pwsh -NoProfile -File ne.ps1 test 'FullyQualifiedName~Host.Static.Ordinary'
    pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
    python scripts/board.py verify build
    python scripts/board.py verify dotnet
    python scripts/board.py verify handoff
    pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check

数字及完整180/600/60按主控共享消息明确窗口执行。所有日志/TRX与生成回执留工作树，
不纳入源码提交；真实HEAD、测试数、证据与已读序号由最终board handoff记录。
任何失败保留原轮次及最小复现，不降低断言或自行扩大写域。

合法gyro双胞胎仅把T145原请求gun1弹药恢复178，保原gyro Active与Overheated及首/末位置。
固定测试先调用未修改公开Analyze取得完整诊断，再与Host原状态列表比较；
不把Host结果写为旧期望，也不新增或覆盖冻结参考文件。

## 原失败最小复现

首个定向运行的原日志/TRX在.tools/T146-focused1，三个涉及源码的完整原字节在
.tools/T146-focused1-inputs。原输入由相同基线fa883a0的公共fixture和这些源码确定。
定向265项实际执行，原7失败均是断言失败，没有跳过或降低标准。

- OrdinaryBoundary的UnsupportedAdapter、RequestedStateWithMissingDogma、ExplicitEntry三个
  控制原带default9000合成charge或缺typeDogma，实际在配对阶段Unsupported，
  返回ChargeRejected，尚未到原ApplicationRejected断言。保留这些原失败，最窄方案是
  方法内去除与下游用途无关的charge，保全部原错误、字段、位置及显式入口断言。
- InstallationBoundary的MissingDogmaStaysTypedAndPreservesLaterSlots两offline参数原从
  三个484炮移除typeDogma但保装载弹药，配对DefaultEffect Unsupported先于安装检查。
  原四诊断/两Slots/离线rig控制必须保持；只去对应484的无关charge属于单方法请求演进，
  精确旧文件写域由主控决定，不通过生产绕过或改期望解决。
- 新planning两个参数原无rig，rename rigSize不触发rig规划，实际正确进入GraphRejected。
  保原QualificationRejected/RigSizeDefinition断言，方法内补已有合法31680 rig，
  使缺rigSize规划真实可达；没有放宽原期望。
