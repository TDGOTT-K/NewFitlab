# T136阅读与验证来源

初始包由 `board packet T136` 核对：143229/190000字节，机器包6223867字节，无缺失。
使用任务卡所列Graph/Explanation、实例、Dogma分段API、固定夹具和比较器；旧比较器不修改。
LEDGER按expanded_graph/segmented_root_compiler恢复，不修改台账。

有界补读：Kernel/Attributes/AttributeEvaluationReplay.cs确认Replay真实类型及槽/事件；
Host/Static/ServiceAssertions.cs确认用户结果逐字段比较；Graph/Explanation/EveNativeExplanationTests.cs
的unit0夹具；Input/InstanceFixture.cs确认控制单位表；T127/ReferenceSeal.ps1、oracle-patch.ps1、
oracle_manifest.py入口及ne.ps1确认固定检查/SDK。冻结求值复用NativeGraphOracle公开入口，
不补读新机制族，不引入新参考算术或修改冻结资产。

参考由主控消息676/680批准并完成缺失raw/patched完整复制。数值前原check530、patched check
RequireOutputs（542源/19补丁文件/39替换/无blocker）及首次Seal1081完成；数值后只Check。
工作树保留 `.tools/T127-reference-seal.json`，生成资产不提交。

首次定向命令固定10.0.401 `dotnet test tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj
-c Release -m:1 -p:RestoreLockedMode=true -p:UseSharedCompilation=false
--filter FullyQualifiedName~Graph.Qualification` 在NuGet还原阶段报NU1900，未编译/执行断言。
原日志 `artifacts/T136/directed-1.log`，主控消息681记录两缓存原值及原生刷新请求；
主控决定685确认固定SDK原生locked restore成功、14个还原域锁文件hash不变，四原生HTTP缓存刷新。
恢复后定向资格30/30及完整Graph/Explanation/T134定向129/129均通过；日志和TRX保留于
`artifacts/T136/directed-2.log`、`directed-3.log`及对应结果目录。未更改锁、源、审计、TLS或门槛。
