# T140复现与直接来源

身份为worker-T140/epoch1；工作树D:/AI/Workspaces/NewFitlab/.worktrees/T140-1，
分支codex/t140-1，基线01621e268489571ff5464e873ae1314c8c905506。
共享消息765/770保实际shell两缓存、cwd/branch/HEAD/common-dir及读回；主控决定763/767。
packet正文189267/210000字节，machine6226702字节且无缺项。

冻结参考来自主控无覆盖复制的raw/patched。原oracle_manifest check=530，
oracle-patch -Action check -RequireOutputs=542/19/39/12、零blockers；
数值前首次ReferenceSeal -Mode Seal封1081文件，回执.tools/T127-reference-seal.json。
之后只用Check，不重建或重封参考。SDK10.0.401、原锁、源和审计保持。

定向命令为固定SDK dotnet test tests/NEngine.Integration.Tests -c Release -m:1
--nologo -v:minimal -p:RestoreLockedMode=true -p:UseSharedCompilation=false
--filter FullyQualifiedName~Host.Static.Ordinary --logger trx，输出到独立.tools/T140-focusedN。
原.tools/T140-focused1.log保3处新增断言xUnit2031编译失败，未执行测试；
focused2.log保新增资源边界控制的double?赋值CS0266/CS8629编译失败，未执行测试。
分别改为Assert.Single谓词重载和Assert.IsType<double>，不改期望、禁用分析器或降门槛。

直接来源为卡内Host/普通应用/资格计划与消费者/Graph session、结果模型和测试。
有界补读InstanceFixture、ExplanationAssertions、QualificationBudgetTests及QualificationRuleTests，
用于合法metadata、真实来源、单Replay与预算/深度控制；不改这些共享文件。
冻结数据只通过CalibrationCases、CalibrationCapture、QualificationFixture.Expected访问，
不复制或重写expected.json。未增加旧引擎正文阅读或新机制族。
