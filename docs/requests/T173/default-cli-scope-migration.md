# 旧普通 CLI 的默认 Scope 断言

T173 共同 Prepare 接 Scope5 后，T171 的旧实际 CLI 测试仍固定 Scope4：
`tests/NEngine.Integration.Tests/Cli/Ordinary/EveOrdinaryStaticCliTests.cs` 的
`Two_real_commands_keep_six_frozen_outcomes_full_sources_and_exact_host_bytes`，第44–45行。
该文件不在 T173 允许写域及12方法迁移表内，执行者未修改它。

最小复现使用当前主控 board 入口、--root 本树执行 dev-test，项目为
tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj，非空 filter 为
FullyQualifiedName~EveOrdinaryStaticCliTests.Two_real_commands。
原失败回执 artifacts/probes/ceb29513f75d4ebb8d8606d6fb4c362b/result.json，
实际6项、0通过、6失败、0跳过；日志/TRX保持。失败均为 Expected:4 / Actual:5，
发生于首 Scope 断言，不证明任何旧来源/数值/真实进程断言已通过。

建议主控最窄迁移该方法：显式 Scope 期望4→5，
WeaponTailAssertions.Outcome(observed,q)→Outcome(observed,q,5)。
全部六样本、Frozen/来源/顺序/partial/字节/用户封锁/真实进程/只读断言保持。
旧二参 Outcome 固定4，显式 Scope0–4及 OutputPipeline 均不变；不能改默认二参推导实际 Scope。
T173 自己新增的五路径/两命令 Scope5 测试覆盖自然、跳读、count/带宽partial与tail拒绝。

主控消息1283确认由T900在精确集成后处理该旧方法，并保留全部原断言。
执行者继续完成允许写域内检查；该主线动作尚待实施与验证，不能伪称旧 CLI 回归全通过。
