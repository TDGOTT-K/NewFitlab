# T118 冻结资产生成环境

冻结源为只读 `D:/AI/GPT6/N号引擎-维护-0.201-r45`，固定提交
`d45e7547f6daba2a9d94707ac30d85b2e60b59c8`。工具身份 CodexSandboxOnline 与源拥有者 23779 不同。
主控决定 321 允许仅当前生成命令及子进程信任这个确切源，不修改用户全局配置、旧库或构建脚本。

未设置该进程配置时，最小复现 `./ne.ps1 oracle` 的退出码为 1，原错误的关键输出为：

```text
fatal: detected dubious ownership in repository at 'D:/AI/GPT6/N号引擎-维护-0.201-r45'
'D:/AI/GPT6/N号引擎-维护-0.201-r45' is owned by:
    TDGott/23779 (S-1-5-21-2704667568-1875880157-2475363037-1001)
but the current user is:
    TDGott/CodexSandboxOnline (S-1-5-21-2704667568-1875880157-2475363037-1005)
InvalidOperation: tools/build-oracle.ps1:8
$sha = (& git -C $Source rev-parse $commit).Trim()
You cannot call a method on a null-valued expression.
```

当前 shell 的一次性生成命令为：

```powershell
$env:GIT_CONFIG_COUNT='1'
$env:GIT_CONFIG_KEY_0='safe.directory'
$env:GIT_CONFIG_VALUE_0='D:/AI/GPT6/N号引擎-维护-0.201-r45'
./ne.ps1 oracle
```

退出码 0，SDK 10.0.401，raw 530 源文件，零警告/错误。
随后 `pwsh -NoProfile -File tools/build-patched-oracle.ps1` 退出码 0，
patched 542 源文件、19 补丁文件、39 替换、12 数学文件，seal/check 完整，零警告/错误。
raw/patched 资产保留在工作树 oracle 下，不纳入源码提交，数字验收后不重建参考。
