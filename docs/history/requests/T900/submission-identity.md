# T900：真实执行提交身份与回执守恒

T121实际提交4997743的details只给commit，丢失head/worktree与原launch请求，
导致review-packet不能评审且返回后poll不能读取工作树。代码与验证结果不因此被否定。
原请求、首submit及exit0回执保留；wrapper118436/CLI118744已停止，主控仅合并原request、
实际提交结论及head/worktree，监督修复submitted记录，不改state/epoch或冒充执行者返工。

工具后继修复限scripts/workboard/store.py、对应新tooling反例和T124专属requests。
真实launch身份须在submit时保存；缺少明确head、冲突基线或工作树时在状态变更前拒绝，
执行者仍可在同一running代次补齐再提交。既有非launch单元测试/人工认领接法不变。
保留原请求完整字段与新证据/失败/结论；immutable身份冲突不能靠覆盖原值隐藏。
不改认领/门控/范围/集成精确性/证据当前性、launch/process/poll、旧测试或固定预算。
新增真实Git/worktree回归检查失败后仍running、合法提交身份、review与返回流程可读取、
原请求及首失败不丢失、手动认领兼容。固定tooling/build/dotnet/handoff，数字错峰。
