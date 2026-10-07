# T103：固定夹具生成与机器读取

## 生成命令

在本任务工作树、固定 SDK 10.0.401、未改 oracle 及原锁文件下运行：

```powershell
./tests/NEngine.Integration.Tests/Dogma/Fixtures/export-native.ps1 -Mode inventory
./tests/NEngine.Integration.Tests/Dogma/Fixtures/export-native.ps1 -Mode export
python scripts/board.py verify dotnet
```

inventory 仅核三个基础/补充表目录，不导图；export 按主控决定 134 的完整五目录生成四图。
工具直接用固定 SDK 编译专属两份 C# 到 `.native-work/tool-bin`，
使用原测试 runtimeconfig 和冻结 Core DLL，不修改正常测试入口、公共工程文件或锁文件。
工具 Main 只在 FROZEN_GRAPH_EXPORT_TOOL 编译时出现；所有 Fact/断言始终存在。
生成过程不改冻结来源；冲突记录、缺数据或旧入口失败直接终止并保留输入。

## 来源与产物

官方完整原档为 `ae0c9a8f2b695f3d425fa32db3f6087e6c8e7094e016d9c7f78b147a30a182d2`。
派生精确记录 ZIP 为 `83e3f64524817fe1e4e529a40178b61f3dc52e37bfba86922b22bc9f50b50667`，
派生 index 为 `755c643f2534b067a97a537fd24d0d02ff85e29f8c8625d6b72b8ee0970e74b6`。
派生 ZIP 是原冻结 helper 使用的测试包装，不能冒充完整官方归档；原官方身份由来源清单绑定。

`native-graphs.json` 是本任务专属测试描述，不是产品文件格式：

- schema=1；sourceCommit 固定 d45e7547；verification=native；buildNumber=3503375；
- originalOfficialArchiveSha256 保存官方原档身份；
- sources 记录 31 个固定数据/provenance 文件的 path、sha256、gitBlob 和 bytes；
- cases 固定四个，含 id、scope、snapshot、snapshotSha256、inputHash、indexSha256、subsetArchiveSha256；
- 四份原请求和完整 EveFittingGraphSnapshot 保存同目录，原 EvaluationKeys 次序不变。

`.gitattributes` 保留 JSON 原始字节，防换行转换破坏文件 SHA-256。
原始 `.native-work`、source-inventory 和所有 verify 回执保留工作树，不纳入源码提交。

## 断言与未通过工具条件

NativeFrozenGraphTests 要求 1～6 图且当前固定四图，逐项核原输入/快照身份和图/trace 一致性，
再把全部 13051 原请求根与冻结求值器逐位比较。实际值差分全部通过，当前无 Unsupported。
适配器手工机制用独立 controlled 图，并比较缺值、公式域和正负零赋值冲突的首发类别/根顺序。

当前活跃工具 `python scripts/board.py packet T103` 仍将生成 JSON 当模型正文而报预算超限。
此最小复现不影响真实数值断言；按主控决定 139，工具修复与新基线机器资产核算由主控处理。
资产不删、断言不跳过、容差与套件预算不放宽；此前缺 manifest 和测试入口冲突的失败回执仍保留。
