# T157 正式来源复现

新Probe与integration直接项目引用，锁经主控1075审定，固定SDK10.0.401、原锁与审计保持。
两缓存是本树.tools/nuget-packages与.tools/nuget-http，不切全局缓存或改时间。

```powershell
python scripts/board.py prepare --project docs/requests/T157/Probe.csproj
python scripts/board.py probe --timeout 120 -- dotnet build docs/requests/T157/Probe.csproj --no-restore -c Release '-m:1' '-p:UseSharedCompilation=false'
python scripts/board.py probe --timeout 120 -- dotnet docs/requests/T157/bin/Release/net10.0/Probe.dll .tools/T157-capture/round1
```

原launch/preflight/result.json是数值前1081参考身份基线，SHA256为
8a9c8757453248b4f2dd7794fd849504a3ba6a0d32f677428d3cb2abf2600c3f。
本卡check_references.py只读校验原完整路径/SHA集合及1081数量，不保存新基线。
按主控1081决定，全量匹配后建立本树首次ReferenceSeal receipt，立即原Check；
数值之后继续原Check，不修改任何参考、原request/preflight或已有receipt。

正式输出目录只允许新建.tools/T157-capture/下的目录，拒绝覆盖。original-files含原31字节，
source-manifest为原native-graphs.json字节，original-manifest与两原input字节保持。
每例files/manifest、admission/fixture-plan、store及store-identity都来自同一实际Fixture；
observed保存完整双入口结果/来源，identity保存可跨树验证的参考、工具源码和锁身份，
runtime及runtime-identity保存实际执行的Capture/Probe/Core程序集/PDB及源副本。
原运行目录已存在时上述捕获命令必须拒绝覆盖；首次失败保留在round1，数值读取修复的完整结果
保留在round2。来源序破坏反例使用两条不同Line的来源控制，因为固定五例相关原记录各只有一个
来源；完整当前测试源码身份绑定的正式输出为round3，不改任何生产入口或期望字段。

首失败最小复现均原位保留：

- artifacts/probes/6c49d2c05f564bea90daf6c0390d124c/result.json：未加引号的PowerShell
  `-m:1`与`-p:UseSharedCompilation=false`被拆argv，MSB1031，0.344秒；加单引号后编译通过。
- artifacts/probes/7b6ad836f8614c5fa6413d06c8aa26e2/result.json：原ReferenceSeal Check
  找不到本树.tools/T127-reference-seal.json，1.171秒；主控1081给出首次receipt接法。
- artifacts/probes/f5a96657e45b4c55a7499e302bf56075/result.json：正式round1捕获的原292
  为JSON `5.0`，Controls尝试GetValue<int>真实抛InvalidOperationException，原日志包含位置42；
  两正例完整捕获已落盘，第三例未完成。回执记录120秒timed_out，原输出保留不冻结。
  修复只将原value断言改为GetValue<double>后逐64位核对5/417/140，不改Raw或RawLine字节。
- evidence/handoff-7cbe4c0723ee/result.json：固定handoff 60秒真实超时，日志为空，
  duration68.134含工具开销，inputs_unchanged=true。最小复现board verify handoff。
  本树旧accepted仍先计算所有历史task input_stamp再核proofs_current；主控当前main的
  T900/handoff-stale-proof-work.md记录同类T156故障的公共工具修正，本执行卡不改工具或预算。
  主控1091确认旧树原失败保留、不对不变旧工具重复handoff；获批冻结后继续原build/dotnet，
  本卡产物供主控单包审查，必须主线当前完整三套通过后才能accept。

两失败没有降低数值、来源、警告、审计或门槛；旧树receipt、600身份和原资产不改。
正式捕获必须由主控核完整来源/字段/位后决定；freeze只复制指定五observed及identity原字节。
生成store、31副本、程序集/PDB及开发/验收证据保留工作树，不入源码提交。

固定正式材料目录：.tools/T157-capture/round3。完整Capture实际回执为
artifacts/probes/d3663a788f4b4e239dd928d5826989e3/result.json，26.969秒、exit0、不超时。
原字节/完整字段/来源机器审计为artifacts/probes/111617cbc22546bfb49e05ee488f3f82/result.json；
数值后原1081 Check为artifacts/probes/0b6dad3af7c246f1b2193f10bbb18a96/result.json。
原预检全集比对f8c97adf8c92420cbbaaa5f10760b394、首次Seal6352ae769fab4e67a2c03c44ace7719e、
立即Check d2a5e050fd5a42dd9594db2c6b322666的回执同在artifacts/probes/。
五份observed与round2逐字节相同；identity绑定当前完整工具与测试源码，不借预探针身份。
冻结授权为共享消息1093，六精确SHA另见主控ordinary-final-weapon-reference-review。
机械冻结脚本只复制该决定指定round3原字节，.tools/T157-freeze-receipt.json保原批准及每文件
源/目标/长度/SHA。测试不调用freeze，不更新任何期望，旧捕获及失败继续原位保留。
本卡目录.gitattributes沿旧参考使用*.json -text，避免Git公共LF规则转换获批CRLF字节。
六文件另核Git index blob=冻结工作文件=批准原路径字节，长度/SHA完全相同。
