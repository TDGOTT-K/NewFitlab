# T151有界复现

基线7dd34f3241cec96ac7a222b6b026f38eca9d8351，分支codex/t151-1，worker-T151/epoch1。
主控960核实际request/SQLite20字段、wrapper19644及真实codex23604命令为gpt-6.1-sol/high。
实际两缓存为本工作树.tools/nuget-packages及共享Git目录workboard-dependency-http。
固定SDK10.0.401、原源/锁/audit，不重建原参考；raw530/patched542检查及数字前1081Seal保持。
生成回执、日志、TRX与封存留在工作树，不进入源码提交。
主控987授权当前main d686e12513cb7ced27c1543a9b082da55fe794f4的最窄七方法输入修复；
只读main的skill-synthetic-control-input决定、T151卡及机器图，不修改本地治理或原launch身份。
原focused1失败保留，定向复验使用新.tools/T151-focused2目录且须另获数字窗口。

## 直接补读

初始packet181363/190000字节，机器文件/目录完整；不把冻结巨型JSON注入文本读包。
直接补读限下列当前API/测试，理由是复用完整机器参考比较、原Host视图、来源断言与固定入口。
SHA256对应补读时的原文件，用于定位阅读对象；允许文件的提交内容可随后演进。

| 文件（相对项目根） | SHA256 |
|---|---|
| tests/NEngine.Integration.Tests/Host/Static/Ordinary/Charge/ChargeHostAssertions.cs | 7ab26942c8e6c32f267abcf095bddc24797cb8b5524e8af9ddf1966ed20ab68c |
| tests/NEngine.Integration.Tests/NativeFitting/ChargeValidation/ChargeAssertions.cs | b2a295cd8097a7992b9301f13a9afef673188ccfc42eccbaa90d998519e4b1c8 |
| tests/NEngine.Integration.Tests/NativeFitting/SkillReference/SkillReferenceTests.cs | a2588255f94435385ed91f2f7f2ddef18c198766851cc25aa167ebec444c26e6 |
| tests/NEngine.Integration.Tests/NativeFitting/SkillHostReference/SkillHostReferenceTests.cs | acaf2309649e9a2b4e61406a0c81ff6e0ca4dbac8fbfc6fda325187a8d04a70c |
| tests/NEngine.Integration.Tests/NativeFitting/Application/ApplicationFixture.cs | 36a863320e204e2954c8849c9ea9b56d3fedf069ef78acf747f8c943a4bda469 |
| ne.ps1 | ce4981e4270e6f06fd7cdd36a50e41b785ad75ef852201a8a0180f8ad29c6fca |
| global.json | e0c0882461e712f6c2c66241bf2f175c60832e3ff077dc26091ff8c661d4193e |
| tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj | 8b6aea3723d700434d2edb06fd9198f813485fd20b567dba7bc7a0af7acf68f1 |

| tests/NEngine.Integration.Tests/Host/Static/Ordinary/Installation/InstallationHostAssertions.cs | 7017c562630c023f7c169a51b32a65c03b269379fa9b2b0603ca8b550583d26d |
| tests/NEngine.Integration.Tests/Host/Static/Ordinary/OrdinaryWorkflowTests.cs | 4a7e507beae0169f53fa92ea28250effaa045a0353c048237ae6aa0f2e38dba0 |
| tests/NEngine.Integration.Tests/Host/Static/Ordinary/OrdinaryBoundaryTests.cs | d3ea249452605c57cf6a39b2cfe442d41fda8188841879b86502a7f6c650be7a |
| src/NEngine.Admission/NativeFitting/Effects/StateValidation/EveOrdinaryStateValidation.cs | d9402fd87fb1407071f711228b77aa2461df7b6ccf6a3d6f424958017c035a0b |
| src/NEngine.Admission/NativeFitting/ChargeValidation/EveOrdinaryChargeResult.cs | 717f2a7ad4ba743a5cf1929a5ae9ca4a070224ee3084fcfa663109bdac739374 |
| src/NEngine.Admission/NativeFitting/ChargeValidation/EveOrdinaryChargeValidation.cs | afc234ccb9dd5eb3dc379169e8611ecffe6f4bff55ebe27e929eff388857c4a9 |
| docs/requests/T149/reproduction.md | 618a0aadd84d6947bba6e9587e0c0559ab2cf2446d266eae900a0076be4b7f9b |
| tests/NEngine.Integration.Tests/Host/Static/Ordinary/Numeric/NumericFixture.cs | f8724afb0ebf2e26187cc2051972cfd69987fcb8dcaaf799b8b453cdf6f8ff5d |
| tests/NEngine.Integration.Tests/NativeFitting/InstallationValidation/InstallationFixture.cs | 1c12f4e1c3bbb33be9cb448a3789a78e1d00c733d1899c5d3eb95da60c0cd01f |
| tests/NEngine.Integration.Tests/NativeFitting/QualificationReference/CalibrationCapture.cs | 0bf0eede483736db9e47e9c4124cf7ed8615c87f8fdb4706044002f3b5cd535d |
| tests/NEngine.Integration.Tests/Host/Static/Ordinary/Charge/ChargeHostTests.cs | 1f6ea57c2f1c79cacc67c153a1a336cb5ef8030da84f42a500105311756012b1 |
| tests/NEngine.Integration.Tests/Host/Static/ServiceAssertions.cs | fc6e57b44c5f587c91c128e49323f1cd0c6a75581446c081007054a4af9939c5 |
| tests/NEngine.Integration.Tests/Host/Static/Ordinary/OrdinaryFaultTests.cs | ac0a081d4cae2b7d7626aee17791b970b66409901c7fa4a9e95e14e6d55dd447 |
| tests/NEngine.Integration.Tests/Host/Static/Ordinary/Numeric/NumericHostBoundaryTests.cs | 03a385665c621c95b538d12fd09fb4b1f6caa84cc42e14ff83e40e968822d4df |
| tests/NEngine.Integration.Tests/NativeFitting/PilotMissileDamage/PilotDamageFixture.cs | 0d50469ee4ede3a87f87492b01c6988744782b11d8995e4fd3bfe53ff400859d |
| tests/NEngine.Integration.Tests/NativeFitting/OrdinaryQualification/QualificationRuleTests.cs | e5b162dc1b7b434aeff748c959383986c240789708cd11c5bb80e5ddb91a6e7b |
| tests/NEngine.Integration.Tests/NativeFitting/OrdinaryQualification/QualificationFixture.cs | e0797337480cc27caae237c2fb123b23bc4eb0473adbe8a6fe19a107e5dd17e1 |
| tests/NEngine.Integration.Tests/NativeFitting/GroupQualification/GroupQualificationFixture.cs | 4d88762a01936bde0b2de0f0f9f5b1826a5b0560a4a67807c34f534876ac8a47 |
| tests/NEngine.Integration.Tests/NativeFitting/OrdinaryQualification/OrdinaryQualificationTests.cs | 9006cf998b884d2ce887cd9a4a75cdc0d9c91d2a72a71e924584e80ba0235f52 |
| tests/NEngine.Integration.Tests/NativeFitting/GroupQualification/GroupQualificationTests.cs | abf672514cd750579e273a0d4d58aa5bbb3ced6c9fe077825469f629209bace6 |
| scripts/board.py | aee36ba5727fb536aeb2d0d7e0e1b079eae6c5fe38ceda0f903fe16dea095fc2 |
| scripts/workboard/store.py | fc5d79623e07975936f80c8894bd889c4558ad39a7ad9d0e71e957f47dfe4b58 |
| scripts/workboard/dispatch.py | a6421a2b2768eb97b2af59a0d817dfd19c51370f5fa2b6b9a61d6b7b695e4072 |
| scripts/workboard/model.py | 1ff0fd7310f32dbaeb86070861031af688b2f240aa175a63fa6f760b461dbbda |
| scripts/workboard/evidence.py | 4ff2cad81a3968cea97d19141f67ad7592ffa9289b4461cbfc710824aa87b4a2 |

上述额外文件分别核完整对象/来源与封闭集合、十二合法全图/根、原能力/查询控制、
原状态类型、charge Unsupported返回和原check入口。另定向读取NumericFixture.Complete、
InstallationFixture前100行与CalibrationCapture前48行，核原合成资格输入及IEEE64序列化。
ChargeHostTests核现有前置控制；ServiceAssertions只查Evaluation比较器签名。
后三项为focused1真实失败后定向恢复原故障输入，界定最小技能补足方案；请求见synthetic-control-skills.md。
Qualification相关五项仅定位其他CompileWithInstallation直接消费点与输入来源，窗口依次为61–92、
1–31、1–33、1–35、1–37，不扩资格机制或改这些文件。
三个board工具仅关键词定位submit/launch字段处理，精读board.py 33–42/95–96及store.py 167–180，
确认submit读取JSON文件、要求提交HEAD并自动保原launch全部20字段；不修改工具、身份或台账文件。
model.py 244–301/evidence.py 88–110仅核handoff阅读包溢出及现有证据current判定，不改工具。
无新机制族或冻结正文阅读。

## 验证命令

每条数字命令须获主控明确错峰窗口；不能把未运行的草稿当验收通过。首次Seal后仅Check。

```powershell
python tools/oracle_manifest.py check
pwsh -NoProfile -File tools/oracle-patch.ps1 -Action check -RequireOutputs
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Seal
python tools/check_source.py
pwsh -NoProfile -File ne.ps1 test -Results .tools/T151-focused1 `
  'FullyQualifiedName~Host.Static.Ordinary|FullyQualifiedName~NativeFitting.SkillReference|FullyQualifiedName~NativeFitting.SkillHostReference'
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
python scripts/board.py verify build
python scripts/board.py verify dotnet
python scripts/board.py verify handoff
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
```

定向集合含本卡投影、旧构造精确演进、原六/十整对象参考及十二图全部根，不裁旧测试。
当前定向为.tools/T151-focused2：356/356通过、0失败/跳过；与原focused1全部testName/testId一致。
原focused1的13个真实失败、TRX及日志仍在原目录，复验不覆盖或追认它们。
五Pending、完整adapter/首故障/资格、兼容、战斗、注册、性能及产品门控保持。
执行者只提交允许产物，不自行集成/accept；失败原回执保留，最小复现交主控处理。

## 阅读包约束

原handoff-69b415958099失败日志保留。最小复现为python tools/check_handoff.py，
T129文本包220552字节超过原220000限制552字节；来源为本卡应用源码、模型和规格增长。
仅压缩允许的应用规格重复措辞，保全部契约字段与语义，原packet T129为219923/220000。
没有修改卡、门控或预算；只有文档改变，原build/dotnet经inspect仍current=true。
主控1006按main d831d551e77e006e3faebb4e8a4cc26aae9e59c7的historical-packet-governance
修复旧已接受卡的历史标记，原read/write/预算/套件/门控保持；此决定及当前卡只读消费。
主控1009复核去重全部语义后替代1006的无需旧handoff安排，仅放行本树有因handoff60复验。
原失败保持，只提交十五产物及原20字段回执；不改旧树治理、不重复数值。
77字节余量不是后继包策略，main历史标记规范保持。当前证据以真实成功及current为准，
最终仍由主控精确集成后在当前main运行同三套，全部成功且current才accept；没有追认失败。
