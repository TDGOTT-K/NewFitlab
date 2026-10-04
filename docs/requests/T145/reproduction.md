# T145 公开组合参考复现

基线 `9984266abb290f2b90f821f093ef2c2e443204fd`，任务工作树 T145-1，分支 codex/t145-1。
固定 SDK 10.0.401、原锁/源/audit/TLS；Probe 锁逐字节复制同项目图 T142 锁。
包缓存为本树 `.tools/nuget-packages`，HTTP 为共享 Git 的 `workboard-dependency-http`。
不改公共捕获/夹具、T142 参考及比较器、生产、Host、任务卡、门控或台账。

## 来源与有界补读

按任务 packet、LEDGER 数据/实例/参考边界与主控 ordinary-charge-host-reference 合同阅读。
下列六个文件只读冻结 raw 源；hash 也在 identity 机器记录中独立检查。

| 相对 NEngine.Core 路径 | 窗口 | SHA256 |
|---|---|---|
| Dogma/EveFitting.cs | 313–377、722–735 | e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16 |
| Data/EveModuleConfiguration.cs | 1–50 | 75de7f9e1e773c21f09df1ecdf1c5d63a38620b2ef99956009261b8f15c5790b |
| Dogma/EveHullInstallation.cs | 1–26 | 1dbbc117772e0b3f5a7230459a69906a471639c69470b78e31b6f057342c3592 |
| Data/EveWeaponBaseline.cs | 1–48 | daa9a74949be7f0088b04dbe24a15f0607d0598169bf87f3250c6292f68e8b83 |
| Data/Sde.cs | 263–299 | 50e8aa9574c85ddee9c1253af1407d63f71abeda8c80fe3279fcb951b3baccff |
| Attributes.cs | 1–12 | f47d44754454fa0a83c1f962dcc5c2a6601da4febf1f57eba286702fef4487f1 |

目的为核清逐模块结构检查、状态诊断累加、配对异常及后续槽占位之间的有限关系，
未展开特殊 adapter 正文。额外补读仅固定 ne.ps1、Integration csproj、T142 锁与
EveFitInstancePlan 的错误枚举定义；精确错误名为 State=4，不是另造 InvalidState 枚举。
最初 rg 定位只读取文件名/行号，源码 hash 不能代替实际公开入口实跑。

## 资产与命令

主控806完整无覆盖复制 raw/patched；本树原 raw530、patched542 check 成功后，数字前
首次 T127 Seal 封存1081文件。后续仅 Check，不重封存、重建或以补丁构建替代原 check。
从工作树根运行，dotnet 必须指向固定 SDK。每条失败即停，保留所有原日志与轮次。

```powershell
python tools/oracle_manifest.py check
pwsh -NoProfile -File tools/oracle-patch.ps1 -Action check -RequireOutputs
# 新工作树在数字前首次 Seal；已有 Seal 仅 Check。
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
dotnet build docs/requests/T145/Probe.csproj -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false
dotnet docs/requests/T145/bin/Release/net10.0/Probe.dll .tools/T145-probe/reproduction
python docs/requests/T145/check_capture.py .tools/T145-probe/reproduction --frozen
dotnet test tests/NEngine.Integration.Tests -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false `
  --filter 'FullyQualifiedName~ChargeHostReferenceTests' `
  --logger trx --results-directory .tools/T145-focused
python tools/check_trx.py .tools/T145-focused --filtered
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
```

完整 `board verify build → dotnet → handoff` 按主控唯一窗口执行，固定180/600/60秒。
生成回执与失败日志留原位，不提交源码。成功的定向检查不能代替全套。

## 原始观察与身份核查

首轮原始输出 `.tools/T145-probe/round1`，日志 `.tools/T145-probe-round1.log`；
构建日志 `.tools/T145-probe-build1.log`。Probe 拒绝覆盖目录，完整结果按控制 ID 存储。
`check_capture.py` 独立核原/派生31文件的长度/SHA/Git blob、全部 JSONL 未改行及改前后
记录、原/派生 manifest/subset/input、raw/loaded Core、源码身份；不计算任何游戏期望。
末两例进一步检查全部原文件和 manifest 逐字节一致、SourceManifest=null。

完整公开 Analysis、八异常四字段及 null、真实 T113/T114 结果都来自同次实际调用。
主控决定818确认此12组合可成立范围；expected.json、controls.json、identity.json 分别从
round1 actual/control/receipt.Identity 按控制 ID 机械复制，未删除字段或重算数值。
`check_capture.py --frozen` 核对完整结构相等；测试只读固定 JSON，不调用任何更新逻辑。
十例 T114 成功沿 EffectFixture；末两拒绝只按合同独立调用 InstanceFixture.Store 和
公开 Analyze，绝不使用或制造失败 Plan。固定输出不会反向修改原观察或参考行为。
测试调用不枚举全局 artifacts/T115 目录，避免并行测试创建独立 fixture 时互相干扰；
只有单独运行的 Probe 为留证复制本次实际创建的 store。

固定定向验证为 `.tools/T145-focused1.log` 和同名 TRX 目录，20/20、零失败/跳过：
12真实组合、1完整身份、1双胞胎/换序控制、6比较器破坏反例。反例覆盖删字段、加字段、
null改对象、来源数组换序、IEEE64翻转一位及删除原诊断，均要求比较明确失败。
