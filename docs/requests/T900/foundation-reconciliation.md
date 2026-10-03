# T900：采用主线后的 T103 回执对齐

状态：main 保留 Astra 的 NativeFixtureStore.Create 提取，T103候选edf4d47已独立复核并
精确对齐23条原任务路径的blob/模式；当前接受以board为准。
旧回执、停止的 T103-1 工作树和全部证据保留。

## 有界决定

T112 默认字段候选9bae173通过明确亲修身份正规重新提交并精确集成bb2c78b。
先在停止的 T103 原分支对齐 NativeFixtureExporter.cs 的既有 helper 提取；不改主线实现、
冻结数据、图身份、算法、差分容差或套件。其余原任务产物逐路径 blob/模式保持一致。
主控以明确的 coordinator-repair-T103 身份通过 recover、claim、submit 登记局部修复，
不冒充原 worker 返回，不改旧 exit/request。独立评审后采用主线当前全套证据及精确映射 accept。

允许原 T103 测试文件与本请求、LEDGER 对齐记录。对齐改动独立读 diff，
核当前 395 项真实断言与原四图的逐位差分，不为纯提取重复整个旧基线施工。
主线全套证据已包含该提取；无需改写源码重跑相同主线数值套件。

T112 的五文件修复按 static-query-defaults 请求验证；旧失败证据保留。
其重新提交使用 coordinator-repair-T112 身份，独立检查新补丁后才集成并运行新主线全套验证。
任何新差异或运行失败都保留证据，不能通过换身份降低验收标准。
