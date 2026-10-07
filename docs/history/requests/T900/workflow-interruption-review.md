# 工作流子树与预检恢复评审

T154候选5e7dcc00944b2b3e75f1677cef058137d5a8cfa5精确集成为
ff5ba61f8fa69f9fed870d5f935730cd5857cb54，十文件路径、blob、mode及删除由主控独核。
原任务、冻结launch600、失败/未启动回执、原树和1081参考资产保持。
旧handoff的T010超包失败不追认，当前历史阅读入口由workflow-preparation-history说明。
唯一额外生成目录patched-oracle-8fb9eb5d83f5经主控1028独核全部资产/current后准留树，未提交。

Windows使用原生Job-list原子创建，句柄白名单不传作业句柄，kill-on-close且无breakaway；
根退出后仍等待整个作业ACTIVE_PROCESS_ZERO，超时/取消清树，清理失败保原异常并阻塞后继。
唯一job_name在启动前持久化，后继获锁后核实际活动成员，不把根退出或复用PID当作清树。
预检前真实request已入SQLite；取消/畸形manifest保原类型/原因、blocked、非模型125与
model_started=false，原异常传播、原树可恢复，不自动重试或启动模型。

主控已读全部五生产文件、三测试和生命周期说明；一次6.1Sol独立只读审查与结论一致。
23/23和最终资源7/7定向原日志有真实断言，主控候选完整tooling-f53bc6d7d100为159/159、
零失败/错误/跳过，所有checks及完整产物哈希/current已核。开发回执不替代主线完整验收。
正式accept仍要求当前main按ACCEPTANCE的必要build/dotnet/tooling/handoff全部通过。

非阻断诊断局限：后继扫描遇job查询拒绝时安全阻塞，但具体query类型/原因只在临时对象，
新not_started持久回执仅有拒绝及旧回执路径。不能声称所有此类诊断均已持久化。
强退测试核真实孙进程结束及后继不并写，未独立覆盖kill后立即争锁的极窄时序；没有已证实缺陷。
其他平台保原进程组实现，跨平台生命周期/产品性能/完整产品资格未由本卡验收。
