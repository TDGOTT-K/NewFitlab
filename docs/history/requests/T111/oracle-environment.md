# 原版 oracle 构建环境

## 最小复现与边界

在未追加精确进程配置的 T111 环境执行原命令 `./ne.ps1 oracle`，Git 对固定旧源
`D:/AI/GPT6/N号引擎-维护-0.201-r45` 报 `detected dubious ownership`。
目录 owner 为 `TDGott/23779`（SID 末尾 1001），真实执行身份为
`TDGott/CodexSandboxOnline`（SID 末尾 1005）；
随后 `tools/build-oracle.ps1:8` 因 `rev-parse` 未返回值而在 `Trim()` 报错，退出码 1。
该首次失败发生在生成 oracle/raw/ORACLE.json 或 oracle/raw/bin/NEngine.Core.dll 之前。

普通数学测试需要原版 oracle 的项目编译前置；本卡不修改原版源或数学补丁。
只在实际命令进程保留既有 `GIT_CONFIG_COUNT` 条目，并追加上述精确路径的
`safe.directory` 后使用原 `ne.ps1 oracle`。不修改全局 Git 配置、ACL 或冻结正文。
不以手写 manifest、绕过测试或缺失参考的构建替代原流程。

两处依赖缓存保持开工实测路径：本树 `.tools/nuget-packages` 与共享 Git 目录
`workboard-dependency-http`。SDK 固定 10.0.401、锁文件、原源、审计、TLS 和警告标准保持。
编译入口使用 `UseSharedCompilation=false`，不连接其他工作树的共享编译进程。
原始生成证据保留工作树，不纳入源码提交；完整固定套件的 current 回执交主控核验。

## 当前前置产物

实际命令进程追加精确路径后，原 `./ne.ps1 oracle` 完成，零警告、零错误。
原日志为 `.tools/T111-oracle-output.log`；脚本返回的固定身份为
`commit=d45e7547f6daba2a9d94707ac30d85b2e60b59c8`、`sdk=10.0.401`、
`source_files=530`、`detMathPatched=false`。
未修改冻结源或生成清单逻辑，原版产物仅供既有工程套件前置使用。
独立冻结来源复核与后续补丁 oracle/EVE 差分由主控及后续任务处理。
