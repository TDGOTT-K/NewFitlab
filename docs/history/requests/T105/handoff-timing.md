# handoff 固定时间上限的复现边界

复现命令为 python scripts/board.py verify handoff，固定上限 60 秒。
旧基线 804a701b42b148f77519fbf7ba3899c4385b3fa4 的原回执保留在
D:/AI/Workspaces/NewFitlab/.worktrees/T105-1/evidence/，不能作新树 current 证据。
其中 handoff-58ecd73fc2f7（与 dotnet 重叠）66.157 秒，串行 handoff-d0d220aa4e94
62.265 秒；均 exit_zero/inputs_unchanged=true，not_timed_out/passed=false。
移除重叠未解决失败，不据此宣称单一并发根因。
主控决定 167 的 catalog 扫描修复已包含在新鲜 T105 基线；预算仍为 60 秒。
当前工作树必须独立串行完成 build/dotnet/patched-oracle/handoff，不能复用旧成功回执。
