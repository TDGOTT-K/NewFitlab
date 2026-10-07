# 工作流准备卡的历史阅读入口

T010已完成的协作基础不是新的执行任务，当前工具演进由T154有界卡验收。
原T154候选只新增允许helper/真实回归，旧T010的scripts/与tests/tooling/宽读取却继续增长，
令原worker handoff-83496c39017d真实失败read packet too large。失败回执原样保留。

将T010标historical，用现有packet历史路由只返回原卡溯源入口；原read/write/suites/
outputs和300000上限全部保留，不提高模型上下文预算，不删除测试或修改工具断言。
它不授予接受状态，当前tooling/完整回归仍覆盖新增真实断言，准备输出仍由handoff逐项检查。
与已完成执行卡一样，不让历史宽目录增长阻挡当前有界工作，也不重新派准备任务。

T153/T154/T155原树及冻结launch规范保持；旧树治理沿旧T010失败不追认。
当前治理handoff在main核历史入口与全部原产物/门控，当前候选的生产/工具按其影响全验。
主控源包审查及当前main build/dotnet/tooling/handoff全通过后才accept；不把诊断或候选提交当接受。
