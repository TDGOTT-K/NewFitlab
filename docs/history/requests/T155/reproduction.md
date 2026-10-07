# T155参考捕获与有界复现

固定SDK10.0.401；本树`.tools/nuget-packages`与`.tools/nuget-http`保持原锁/audit。
Probe锁逐字节复用T149相同ProjectReference/依赖图的锁，不生成替代依赖版本。
原raw/patched封存资产只读，数字前1081Seal、后Check，不覆盖或重建。

## 直接有界来源

| 冻结源码 | 窗口 | 用途 |
|---|---|---|
| Data/EveWeaponBaseline.cs | 1–81 | 独立原始来源参考全部返回/读取顺序 |
| Data/Sde.cs | 1–125、263–299 | 原ZIP导入LF/索引及显式属性读取和SdeValue来源 |
| Dogma/EveFitting.cs | 172–178、236–264、313–377、866–876 | 禁缓存公开入口、配对前置/最终投影区分 |
| Attributes.cs | 1–12 | EngineException四字段与数值类型 |
| Fitting/Contracts.cs | 63–72 | FitIssue及资源返回字段 |
| Serialization.cs | 1–34 | 原Wire.Parse/Clone/序列化契约 |

另补读EveStaticDataModels与集成csproj、T149 Program/freeze/锁、已有HullJson比较器。
用于完整公开来源类型、原SDK/程序集接法和机械冻结；不扩机制族。全部直接源码SHA见identity。
机器输入是packet原31文件和两原请求；未读取或移植旧预探针程序集/默认decimal期望。

## 固定入口

```powershell
python scripts/board.py prepare --project docs/requests/T155/Probe.csproj
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Seal
python scripts/board.py probe --timeout 120 -- dotnet build docs/requests/T155/Probe.csproj `
  --no-restore -c Release '-m:1' '-p:RestoreLockedMode=true' '-p:UseSharedCompilation=false'
python scripts/board.py probe --timeout 120 -- dotnet `
  docs/requests/T155/bin/Release/net10.0/Probe.dll .tools/T155-capture/round1
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
```

已Seal的本树只Check；捕获目标存在就拒绝。正式完整返回/来源先报主控，获得该目录
明确核验批准后才执行`python docs/requests/T155/freeze.py .tools/T155-capture/round1 --approval 消息序号`。
freeze只复制完整observed与identity原字节；`.tools/T155-freeze-receipt.json`绑定批准与文件SHA。
所有捕获文件、31副本、store/ZIP及生成evidence留本树，不纳入源码提交。

```powershell
python scripts/board.py probe --timeout 120 --trx -- dotnet test `
  tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj --no-restore -c Release `
  --filter FullyQualifiedName~NativeFitting.WeaponSourceReference --logger trx `
  --results-directory '{out}' '-p:UseSharedCompilation=false'
python scripts/board.py verify build
python scripts/board.py verify dotnet
python scripts/board.py verify handoff
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
```

三个完整套件采用原180/600/60秒自动排队门槛；零警告/失败/跳过，实际TRX断言必须执行。
执行者不改scope门控、卡或台账，不自行集成/accept；完整产品资格保持。

## 首失败最小复现

`artifacts/probes/052667e143fd47d78b1f5ce5bef819c1`保原result与output.log。
未引用的PowerShell原`-m:1`及`-p:...`被拆为`-m:`/`1`与`-p:`/值，MSB1031，
0.265秒exit1，尚未进入编译。最小复现是上面build命令去掉三个参数引号。
修正仅为引用argv；不改SDK/锁/audit/源码语义，修正编译f34d回执真实通过。

正式Capture首轮`.tools/T155-capture/round1`与
`artifacts/probes/fe277315223c4db8aea2e8ab408d3126/output.log`原样保留。
最小复现是该Probe.dll运行命令；旧WeaponStore.Save第57行错误要求ZIP的CRLF与
导入表LF逐字节相同。冻结SdeCompiler.Import第92行明确写`line + "\n"`，记录原内容不变。
修复分别核ZIP平台换行与导入表显式LF的完整字节，不移除记录/数值/来源/顺序断言。

原失败后进程未正常退出；旧board在120秒后清理连续两次wait30超时。
625字节result.json实际保存passed=false及实际清理错误，没有成功execution，不能追认为通过。
output.log、原Data/Plan/31文件/store及共同Git资源回执留存。
原Capture child16704以StartTime=2026-10-05 02:35:02及固定dotnet完整路径核同代，
使用原Process对象终止且WaitForExit返回true；未触碰其他任务或未知代次PID/资源回执。

主控决定1051核实原树probe/dotnet/testhost已停止，要求本树源码稳定并由真实主控shell
使用已验T154整树控制与原ValidationSlot执行有限`.tools/T155-capture/round2`。
后续数字检查按该决定处理，不再自行启动本树旧processes。完整核验批准前不冻结。

## 正式冻结与原捕获身份

正式八项捕获位于`.tools/T155-capture/round2`；主控新整树控制的真实开发回执为
`artifacts/probes/11f7681e75784cf0b14e048e87941427/result.json`，33.484秒exit0、未超时。
实际工具定位另保`.tools/T155-capture/round2/coordinator-tools.json`；它不改原launch身份。
主控1058独立核完整80/16或4字段、原64位/null、完整Data/Plan及4729来源、12ZIP/LF与1081，
明确批准八observed及identity原字节机械复制。冻结回执为`.tools/T155-freeze-receipt.json`，
九文件长度/SHA和实际源/目标逐字节一致；测试不能生成或更新它们。

原identity SHA为`cae269cd07e7b20875780f4ff1b6ef166ee47a7b877f7b12b7b8d81e11a39d49`，
原receipt SHA为`0a652673f2ef95ad9ca3d281fcc6f1e6a5cd236dafe9b94a7892084943146855`。
原Probe所加载集成程序集SHA为`8bbcecc38ca96c79396feb5ab8d170685956f56a75090f4144e86c4c02e0b7f0`，
其DLL/PDB与原捕获保留，不再构建Probe。1058另批准控制测试唯一整数GetValue行修正，
只由集成项目重新编译测试；原捕获器、原九文件与其余断言不改。

按1058，轻量25断言由主控使用main整树控制在本树执行；不再重跑旧600完整套件。
主控按当前900规范负责稳定候选完整验收；原600 request/失败与原门槛身份保留，不追认。
执行者提交候选不表示完整验收/current/accept或产品、生产消费者完成。
