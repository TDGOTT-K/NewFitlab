# 冻结参考生成环境

固定源为 `D:/AI/GPT6/N号引擎-维护-0.201-r45`，commit 为
`d45e7547f6daba2a9d94707ac30d85b2e60b59c8`。真实执行身份 CodexSandboxOnline
与源目录所有者 23779 不同；首次 `./ne.ps1 oracle` 在 Git rev-parse 返回
`detected dubious ownership` 后，build-oracle.ps1 第 8 行对 null 调用 Trim 失败，退出 1。
原始错误保留在执行工具日志中；没有生成不完整 raw 目录。

按主控 board 决定 296，仅该一次 oracle 工具进程保留既有 GIT_CONFIG_COUNT，
追加 safe.directory 精确固定源路径。没有改全局 Git、ACL、旧库或冻结差分源。
原入口随后以固定 SDK 10.0.401、锁文件成功生成 raw，530 源、零警告/错误。
原工具生成并封存 patched，542 源、19 替换文件、39 替换、12 原字节数学源，
blocking_remaining 为空，check -RequireOutputs 通过。固定验收只消费已封存资产。
