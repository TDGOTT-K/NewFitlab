# T174来源阅读边界

初始材料按packet T174及卡内合同读取；LEDGER只读T113/T114/T168及当前普通闭环相关条目。
WORKFLOW使用本代.tools/workflow/T174-1/WORKFLOW.md，施工与验收分离。
两原helper完整读取，仅它们以Link进入新Capture；不修改其实现，不加载Integration程序集。
Integration项目完整读作出处，Integration锁按完整JSON机器核，不把runner带入Capture。

限定补读：

| 来源 | 理由与使用边界 |
| --- | --- |
| MixedTailReference/Capture/MixedTailRuntime.cs | 七对历史PE/PDB核验形状；新实现另核全部第三方及Core embedded，不调用旧实现 |
| MixedTailReference/Capture/MixedTailObservation.cs | 确认公开双入口及六完整Compile投影，不复用其其他家族辅助 |
| MixedTailReference/Capture/MixedTailCapture.cs | 确认原字节/完整准入封存结构，不调用旧Run |
| MixedTailReference/Capture/MixedTailShape.cs | 确认80字段/武器原序断言，九例期望仍来自正式合同及新公开捕获 |
| oracle/raw/src/src/NEngine.Core/Serialization.cs | 原UTF8请求解析的真实Wire.Parse入口及设置 |
| oracle/raw/src/src/NEngine.Core/Dogma/EveCompiledFit.cs | 核公开Analysis、Source、ExportGraph、EvaluateBase投影，不重算期望 |
| CalibrationCapture.cs:16–17、104–109 | 原hex16序列化器最短窗口；新捕获使用自身等价转换，不增加Link |
| scripts/workboard/reference_bundle.py的身份/manifest窗口 | 现有工具真实成员与批准校验合同；不改工具 |

原31文件、T168大plan/完整已批准bundle、输入、全部实际锁/Compile/Imports/generated/SDK/
包资产与runtime身份按机器核，不整包读取业务源码。具体literal与原字节来源见compile-closure.json、
capture-plan.json及本树生成回执；完整编译封存不等于调用所有业务API或新增宽owner依赖。
没有读T173工作树或在途程序集；prior未改写，冻结资产未重建。

新Capture锁与T168全部JSON版本/contentHash/项目边相等，但原字节不冒称一致：新锁为LF，
SHA256 bf924238e7c09c3f751871d28100d48816d6a2efa0aadf76a00f50ad4c89f56f；
T168模板保42个CRLF，SHA256 540b37bae021235cc3a6500742b93437f42b3cc91a0085d45d7b1ea81af1a64a。
锁定还原后新锁字节未变，两个原锁各按自身身份保留。
