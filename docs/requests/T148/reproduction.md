# T148公开技能参考复现

基线55666a96110863e8f45cd5aeef7d8cc76051d6a8，独立SkillReference目录；不修改生产或台账。
冻结Core SHA256为6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f。
固定SDK10.0.401、原锁/源/审计；实际NUGET_PACKAGES为本树.tools/nuget-packages，
NUGET_HTTP_CACHE_PATH为共享Git目录workboard-dependency-http。

## 原始捕获与冻结

`.tools/T148-probe/round1`保留六份真实T113/T114、公开完整Analyze、独立Compile、原新请求、
完整计划sources-full、原31副本、原manifest、独立store及store-manifest、identity与receipt。
主控消息851独立核实后批准完整机械冻结；六样本不重跑、不从投影产生旧期望。
freeze.py只组装Actual/Admission/Control/Sources/Compile，identity逐字节复制；不读取source-full，
不裁公开字段、数组或null，不计算数值，已有目标或冻结回执均拒绝覆盖。
`.tools/T148-freeze-receipt.json`记录每份来源/目标哈希，留在工作树，不纳入源码提交。
测试只读取冻结JSON，绝不生成或更新期望；冻结脚本不在build/test调用链。

初始缺oracle资产，由主控839完整无覆盖复制；原check raw530、patched RequireOutputs542通过，
数字前首次Seal为1081文件，保存在.tools/T127-reference-seal.json。之后仅Check，不重封存或重建。
原六Probe、首次Seal、完整source-full及失败/中断记录保持原位，不为恢复会话重做捕获。

## 有界直接阅读

| 冻结源 | 窗口 | 用途 |
|---|---|---|
| Dogma/EveFitting.cs | 172–178、236–257、313–319、430–455、1033–1055 | Analyze/Compile及技能诊断调用链 |
| Dogma/EveRequiredSkills.cs | 1–17 | 六对必需技能声明 |
| Dogma/EveSourceTemplates.cs | 1–16 | 技能280来源 |
| Fitting/Contracts.cs | 63–72 | FitIssue契约 |
| Attributes.cs | 1–9 | 异常四字段 |

各文件完整SHA固定于SkillReference/identity.json。卡包以外仅有界读取ne.ps1、
现有SkillReference草稿及获准主线ordinary-skill-reference合同，不扩大新机制族。
来源断言每验证局部缓存文件哈希和原行，所有原引用仍逐一核对，减少重复I/O而不删断言。

## 命令

新工作树缺资产先报主控，完整无覆盖复制后原check/RequireOutputs及首次Seal必须先于数字。
已有本树只执行Check；所有dotnet命令指向10.0.401 SDK，且须等主控明确窗口放行。
每步失败即停止该链并保留日志。

```powershell
python tools/oracle_manifest.py check
pwsh -NoProfile -File tools/oracle-patch.ps1 -Action check -RequireOutputs
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
dotnet build docs/requests/T148/Probe.csproj -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false
dotnet docs/requests/T148/bin/Release/net10.0/Probe.dll .tools/T148-probe/new-round
dotnet test tests/NEngine.Integration.Tests -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false `
  --filter 'FullyQualifiedName~NativeFitting.SkillReference'
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
```

本树round1已亲核，不为恢复会话重做Probe。完整180/600/60唯一窗口由主控预约，
`python scripts/board.py verify build`、`verify dotnet`、`verify handoff`保存原始证据。
生成evidence、store、31副本和source-full留工作树，不纳入源码提交；只提交本卡允许产物。
执行者提交不等于主控集成、accept或产品资格，五Pending及产品门控保持。
