# T143 复现与直接来源

基线 cec9f5034ef8af5dca134125a593038d722ae721，分支 codex/t143-1；工作树
`D:/AI/Workspaces/NewFitlab/.worktrees/T143-1`。共享 Git 为 `D:/AI/Workspaces/NewFitlab/.git`。
包缓存为本树 `.tools/nuget-packages`，HTTP 为共享 Git 的 `workboard-dependency-http`。
采用固定 SDK10.0.401、原锁/源/审计；Probe 锁逐字节复用相同项目图的 T142 锁。

## 阅读边界

任务 packet 全部文本及机器包、LEDGER 的数据/实例/T142条目、START/沟通规范已读。
直接补读 ne.ps1、Directory.Build.props、Integration.csproj、T142 Probe及锁、
CalibrationCapture.Options 的 IEEE64 序列化入口、StaticDataFixture 全部构造/Seal/准入方法。
原因分别是固定SDK/构建入口、公开参考捕获、真实T113/T114及来源断言，不改这些文件。

原冻结最短链与 T142 identity.json 同 SHA：

| 文件（oracle/raw/src/src/NEngine.Core 下） | 窗口 | SHA256 |
|---|---|---|
| Dogma/EveFitting.cs | 313–377 | e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16 |
| Data/EveWeaponBaseline.cs | 1–48 | daa9a74949be7f0088b04dbe24a15f0607d0598169bf87f3250c6292f68e8b83 |
| Data/Sde.cs | 263–299 | 50e8aa9574c85ddee9c1253af1407d63f71abeda8c80fe3279fcb951b3baccff |
| Attributes.cs | 1–9 | f47d44754454fa0a83c1f962dcc5c2a6601da4febf1f57eba286702fef4487f1 |
| Dogma/EveDefenderStock.cs | Candidate13 | 80caa4560c3912630605343ce93c9ce5ec4dc55dae7702f3bb6b34b16bd8bb7d |
| Dogma/EveDisruption.cs | Recognized16 | 8f82d7ffcd9fe433603688a87a2ceb4a840defd824b27c3092d541119a5863f5 |
| Dogma/EveSensorBoost.cs | Recognized19 | 88e70119cbd35defaed9d7977a67aaf7693fbabfdc1ad88b71d83d9d40e5ba8f |
| Dogma/EveLocalSensorBoost.cs | Recognized16 | 4deb1c13736cd13cf2983c41fbf1ee4981960d921c0ee9a3721fba65c243cbb4 |
| Dogma/EveTrackingScripts.cs | Recognized6 | f03ea7425482d7edb2a7fad225d4421a9025de1496de10a0b3def1260532218c |
| Dogma/EveRemoteTracking.cs | EffectId9 | dccf1072112bd8015a07972a10f3e6eaf10d3aeed3f928e06602271f2ea2fc14 |
| Dogma/EveFlexScripts.cs | Group7 | b27be0d3717402258feda4757f766ce72dded1ef0640706411cff17057a481b9 |
| Dogma/EveAncillaryRepairs.cs | Recognized17/Group18 | 0910df2003f2a7948663955e1e863e53e0fe13147ba1f2483a9d67d47709f6f6 |

辅助文件只核匹配签名/SHA，没有展开新机制 helper 正文。

## 封存与公开期望

主控775确认缺失目标完整无覆盖复制；首次 T127 Seal 在原check及任何数字前，1081文件。
raw check 为530源，patched check为542源；随后仅 Check，不重建或重封存。
原 Core SHA 为 6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f。

`.tools/T143-probe/round1` 保十控制的完整 input/control/manifest/31派生原文件/actual/full-analysis，
receipt 核实际加载 Core 与原 Core 相同。Probe 仅调用真实公开 Analyze，不消费新消费者算期望。
`freeze.py` 从实测 actual/control 机械复制，只去控制中重复的完整31文件列表；原清单仍在产物。
测试从不更新期望。原 T142 四 JSON、原31文件、比较器及生产 Data/Instances 均未改。

从根目录，以匹配 global.json 的 dotnet 执行；每一步失败立即停止，新 probe 输出目录必须不存在：

```powershell
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
dotnet build docs/requests/T143/Probe.csproj -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false
dotnet docs/requests/T143/bin/Release/net10.0/Probe.dll .tools/T143-probe/reproduction
dotnet test tests/NEngine.Integration.Tests -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false `
  --filter 'FullyQualifiedName~NativeFitting.ChargeValidation'
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
```

`freeze.py <完成的probe目录> <不存在的目标文件>` 仅用于审查机械提取；拒绝覆盖冻结期望。
独立结构控制不冒充原31文件；其公开 Attribute/WeaponBaseline 结果在测试中先实际调用，再断言。
没有专属产品图、重准入捷径、私有反射或特殊helper替代实现。

## 保留的失败最小复现

`.tools/T143-focused1.log` 与同名 TRX 目录为23执行/21通过/2失败/0跳过。
最小过滤器为 ChargeValidationTests.Original_frozen_controls_and_real_admission_boundary，
caracal-original/caracal-cross 两项：新测试误写只读604，原冻结501实际显式604/605。
生产已正确读取两个字段；修复只将新断言变为604,605，原期望、生产和门槛未改。
`.tools/T143-focused2.log`/TRX 为修复后含结构控制的62/62，原失败不追认。
`.tools/T143-order.log`/TRX 为独立五字段逆序和默认组不替代的2/2追加检查。
源码轻量门控曾报告新测试长行，换行修复后通过，未启动数字测试。

完整 build180/dotnet480/handoff60 必须经主控唯一窗口授权，用 board verify 保存原始 evidence，
生成证据保留工作树，不提交源码。最终状态与精确回执由共享 handoff 记录；执行者不集成/accept。
