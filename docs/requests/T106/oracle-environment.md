# 原版 oracle 的执行身份最小复现

状态：主控决定 176 允许的进程级精确 safe.directory 已使原版构建成功。
不涉及冻结源码、全局 Git 配置、ACL、锁文件、NuGet 审计或门控修改。

在本工作树执行 `./ne.ps1 oracle`，当前受限身份 CodexSandboxOnline 与固定旧仓库所有者不同：
`D:/AI/GPT6/N号引擎-维护-0.201-r45` 返回 detected dubious ownership，随后
`tools/build-oracle.ps1:8` 对空 Git 输出调用 Trim，命令退出 1。
原始日志保留 `.tools/T106-oracle-output.log`；没有将该失败当通过或删除它。

保持现有 GIT_CONFIG_COUNT，在实际 oracle 命令进程的下一索引追加：

```text
GIT_CONFIG_KEY_<next>=safe.directory
GIT_CONFIG_VALUE_<next>=D:/AI/GPT6/N号引擎-维护-0.201-r45
GIT_CONFIG_COUNT=<next+1>
```

按原 `./ne.ps1 oracle` 重新构建，退出 0、零警告/零错误；日志为
`.tools/T106-oracle-safe-output.log`。实际来源 d45e7547、SDK 10.0.401、530 源文件、
detMathPatched=false；没有增加旧 Core 正文阅读。生成资产和日志不纳入源码提交。
