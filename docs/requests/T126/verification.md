# T126 有界验收契约与故障复现

公开计划调查入口为 `SignatureInventory.csproj`，只引用本工作树当前 Admission 项目。
固定 SDK 10.0.401、RestoreLockedMode=true、UseSharedCompilation=false；不关闭 audit。

最小复现：

```powershell
& 'D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet/dotnet.exe' run `
  --project docs/requests/T126/SignatureInventory.csproj -c Release `
  -p:RestoreLockedMode=true -p:UseSharedCompilation=false -- (Get-Location).Path
```

实际退出1，约8.7秒，未进入源编译。Admission、Kernel、Rules.Eve、Dogma、Analyzers及调查项目
各报告 NU1900（警告视为错误）：获取包漏洞数据时出错，无法加载源
`https://api.nuget.org/v3/index.json` 的服务索引。实际缓存为本树 `.tools/nuget-packages`
及共享 Git `workboard-dependency-http`，后者 service/vuln UTC 为2026-10-03 18:12:43/44。
这不是语义测试失败；未修改源/锁/audit/TLS/警告，主控决定474刷新原生缓存。
实测新service/vuln UTC为19:14:02/03，随后真实还原通过。
调查源首次编译报 CS0103/CS1061/CS0246，原因是独立项目没有隐式using；
已在本人调查源增加 System/Collections.Generic/IO/Linq 显式using，未修改共享props。

有源成功范围只以五个固定 Rifter 请求的完整冻结图及 coverage/semantic 和80有序根结果为准。
Caracal 原请求必须在原序首个 missile 技能空 adapter 处拒绝，不发布部分 ApplicationPlan。
控制夹具最多24个，来自真实签名变异，经31文件公开双准入。
完整 raw→patched 参考先生成封存，数字后只核身份；固定build180/dotnet180/handoff60不变。
原失败保留，最多两轮有因修复。不宣称完整配装、运行资格、跨平台或产品可用。

## 固定失败最小复现

`python scripts/board.py verify build` 的 `build-a3598bd961fa` 通过，33.863秒，零警告/错误。
`python scripts/board.py verify dotnet` 的 `dotnet-3ccdb2862220` 实际退出1，188.174秒；
`not_timed_out=false`、`inputs_unchanged=true`，三项目1076实际执行/1067通过/9失败/0未执行。
完整 result/log/TRX 留在原 evidence 目录；1081参考原路径/大小/SHA256复核未变化。

本任务30新增断言用例实际执行耗时总计20.380秒；21通过，以下9失败：

| 固定输入 | 原失败与最小位置 |
|---|---|
| Rifter原/逆序/离线 | NativeGraphOracle.Compare:71，冻结ExportGraph.Graph定义集合没有39，原生完整定义有39 |
| Rifter Active/Overheated | 冻结公开Compile报 Only admitted, resource-valid fixed fitting graphs can be compiled；堆栈CompileCore:256 |
| Caracal原请求 | 已与冻结完整SemanticBindings逐字段比对相等且实际均空；额外NotEmpty假设错误 |
| 后项声明失败 | 原T115正确报modifier2/operation优先于缺modifiedAttributeID，semantic实际空；额外NotEmpty假设错误 |
| 同身份独立Data | 调用Seal重序列化未变输入manifest，导致Binding不同；不是生产拒绝同身份对象 |
| 重复reference | T113先报DuplicateAssignment，typeDogma.jsonl:28/dogmaEffects[2].effectID，尚不能得到Plan |

特殊2670、JumpPortal、未知category和其余真实控制均已通过；不将重复reference失败混写为它们被T113拒绝。
原 ordinal 循环不去重，但不手造 Admitted 或改变 T113 来制造不可达的重复计划。
定义集合、Compile资格和重复准入矛盾已由board487/488交主控；不读额外旧实现、裁剪比较或删样本。

## 参考接口阻断

主控490/492批准只读冻结 EveFitting.cs236–264 与 EveCompiledFit.cs12–46，总正文上限8000B。
两个全文件SHA256分别为
`e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16`、
`fb74238c48c53a5aad82392928f95ef3e3f74ca04301b76e3d72bcf68e1ec84b`。
前者公开 Compile 对 StaticCoverageComplete、Errors、RESOURCE_EXCEEDED 执行资格门控，
拒绝为 EVE_COMPILE_COVERAGE；后者构造时已 Compact，ExportGraph 只能导出该裁剪图。
没有满足原完整图标准的合法公开通路；不读额外 Analyze/机制实现或调用私有绕过入口。

`FrozenReferenceProbe.csproj` 只调用公开 Analyze/Compile，计划记录原/Active/Hot 的真实
Errors/Warnings/coverage、原输入哈希和实际定义差集。原SDK/锁/audit构建首次报 NU1900
无法加载原服务索引，尚未进入编译/Analyze，不能据此编造准确 Errors/Warnings 原因。
已通知主控，保留该诊断缺口；不关闭audit或重复无因还原。

按490已修正本人独立同身份样本不Seal、两处额外非空semantic假设为准确空断言；
重复reference样本准确断言上游原位置，并将原合法selection重复交T116检查位置1。
原五完整图断言不删除/裁剪。候选明确 blocked/未接受，不以build/source通过抵消原失败或超时。
修正后的源码门控通过；收到主控493停止追加suite时，build-cef6d13b0342已在上一工具启动，
中断请求到达前实际已退出0，10.594秒，零警告/错误且输入未变。该事实不能称为取消成功，
也不能替代原dotnet失败。随后没有启动局部/全量test或handoff；夹具修正尚未执行断言复验。
active/hot的具体Errors/Warnings仍未核，不依据EVE_COMPILE_COVERAGE文案断言资源原因。
