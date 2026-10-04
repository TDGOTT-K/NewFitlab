# T149公开组合参考复现

基线4bb9434f09ad05db7ab950d1658f1b3789b8d958；实际执行者launch回执为gpt-6.1-sol/high、epoch1。
源码写域仅独立SkillHostReference目录、本规格和requests/T149；不修改生产、旧期望或任务台账。
固定SDK10.0.401、原锁/源/audit；实际包缓存为本树.tools/nuget-packages，HTTP原生缓存为
共享Git目录workboard-dependency-http。Probe锁逐字节复用相同依赖图的T148锁。

## 直接有界阅读

| 冻结源 | 窗口 | 理由 |
|---|---|---|
| Dogma/EveFitting.cs | 172–178、236–257、313–377、430–455、654–661、722–735、1033–1055 | 公开入口、原诊断/配对/状态/安装及25718分支 |
| Dogma/EveRequiredSkills.cs | 1–17 | 必需技能六对原顺序 |
| Dogma/EveSourceTemplates.cs | 1–16 | 原技能280模板与来源 |
| Fitting/Contracts.cs | 63–72 | 完整issue契约 |
| Attributes.cs | 1–12 | 异常及Details字段 |
| Data/EveModuleConfiguration.cs | 1–50 | 声明状态发现来源 |
| Dogma/EveHullInstallation.cs | 1–26 | 安装来源检查入口 |
| Data/EveWeaponBaseline.cs | 1–48 | default/pair公开拒绝 |
| Data/Sde.cs | 263–299 | 独立store读取及值来源 |
| Dogma/DogmaDeclarativeModifiers.cs | 1–16 | operation整数范围原拒绝 |

完整SHA固定在identity.json。EveWeaponBaseline还读取49–81的完整返回路径，确认原始来源投影边界。
卡包外仅补读EveStaticDataModels、ne.ps1、项目设置及旧比较器测试，
用于来源类型、固定SDK/锁入口和断言异常方式，不扩机制族。
机器包packet的31文件和原请求齐备；raw/patched由主控914完整无覆盖复制，未重建封存。

首轮原始捕获位于`.tools/T149-probe/round1`，含十份完整observed、input、准入manifest/31副本、
成功计划sources-full、独立store/store-manifest、原请求/manifest/31副本及identity/receipt。
主控923放行首轮，raw530/patched542校验通过，数字前1081Seal及数字后Check保持。
首个Probe编译CS0136命名冲突日志`.tools/T149-probe-build1.log`保留，最小复现为下述build命令；
主控925有因修复仅改reader局部变量名，`.tools/T149-probe-build2.log`零警告错误通过。
未降低断言、修改门槛或重写Seal，首轮实际十项返回见本规格及原始捕获。

## 固定命令

每条数字命令必须有主控明确错峰窗口；失败保留目录和日志，不覆盖、不降低门槛。
首次Seal必须先于数字，已Seal的本树仅Check。所有dotnet使用固定10.0.401的完整可执行路径。

```powershell
python tools/oracle_manifest.py check
pwsh -NoProfile -File tools/oracle-patch.ps1 -Action check -RequireOutputs
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Seal
dotnet build docs/requests/T149/Probe.csproj -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false
dotnet docs/requests/T149/bin/Release/net10.0/Probe.dll .tools/T149-probe/new-round
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
```

首轮完整observed对象/来源先报主控，获批后freeze.py只复制完整原字节至冻结JSON；
identity也逐字节复制，不从技能投影生成旧数值或完整期望。已有目标/冻结回执拒绝覆盖。
主控消息934独立核验首轮完整返回与来源后批准十observed及identity整对象原字节机械冻结，
并放行30个新增真实断言及唯一完整180/600/60窗口。冻结回执为`.tools/T149-freeze-receipt.json`，
逐份记录原捕获/冻结目标的长度与SHA256，来源/目标独立核相等；测试不调用冻结脚本。
捕获、store、31副本、sources-full及冻结回执保留工作树.tools，不纳入源码提交。

```powershell
python docs/requests/T149/freeze.py .tools/T149-probe/round1 --approval 934
dotnet test tests/NEngine.Integration.Tests -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false `
  --filter 'FullyQualifiedName~NativeFitting.SkillHostReference' `
  --logger trx --results-directory .tools/T149-focused1
python tools/check_trx.py .tools/T149-focused1 --filtered
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
```

定向比较与破坏反例通过后，唯一完整180/600/60窗口执行
`python scripts/board.py verify build`、`verify dotnet`、`verify handoff`。
数字后ReferenceSeal Check保持，evidence由board生成并留树，不纳入源码提交。
执行者提交不等于主控集成/accept，也不解除五Pending或产品门控。
