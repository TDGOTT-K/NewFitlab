# T150有界检查与复现

基线f29a84738ee72f5fa25412ff4d1ef1d176630810，工作树codex/t150-1，worker-T150/epoch1。
固定SDK10.0.401、原锁/源/audit，包缓存为本树.tools/nuget-packages，HTTP缓存为共享Git目录
workboard-dependency-http。执行只限任务卡四写域；证据、完整派生31文件与store仅留工作树。

## 直接来源

| 来源 | 窗口及理由 | SHA256 |
|---|---|---|
| 冻结Dogma/EveHullInstallation.cs | 1–27，Name/单位/OR/原序故障与诊断 | 1dbbc117772e0b3f5a7230459a69906a471639c69470b78e31b6f057342c3592 |
| 冻结Dogma/EveFitting.cs | 341、1033–1055，原模块索引及types合并 | e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16 |
| 冻结Data/Sde.cs | 283–284，缺typeDogma产生空显式值 | 50e8aa9574c85ddee9c1253af1407d63f71abeda8c80fe3279fcb951b3baccff |
| EveFitInstanceBuilder.cs | 现有全文件，实例序/来源/同值合并不覆盖 | b2f7d26a9688ed0bd286be6aca1350c3ddad040eef924d1cd5c803a43ee9f590 |
| EveFitInstancePlan.cs | 现有全文件，封闭计划与原Attributes契约 | 702404754252f2e1882c0ce751387922c970a54aa30a2b43a629b5789cb2b230 |
| EveStaticDataModels.cs | 补读现有全文件，完整Record/Source结构及准入保障 | 051f86a293eb17c8c0a44239e5c5ea1cbed37d593f00b04aca80585820aa3bc2 |
| EffectFixture.cs | 现有全文件，独立Store及T113/T114真实入口 | f5ccfaf3493f11829a6e01a4638f6d09a13a3a35577fb7d8cf781c3a36823db2 |
| CalibrationCapture.cs | 1–17，公开double的既有64位序列化Options | 0bf0eede483736db9e47e9c4124cf7ed8615c87f8fdb4706044002f3b5cd535d |
| T147/check_capture.py | 全文件，复用只读来源/SHA/位比较工具 | 2baa1b6644ad9945c14ce41199818ca5b85ab7dc6567f2130f3bb494fa2dc399 |
| ne.ps1 | 全文件，固定SDK/locked/audit的原执行入口 | ce4981e4270e6f06fd7cdd36a50e41b785ad75ef852201a8a0180f8ad29c6fca |

冻结来源最初在主线只读资产中读取；本树缺资产由主控935完整无覆盖复制，不build oracle。
必读包120848/170000字节，机器6225171字节无缺失；补读仅上述直接模型、ne.ps1、
CalibrationCapture.Options的序列化规则和T147原有check_capture审计结构，不引入新机制族。
LEDGER的ordinary_hull_reference、eve_static_data、native_instances能力界限保持。

## 执行入口

Probe.csproj沿已锁T142相同项目图，packages.lock.json逐字节复用，不改变版本或锁。
首次数字必须先原check与首次1081Seal；已Seal的工作树只Check，不重建或重新Seal。
所有Probe/定向/完整数字须先取得主控明确窗口。

```powershell
python tools/oracle_manifest.py check
pwsh -NoProfile -File tools/oracle-patch.ps1 -Action check -RequireOutputs
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Seal
# 用global.json指定SDK执行，首次新输出目录不得存在。
dotnet build docs/requests/T150/Probe.csproj -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false
dotnet docs/requests/T150/bin/Release/net10.0/Probe.dll .tools/T150-probe/round1
python docs/requests/T150/check_capture.py .tools/T150-probe/round1
# 首次Probe报主控确认后，才允许机械CreateNew冻结完整原字节。
pwsh -NoProfile -File docs/requests/T150/Freeze.ps1 -Capture .tools/T150-probe/round1
python docs/requests/T150/check_capture.py .tools/T150-probe/round1 --frozen
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
python scripts/board.py verify build
python scripts/board.py verify dotnet
python scripts/board.py verify handoff
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
```

新Probe保完整Analysis/四字段异常，不计算期望；control保原新输入/每条改动行及完整manifest。
所有重复同一原记录一并改，删除typeDogma520保原行与AlteredRecord=null。
sources保原模块全部属性、定义161及船的完整来源，公开double用既有IEEE64十六进制编码。
check_capture只读核31原/派生文件长度/SHA/blob/subset、来源各字段及原新行，允许的三种
局部改动之外保持原字节；--frozen还核冻结目标与原actual逐字节一致。
三完整返回仅机械复制到新测试目录，不提交重复源文件/store，不裁其他并存诊断。
测试另核十八参考投影、对象Same/来源/规则原序/Dependencies/charge索引/早停前缀/返回封闭性，
保旧完整参考Analysis与两独立Compile测试和五Pending。

## 原始映射捕获

原捕获为.tools/T150-probe/round1，首次Probe前Seal1081、之后Check不变。
首构建的NU1900原日志及复现独立保留；主控947原生恢复后build2为30.42秒，零警告错误。
三个输入T113/T114均成功，check_capture原始检查通过，不从准入成功推断完整公开资格。

| 控制 | 完整公开返回 | actual.json字节数/SHA256 |
|---|---|---|
| mapped-match | 完整Analysis，Errors为空 | 189182 / 6b275b44784ca849c14243873eae6065088b51c6444d94374a6278d881fa63c3 |
| mapped-mismatch | 完整Analysis，HULL_RESTRICTION | 190231 / 6d1c025b4421639c2a00e616e99c412e78a2453a13b435532f1f18cad88cdaa9 |
| mapped-no-dogma | Analysis=null，SDE_RECORD_MISSING | 489 / a1e7f446552ec33e0cbd2f053e839ca689d40032d1a5355a4dc8d8e0b317a631 |

第三项Message=typeDogma:520；Details的ResourceId=typeDogma、Dependencies=[typeDogma/520]，
其余Details字段与Issues=null。完整对象保持，不把该异常改名为HULL_RESTRICTION_SOURCE。
公开返回先被异族来源故障遮挡，不能用它证明完整舰体拒绝或完整首故障等价。

机械冻结来源仅为此round1，主控953及ordinary-hull-mapping-freeze决定确认三个完整原对象。
新测试目录三个JSON保持上述字节数/SHA，CreateNew拒覆盖，check_capture --frozen逐字节通过。
第三公开异常完整回归；独立冷检查的Hull拒绝投影只对同值mapped-mismatch完整Hull诊断，
各计划各自的真实来源/对象Same/原序另核，不要求跨计划文件SHA相等。
