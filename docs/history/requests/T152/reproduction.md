# T152公开舰体组合参考复现

基线9f23b19b1e93d8506cba34289472d39302f6b6d9，branch=codex/t152-1。
主控976实核wrapper17848→codex27688为gpt-6.1-sol/high、epoch1；974/975共享消息往返已读回。
只写HullHostReference新目录、专属规格与本requests，不写生产/API/Host/旧参考/公共夹具/台账。
原数据与目标九变化以ordinary-hull-host-reference为准；没有新Compile或Graph入口。

## 有界补读及来源

卡内直接来源逐字读取；普通补读只用于现有捕获/严格断言/固定SDK/数据元信息。
补读：ChargeCases（原Rifter字节入口）、SkillCapture/SkillJson（原序列化器/比较器）、
SkillHostReferenceTests/SkillHostComparatorTests（完整比较与Xunit异常断言）、
T149 Program/freeze/原锁、Integration.Tests.csproj、ne.ps1、global.json、check_source.py，
EveStaticDataModels（完整记录/原始位/来源status的类型）。未新增机制族或adapter。

| 冻结直接源 | 窗口 | SHA256 |
|---|---|---|
| Dogma/EveHullInstallation.cs | 1–27 | 1dbbc117772e0b3f5a7230459a69906a471639c69470b78e31b6f057342c3592 |
| Dogma/EveFitting.cs | 172–178、313–377、430–455、722–735、1033–1055 | e2e514aa649c1547957e8ea673a9acf9b27713d79acf77245732bae566a06ed16 |
| Fitting/Contracts.cs | 63–72 | 5e05863acdbef0ffbe30c4eadc479be5967e54ff820b864a6bbb768218ce50eb |
| Attributes.cs | 1–12 | f47d44754454fa0a83c1f962dcc5c2a6601da4febf1f57eba286702fef4487f1 |

SHA沿已接受T147/T149直接身份独核；源码窗口解释通路，不能替代公开实测或动态执行trace。
完整原31文件/manifest/input仅只读，派生provenance及独立store manifest分别封存。
两个结构候选的StoreCarrier是同一派生files的合法原Rifter，目标Sources=null；载体不Analyze。
捕获sources-full/Store/31副本均只留.tools，不提交巨大重复原记录。

## 固定环境及命令

包缓存为本树.tools/nuget-packages；HTTP缓存为共享.git/workboard-dependency-http。
固定10.0.401、原源/锁/audit/TLS保持，Probe原锁逐字节机械复用相同项目图的T149锁。
主控981已对两实际缓存原生全solution十四项目locked force/no-cache还原，24tracked锁不变，
旧HTTP副本实际在主工作区`D:/AI/Workspaces/NewFitlab/.tools/T152-http-before-native-restore`，
本树没有同名副本；共享四HTTP文件实测时间11:33:02/03Z并未伪称刷新。
首次数字前raw530/patched542原check通过、首次1081Seal已完成；以后只Check，不重建资产。
所有数字命令必须主控明确错峰窗口，首轮完整返回确认前不得冻结。每轮新目录拒覆盖。
主控988按Probe原锁原生还原成功，锁SHA保持8d27049ebb65f0d8578946da57f71bd79a8431bf5d2f7837ad93ca9699ac9769，
原四HTTP真实刷新12:10:43/44Z；原生还原日志及HTTP旧副本留主工作区.tools，未手写响应或时间。
首轮捕获`.tools/T152-probe/round1`实际九完整返回，Probe build1为28.46秒、零警告错误，
独立check_capture核79,620引用/全部原新行/31文件/provenance/载体/store inventory通过。
日志为.tools/T152-probe-build1.log、T152-probe-round1.log、T152-capture-check1.log；后1081Check不变。
首次实测完整返回见本规格，已用共享消息991报主控；原始输出不覆盖。

```powershell
python tools/oracle_manifest.py check
pwsh -NoProfile -File tools/oracle-patch.ps1 -Action check -RequireOutputs
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
& 'D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet/dotnet.exe' `
  build docs/requests/T152/Probe.csproj -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false
& 'D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet/dotnet.exe' `
  docs/requests/T152/bin/Release/net10.0/Probe.dll .tools/T152-probe/round1
python docs/requests/T152/check_capture.py .tools/T152-probe/round1
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
```

首捕获获主控确认后才`freeze.py <capture> --approval <序号>`机械复制整对象原字节。
冻结前后用check_capture --frozen独核；测试不调用freeze或更新任何期望。
批准序号997：主控及独立6.1Sol核九完整返回、79,620引用、九ZIP/41,904行合并来源全部通过。
九observed及identity仅CreateNew冻结，十文件与首捕获字节/长度/SHA相同，
回执.tools/T152-freeze-receipt.json原位保留，不入源码提交。
定向含HullHostReference、完整原HullReference十八Analyze/两Compile、ChargeHostReference、
SkillHostReference全部真实断言，再按固定verify build180/dotnet600/handoff60。
主控1002窗口内focused1实际106/106、零失败/零跳过，原check_trx --filtered通过；
独立TRX核四族分别28/28、28/28、20/20、30/30，日志.tools/T152-focused1.log及TRX原位保留。
窗口内唯一--frozen checker再次核79,620引用与十原字节通过，前/后1081Check保持。

```powershell
python docs/requests/T152/freeze.py .tools/T152-probe/round1 --approval 997
python docs/requests/T152/check_capture.py .tools/T152-probe/round1 --frozen
& 'D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet/dotnet.exe' `
  test tests/NEngine.Integration.Tests -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false `
  --filter 'FullyQualifiedName~NativeFitting.HullHostReference|FullyQualifiedName~NativeFitting.HullReference|FullyQualifiedName~NativeFitting.ChargeHostReference|FullyQualifiedName~NativeFitting.SkillHostReference' `
  --logger trx --results-directory .tools/T152-focused1
python tools/check_trx.py .tools/T152-focused1 --filtered
python scripts/board.py verify build
python scripts/board.py verify dotnet
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
python scripts/board.py verify handoff
```

每份原回执/失败/捕获/Seal留树，生成证据不提交，scope有效性由主控判断。
提交与当前工程验收不等于主线集成/accept或产品资格，五Pending与产品门控保持。
