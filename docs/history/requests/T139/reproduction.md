# T139冻结参考复现合同

固定SDK为global.json的10.0.401，raw Core提交为
`d45e7547f6daba2a9d94707ac30d85b2e60b59c8`。
原manifest SHA256为`7dadca45d331a82fec6390dd93c9bdaed9fe55c72892129bf988de8a35ec9646`；
实际加载Core与raw DLL同为`6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f`。

| 冻结源码 | 窗口 | SHA256 |
|---|---|---|
| Dogma/EveFitting.cs | 172–178、236–258、313–356、719–735、814–865、1020–1033 | e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16 |
| Dogma/DogmaGraph.cs | 101–167、202 | 4e46675756f66e809feb691443eacdb69d9492d9fa32fc6154fa0c142bed07c9 |
| Fitting/Contracts.cs | 63–71 | 5e05863acdbef0ffbe30c4eadc479be5967e54ff820b864a6bbb768218ce50eb |

直接链为公开Analyze禁用缓存→AnalyzeCore按原输入建立modules→slotChecks→容量/尺寸→
硬点→group数量/online/active→资源及后续投影→完整Analysis；Compile另检完整覆盖、Errors与资源warning。
卡包外有界补读仅StaticDataFixture、T137的CalibrationCases/Capture/Tests、SdeStore公开身份窗口、
固定构建入口与上述冻结直接链。资产到位前读main封存源码的同一窗口，随后本树SHA确认相同。
公开Traces排序不代表执行事件；RuleReadOrder只表示这段源码的请求计划，不能据此断言完整首故障。

## 运行与资产

在工作树根目录，以已匹配global.json的dotnet执行；每次用新输出目录，禁止覆盖已有探针轮次。
NUGET_PACKAGES为本树.tools/nuget-packages，NUGET_HTTP_CACHE_PATH为共享Git目录的
workboard-dependency-http。依赖锁复用相同项目图的T137锁，原SDK/源/审计/分析器设置保留。

```powershell
python tools/oracle_manifest.py check
pwsh -NoProfile -File tools/oracle-patch.ps1 -Action check -RequireOutputs
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
dotnet build docs/requests/T139/Probe.csproj -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false
dotnet docs/requests/T139/bin/Release/net10.0/Probe.dll .tools/T139-probe/reproduction
dotnet test tests/NEngine.Integration.Tests -c Release -m:1 `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false `
  --filter 'FullyQualifiedName~GroupReferenceTests'
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
```

本树最初不存在oracle/raw及patched；主控消息704/705复制完整缺失封存资产，无覆盖。
原check及首次Seal在数值前完成，1081文件；之后仅Check，不重建、不重封存。
新工作树同样先报缺失、由主控复制完整资产，check后首次Seal，不能用build脚本代替check。

## 冻结产物

首轮`.tools/T139-probe/round1`为三个原样本/三rig实际公开资格探针，消息706报告原结果，
主控707核实范围。完整`.tools/T139-probe/round2`保16个Analyze及2个独立Compile：

- receipt.json保实际加载Core路径/哈希、探针程序集哈希、源码窗口、原manifest与31文件未变断言。
- 每例input.json保完整派生请求；control.json保完整原/新输入、SHA、每次修改的完整原/新记录、
  文件/行号、31文件清单及真实T113/T114准入身份；manifest.json保完整派生manifest。
- store/保独立EffectFixture真实创建的ZIP及SDE store；从本次新目录复制后才释放临时fixture，
  不读取私有属性、没有反射、没有调用私有构图。仅探针串行捕获时枚举新增store目录。
- full-analysis.json保完整Analysis及所有其他诊断；actual.json保共同投影及所有double的64位。
- 两份`group-*-compile.json`保独立公开Compile成功或完整异常Code/Message/Details。

源码提交的expected.json逐例取round2/actual.json及两个Compile结果，LF字节SHA256为
`9833c42ff69f0f3c1bfae568840ec86e62856b1f6d617530014d9941186d575e`。
controls.json取control.json，仅省略重复31文件清单（以完整manifest/subset SHA绑定），LF SHA256为
`1cbcf42ee90626c906ed7b27cad0714ccb5a04cd17ee7559b337506264edf3a9`。
测试只读期望；Probe不能更新期望。期望来自真实公开结果，不从新规则或手写公式生成。
不递归提交原31文件副本、派生store、完整大输出或verify证据。

18个定向断言包括16个Analyze全投影与2个独立Compile。完整Analysis仍在输出目录，
测试逐项保全部Errors/Warnings而非只筛硬点/group；原RIG_SIZE和gyro状态错误不能删除。
完整验收按主控预约窗口运行board verify build/dotnet/handoff，回执留evidence，不纳入提交。

## 环境失败最小复现

`python scripts/board.py verify build`的`evidence/build-0728bd4ad256`保原失败：11.718秒，
非超时、输入未变，Architecture.Tests/Kernel.Tests/Cli/Mcp四项目还原报NU1900，无法获取
api.nuget.org服务索引及漏洞审计数据。实际HTTP四文件时间02:02:32.901–33.716 UTC，
没有改缓存时间、关审计或放宽警告。消息711记录原复现，主控712/713用正常网络、固定SDK、
本树两缓存完成原生locked force restore，14个锁hash不变；旧缓存保main的
`.tools/T139-http-before-refresh`，新四文件时间02:43:29–30 UTC。
该环境修复允许恢复原验收，失败回执不能由后续成功追认。
原探针构建及18项定向断言没有失败或跳过。
