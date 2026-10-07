# T141限定来源与复现

基线01621e268489571ff5464e873ae1314c8c905506，固定SDK10.0.401及原锁文件。
生产与测试仅使用任务允许路径；不改T138数值测试/规格、T139冻结JSON、比较器或原31文件。
机器packet164587/180000字节，机器数据6226702字节无缺项。

主控决定764/768要求独立CreateWithGroups模式、原check后首次Seal、完整三套预约。
共享消息766/769记录真实工作树/分支/HEAD/common-dir/两缓存与读回确认。
主控无覆盖复制原封存资产；本树raw530、patched542检查通过，数字前首次Seal1081文件。
之后只Check，不build参考或重新封存。

## 来源

主要合同为T900/ordinary-group-qualification、T138数值规格、T139参考及卡内直接代码。
冻结窗口为oracle/raw/src/src/NEngine.Core/Dogma/EveFitting.cs 814–865，SHA256
`e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16`。
公开参考直接复用卡内GroupCapture.Observe与GroupCases，不手算期望、不改原比较器。

卡包外有界补读如下，只为实际测试夹具和固定运行入口，不引入新机制族：

| 文件 | 理由 | SHA256 |
|---|---|---|
| tests/NEngine.Integration.Tests/NativeFitting/Graph/NativeGraphFixture.cs | 既有定义派生和129链控制 | 750fab3f2f187a0950365c689b9b9b420ff56bff4b8f05ce1d7c15c09c939e18 |
| tests/NEngine.Integration.Tests/EveStaticData/StaticDataFixture.cs | 原31文件及派生manifest身份 | e06e61b5cbfd2058021b83e46aba622dff500db8cdda75e8b136047629e0d962 |
| tests/NEngine.Integration.Tests/NativeFitting/QualificationReference/CalibrationCapture.cs | 既有IEEE64位序列化 | 0bf0eede483736db9e47e9c4124cf7ed8615c87f8fdb4706044002f3b5cd535d |
| ne.ps1 | 固定SDK及锁定构建入口 | ce4981e4270e6f06fd7cdd36a50e41b785ad75ef852201a8a0180f8ad29c6fca |

## 复现入口

使用global.json匹配SDK；实际NUGET_PACKAGES为本树.tools/nuget-packages，
NUGET_HTTP_CACHE_PATH为共享Git目录workboard-dependency-http，保原源、锁、审计和警告。

```powershell
python tools/oracle_manifest.py check
pwsh -NoProfile -File tools/oracle-patch.ps1 -Action check -RequireOutputs
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
dotnet test tests/NEngine.Integration.Tests -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false `
  --filter 'FullyQualifiedName~GroupQualification' --logger trx `
  --results-directory .tools/T141-reproduction
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
```

新工作树无seal时须先原两check，再首次Seal一次；不能将上面的Check改成每次Seal。
测试每次局部参考写新GUID目录，完整Analysis/实际投影保留，不覆盖或回写冻结期望。
control.json保所有派生记录的原/新JSON、文件/行号、T113/T114身份、raw/加载DLL双hash，
manifest/input保可复现派生输入。测试直接对实际公开结果断言，不另生成手写期望。
完整board verify build180/dotnet480/handoff60只在主控唯一窗口授权后执行，证据留树不提交。

## 失败最小复现

`.tools/T141-focused2.log`及同名TRX目录保补充30控制的首次27通过/3失败：

- One_state_and_replay控制请求module.gun1/1544但未显式AllowDefault，真实用户准备拒绝，
  CompletedRootIndices只有[1]而非[1,2]。修正该新夹具请求为AllowDefault=true，原索引断言不改。
- Early_hardpoint_or_group_fault的978两模式控制仅改dogmaAttributes表，未改原attributes表
  同一记录，真实T113报RecordConflict，未到图读取。修正新派生夹具同时改两条语义相同记录；
  不删重复来源、不改准入器或原文件，保原故障早停断言。

对应主控问题778记录首次有因修复。原失败不能由后续通过追认，生产规则未因失败改动。
