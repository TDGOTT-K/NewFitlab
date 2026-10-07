# T142公开冻结参考复现

基线`1327146633582e7fff13634c878cbecd1186510c`，固定SDK10.0.401及原锁/源/审计。
只写ChargeReference、native-charge-reference规格及本目录，不改生产或任务台账。
原Core及源码身份固定在ChargeReference/identity.json；实际加载Core为
`6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f`。

## 最短直接来源

| 冻结源码 | 阅读窗口 | SHA256 |
|---|---|---|
| Dogma/EveFitting.cs | 172–178、236–264、313–377 | e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16 |
| Data/EveWeaponBaseline.cs | 13–48 | daa9a74949be7f0088b04dbe24a15f0607d0598169bf87f3250c6292f68e8b83 |
| Data/Sde.cs | 263–299 | 50e8aa9574c85ddee9c1253af1407d63f71abeda8c80fe3279fcb951b3baccff |
| Attributes.cs | 1–9 | f47d44754454fa0a83c1f962dcc5c2a6601da4febf1f57eba286702fef4487f1 |

最初仅有界读取main同一封存源，复制到位后核本树SHA相同；未读取新机制族正文。
公开Analyze/Compile、常规配对、ExplicitAttributes/Attribute及异常契约为直接依赖链。
EveWeaponBaseline初定位读取1–70，后续公式内容没有用于生成期望或实现配对规则。
卡包外仅补读现有GroupReference的捕获/控制/投影/测试、T139探针项目及锁、
StaticDataFixture与EveStaticDataModels，以及固定构建入口。未改这些文件。

## 资产和执行命令

初始本树没有oracle目录，问题724为真实缺资产记录。主控727/728在目标缺失核实后
复制完整raw/patched，无覆盖，并用本树两缓存完成原生locked force restore，原14锁未变。
原check及数值前首次T127 Seal通过：raw530/patched542，完整封存1081文件。
数值后仅Check，不重建、不重封存，不以补丁build代替check。

从工作树根目录执行，dotnet必须指向匹配global.json的SDK。
NUGET_PACKAGES为本树.tools/nuget-packages，NUGET_HTTP_CACHE_PATH为共享Git的
workboard-dependency-http。Probe锁复用同项目图T139锁，不修改现有锁。

```powershell
python tools/oracle_manifest.py check
pwsh -NoProfile -File tools/oracle-patch.ps1 -Action check -RequireOutputs
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
dotnet build docs/requests/T142/Probe.csproj -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false
dotnet docs/requests/T142/bin/Release/net10.0/Probe.dll .tools/T142-probe/reproduction all
dotnet docs/requests/T142/bin/Release/net10.0/Probe.dll .tools/T142-probe/reproduction-alternate alternate
dotnet test tests/NEngine.Integration.Tests -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false `
  --filter 'FullyQualifiedName~ChargeReferenceTests'
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
```

每条命令失败即停；每次Probe必须新输出目录，已有目录明确拒绝。
新工作树必须先报告缺资产、由主控复制，原check后首次Seal，不能跳过或数字后再封存。
完整build→dotnet→handoff由board verify留原始证据，按主控预约唯一窗口。

## 可审查原输出

- `.tools/T142-probe/round1`：四首轮实际公开入口。receipt保实际程序集/Core/源SHA；
  原两成功及交叉拒绝由主控735独立核实，完整input/control/manifest/store/full-analysis保留。
- `.tools/T142-probe/round2`：12控制中11实际Analyze、1真实T113拒绝及两个独立Compile。
  每个派生控制保完整原/新记录与请求、31文件清单与完整manifest、精确来源和准入结果。
  成功/异常都保完整公开输出；准入拒绝不调用旧引擎，也没有虚构full-analysis。
- `.tools/T142-probe/round3`：按决定736只增加已有605替代604正例，实际Analyze成功；
  不补缺610定义，不覆盖原轮次或原期望。冻结在独立alternate.json。

expected.json取round2实际输出，配对来源只投影Table/Id/Status与每份File/Line身份，
去除重复Raw/RawLine；这些原字段仍在round2完整actual.json。controls.json只去掉重复31文件
清单，其完整manifest/subset哈希仍保留。identity.json取receipt稳定身份。
alternate.json取round3的actual和control同投影。所有数值不重算，原数组次序与异常null不变。
不递归提交store、31原文件副本、大输出或verify生成证据；测试和Probe均不能更新期望。

EffectFixture按已封存派生数据创建独立ZIP/SdeStore；Probe只枚举本次新建store并复制到新目录，
之后才Dispose。没有私有字段反射或私有构图绕过。T113先真实Compile，T114只在Data成功后
真实Compile；失败保错误和null，不修改既有fixture断言制造Plan。

## 已保留故障的最小复现

首轮定向`.tools/T142-targeted.log`和`.tools/T142-targeted/*.trx`真实15失败/0通过/0跳过。
原因是本机Python的`Path.write_text(..., newline='\n')`不支持newline参数，手动期望导出中止；
同一PowerShell工具链没有立即退出，后续测试启动并全部因缺expected/controls/identity而失败。
修复只用`write_bytes(utf8)`从原round2输出写固定JSON，并让后续命令失败即停。
不修改数值、断言或容差；原失败不会被后续成功追认。该故障不涉及参考资产重建。

完整固定dotnet的原失败为`evidence/dotnet-48b00ef726e6`：323.606秒，非超时、输入未变，
1503执行/1502通过/1失败/0未执行。TRX分项目为Architecture10、Integration1368、Kernel125；
T142自身16项全部通过，但不抵消全套失败。唯一失败是原有
`ExplanationOwnershipTests.Non_ascii_space_paths_and_independent_outputs_keep_all_input_bytes_unchanged`
第23行`Directory.Move(files.DirectoryPath, relocated)`，IOException Access denied，路径为
`artifacts/T119/09839e72ccfc4178b4903866a80f8390`。原日志和TRX完整保留。
定位用原测试最小过滤器如下；未经主控定位/恢复决定不自重跑，不修改旧测试、ACL或门槛：

```powershell
dotnet test tests/NEngine.Integration.Tests -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false `
  --filter 'FullyQualifiedName~ExplanationOwnershipTests.Non_ascii_space_paths'
```

主控决定746要求本次全套正常结束后立即释放窗口、等待权限/占用定位，再决定恢复。
参考1081文件在失败后Check仍逐路径/长度/SHA未变。
决定749批准的唯一60秒有界诊断保存在`.tools/T142-move-diagnostic1`：实际同shell/两缓存/SDK，
以`--no-build --no-restore`精确过滤原方法，3.937秒退出0，1/1通过、0失败、0跳过。
未复现异常，因此没有新增HResult；父T119只读ACL未见Deny，不推断永久权限问题已修复。
原完整失败仍有效且保留，单例通过不能代替完整验收。
主控决定753只准一次新的原固定dotnet400完整复验，通过后才handoff；等T138释放及明确
开始授权，不重跑未变源码的build。若同Move再次失败，停止该路径，按独立工具问题调查。
这是有界复验授权，不表示已经找到根因、修改权限或证明永久修复。
