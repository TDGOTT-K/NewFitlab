# T900：同会话提交后的有界返工

T122 epoch1提交094f2c8后，同一CLI读到384/385的真实缓存准入缺口，387确认返工。
原wrapper114916/CLI119576仍活跃；不是旧进程恢复，不recover、不重启或覆盖原树。
094f2c8与第一轮四suite、原worker-submission.json、request.json和消息386完整保留，尚未接受。

主控仅修复共同SQLite的本次协调元数据，不修改生产或工具源码、验收、任务和suite契约。
核对T122/worker-T122/epoch1、未过期submitted、094f2c8、原不可变request及真实活跃进程后，
在事务中条件更新同一认领为running，details取原request并保存prior_submission原回执。
条件变化即失败，不覆盖其他认领；没有创建第二执行者，也不伪造证据或accept。
这是主控明确授权同一执行会话继续返工；原回执未带claim/worktree等运行字段，从原request补回。

执行者继续384/385规定的同快照真实路径/类型反例，只进行一次有因第2轮固定四suite。
读取返工完成决定，新持久回执保留原request身份并使用新HEAD，正常submit epoch1。
数值之后不重建参考；若再失败保存blocker停止。主控仍须正式返回、完整评审、当前main验证后accept。
