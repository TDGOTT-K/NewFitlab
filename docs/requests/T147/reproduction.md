# T147公开舰体安装限制参考复现

基线719dff3dffefce5b4d23d454abced542ac46b0ab，固定SDK10.0.401及原锁/源/审计。
只写HullReference、native-hull-reference规格及本目录，不改任务卡/台账/门控。
执行身份worker-T147/epoch3，原输入和31文件只读；完整输出保留.tools/T147-probe/round1。

## 直接来源与阅读窗口

| 冻结源码 | 窗口 | SHA256 |
|---|---|---|
| Dogma/EveHullInstallation.cs | 1–27全文：识别、验证、OR与Details来源 | 1dbbc117772e0b3f5a7230459a69906a471639c69470b78e31b6f057342c3592 |
| Dogma/EveFitting.cs | 172–178、236–264、313–377、1033–1055：公开入口及显式来源 | e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16 |
| Fitting/Contracts.cs | 63–71：FitIssue和ResourceUsage公开字段 | 5e05863acdbef0ffbe30c4eadc479be5967e54ff820b864a6bbb768218ce50eb |
| Attributes.cs | 1–35定位，使用1–9异常四字段/DiagnosticContext | f47d44754454fa0a83c1f962dcc5c2a6601da4febf1f57eba286702fef4487f1 |

任务包外有界补读既有ChargeReferenceTests/ChargeProjection比较与来源表示、
EveStaticDataModels及实例Plan公开成员、ne.ps1和.gitattributes。异常定义定位时一次过宽rg
产生被截断输出，没有用于新机制实现或期望；随后收窄到Attributes.cs，不消费新adapter正文。
已核LEDGER的eve_static_data/native_instances/ordinary_charge_reference能力边界。

## 资产和命令

主控834在核本树缺失后完整无覆盖复制raw/patched。原check真实通过raw530/patched542；
首次数字前Seal1081成功，之后只Check，未重建或补封存。启动消息833与读回835完成共享往返。
raw与loaded Core均为6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f。

round1是主控848批准的完整机械冻结来源。原check核raw530/patched542，1081 Check不变；
独立check_capture --frozen核原捕获及四份固定JSON。复现只消费原捕获，不重跑已核Probe。

NUGET_PACKAGES为本树.tools/nuget-packages；NUGET_HTTP_CACHE_PATH为共同Git目录
workboard-dependency-http。Probe锁直接复用T142相同项目图锁，未改原锁或源。
使用global.json指定的dotnet；本机入口为ne.ps1已指定的旧仓库已验证SDK。
以下每步失败即停，Probe必须使用新目录。新树资产必须先经主控核缺失并无覆盖复制。

```powershell
python tools/oracle_manifest.py check
pwsh -NoProfile -File tools/oracle-patch.ps1 -Action check -RequireOutputs
# 仅新工作树首次、所有数值之前运行Seal；已有封存只能Check。
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
dotnet build docs/requests/T147/Probe.csproj -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false
dotnet docs/requests/T147/bin/Release/net10.0/Probe.dll .tools/T147-probe/reproduction
python docs/requests/T147/check_capture.py .tools/T147-probe/reproduction --frozen
dotnet test tests/NEngine.Integration.Tests -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false `
  --filter 'FullyQualifiedName~HullReferenceTests'
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
```

完整build180/dotnet600/handoff60只能在主控明确预约的唯一窗口用board verify串行运行。
轻量Probe与比较器不代替全套验收，失败/旧轮次留存，生成证据不提交。

## 捕获和机械比较

Freeze.ps1仅以CreateNew将已批准round1原JSON字节包入控制键，identity逐字节复制，
不重新序列化或计算输出，不覆盖既有期望。它是手动机械冻结工具，测试和Probe不调用。

```powershell
pwsh -NoProfile -File docs/requests/T147/Freeze.ps1 -Capture .tools/T147-probe/round1
```

round1是18个不同Analyze控制及两个独立Compile原输出。每项先T113/再T114，两者实际均成功；
若未来准入拒绝，Probe保真实错误与PublicAnalyzeExecuted=false，不强迫EffectFixture成功。
fixture仅在真实Plan后创建独立store，不用反射、不绕过数据/实例入口。

control.json保原/派生输入、完整manifest文件身份、changes原新记录及行号；
files目录保完整31派生字节，store保独立导入资产。actual.json保完整Analysis或异常四字段，
公开double经既有CalibrationCapture.Options转为十六进制IEEE64位。
sources.json保完整Name/Unit、模块显式值/Origin与船type/group来源，独立核原始数值位。

check_capture.py只读核原与派生31文件长度/SHA/Git blob、subset和三类manifest身份、
原/派生输入、每个变动行及其余JSONL不变、每份来源的原行/文件身份、显式值位与Origin。
--frozen按控制键逐字段比较完整输出、完整控制及来源，不改期望、不计算游戏结果。
来源核验每控制缓存31文件的身份与行，避免同一文件反复读取/hash；全部断言保持。
测试覆盖18个完整Analyze、两个独立Compile、原身份核查和七个严格比较器反例。
反例必须触发Xunit断言失败，不能由任意运行时异常代替。
