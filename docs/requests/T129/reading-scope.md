# T129直接依赖阅读范围

基线05698936bce0caf7ce111bb5d953133dfa5bdaef；初始board packet为181410/220000字节。
按AGENTS、任务卡、tasks.json交集施工，仅消费当前可信展开/结果容器，不改冻结参考、内核API或门控。

限定包外的直接依赖：

- 主控决定611明确补读native-pilot-missile-damage及T900/pilot-missile-damage-contract，
  核角色公式、101触发记录、双阶段与全部Caracal图根。
- NativeFitting/ImperativeSkills/CompleteMissileGraphTests、PilotMissileDamage/PilotDamageTests、
  TrustedPhaseTests、PilotDamageFixture：复用完整图/公式故障控制。
- NativeFitting/Application/ApplicationFixture、ApplicationStateTests、JumpPortalApplicationTests、
  OnlineResources/OnlineResourceControls、OnlineResourceEdgeTests：允许适配的原断言与控制数据。
- NativeFitting/Effects/Declarative/EffectFixture、Graph/NativeGraphFixture：真实公开准入和独立冻结图。
- Effects/Selectors/EveDeclarativeSelector.cs前48行：确认签名拒绝与挂载弹药无关，状态控制不携带
  未支持的合成武器/弹药组合；NativeGraphOracle既有Assemble入口只用于独立数值故障期望。
- NativeFitting/StateValidation/StateAssertions、DeclaredStateValidationTests及StateControlTests签名：
  复用冻结诊断比较，不用新规则生成期望。
- Host/Static/ServiceAssertions、EveNativeStaticFailureTests：复用完整求值比较及故障/兼容合同。
- Host/Static/Explanation/Output/ExplanationOutputAssertions.cs前40行及主控消息633/635指定的
  main T900/ordinary-constructor-compatibility.md：旧反射签名最小复现及精确重载授权，不合并主线。
- ne.ps1、Integration.Tests.csproj、tools/build-oracle.ps1、build-patched-oracle.ps1：固定SDK、
  原生还原和raw/patched封存入口，仅读施工所需入口，不修改脚本。

不另读冻结机制正文，不扩展机制族。数据文件通过既有公开fixture加载；未修改冻结输入/参考比较器。
