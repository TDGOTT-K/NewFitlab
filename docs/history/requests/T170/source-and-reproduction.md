# T170 来源与最小复现

固定消费基线 `0626bb5881bbf7ad10add92096c07a0bae156b26` 与 launch 的 dependency_pins；
普通输出合同为 T900/ordinary-static-output-contract。T169 在途树不是来源。

补读限于当前阶段模型、真实流水线及同机制测试：WeaponTailFixture/PrefixTests/SessionTests/
ArithmeticTests/Assertions、QualificationFixture/FailureTests/BindingTests、FinalWeaponFixture/
Assertions、MissileFlightFixture、WeaponFixture/SourceFixture、MixedTailReference 原完整消费者/
FullJson/Observation、SkillHostCases/SkillCases、HullHostCases/HullCases、ApplicationFixture/
EffectFixture/InstanceFixture、原显式 Output/Explanation Output assertions 与边界控制。
没有扩展机制族或改参考、服务、准入、内核及公共 API。

旧解释缺陷的四个真实复现均由 OutputRejectionTests 的固定输入产生：cycle raw=0 的 charge
拒绝、module overheated 无 overload 的 application 拒绝、移除真实102定义的冷 roots 规划拒绝、
capacity=0 的消费 reload 拒绝。修复前回执
`artifacts/probes/b243c06384154d56b81294d8c69aded9/result.json` 实际四失败/零跳过；前三
NullReference 位于 EveNativeStaticResult.State，第四原 QualificationRejected 被序列化为 Evaluated。
日志与 TRX 保在同目录，不纳入源码提交。

最小复现命令使用主控 board 入口与本树 root：

```powershell
python D:/AI/Workspaces/NewFitlab/scripts/board.py --root D:/AI/Workspaces/NewFitlab/.worktrees/T170-1 dev-test tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj --filter FullyQualifiedName~Ordinary.Output.OutputRejectionTests
```

本卡其它首失败保存于 artifacts/probes，均为新增断言或测试写法：

- b57226367c8a40a5982b29af09d3540e：六例中两条“后炮完全无read”断言遗漏原更早 group 前缀。
  合同只要求后武器 final 不读取；断言明确保 group 原前缀、禁止后 damage/cycle。
- e57151b35ad949ab8b137954cd1ee047：partial 夹具给不存在的原显式 ship49 赋值，用错只替换
  helper；改用原 QualificationFixture.Value 准入前追加控制属性，未改变既有 helper。
- b5e6ded5358f4f43a12e11812a0103a3：编译零执行，xUnit1031 阻塞式任务与 xUnit1025 ±0 相同
  InlineData。并发用 async/await，零符号用 bool 定例与原64位构造。分析器、警告门槛不改。
- 5dc838918bfe482ea2d8ce143f2c26c2：新增 user 故障控制使用 LocationModifier，真实目标不是
  ship，故原 FirstFaultIndex=-1；按原 NativeGraphFixture 改 shipID/ItemModifier，并明确断言实际
  ship 边存在。另一个 ship14 控制同上改原追加 helper。生产求值/输出与冻结规则不改。

上述生成证据及原失败不删除、不追认；正式 build/dotnet/handoff 由主控稳定组合验收。
