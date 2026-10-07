# 冻结源 ownership 最小复现

在本任务工具身份 `TDGott/CodexSandboxOnline` 下执行 `./ne.ps1 oracle`，
Git 对只读源 `D:/AI/GPT6/N号引擎-维护-0.201-r45` 返回
`fatal: detected dubious ownership`；源 owner 为 `TDGott/23779`。
`tools/build-oracle.ps1:8` 随后因 Git 没有返回 SHA 而报 null-valued expression，退出 1。
此失败发生在导出之前，没有生成 raw 资产，不能算通过。

主控消息 445 允许的最小修复是仅当前工具进程设置：

```powershell
$env:GIT_CONFIG_COUNT='1'
$env:GIT_CONFIG_KEY_0='safe.directory'
$env:GIT_CONFIG_VALUE_0='D:/AI/GPT6/N号引擎-维护-0.201-r45'
./ne.ps1 oracle
```

不修改全局 Git 配置、冻结源、SDK、锁文件、NuGet 源或审计要求。
