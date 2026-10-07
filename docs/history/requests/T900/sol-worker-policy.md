# 执行者模型与费用约束

用户明确禁止Astra执行者，执行与独立审查仅使用6.1 Sol，思考强度由主控判断。
本约束不改变任务合同、数值验收、产品门控或用户全局模型/认证设置。

dispatch显式传入`--model gpt-6.1-sol`与`model_reasoning_effort="high"`，请求及SQLite
记录相同模型/强度。新任务与原树续作走同一入口，不继承全局Astra默认。
子代理须显式选择gpt-6.1-sol；普通执行者不得再启动模型会话。
官方参数依据：https://developers.openai.com/codex/cli/reference/ 与本机codex exec --help。

T147/T148原退出回执exit1、非超时且wrapper/模型/数字进程均已停止，失败日志保留。
旧任务树、草稿、原捕获及旧请求不覆盖；先poll并recover后只从原树用Sol续作。
原实测冻结许可848/851有效，数字暂停849/850保持至主控释放唯一完整窗口。
服务502失败不改为成功，不无限重复；恢复时重新核真实身份/模型/消息往返。

工具变更按ACCEPTANCE运行tooling及handoff；因脚本/测试纳入输入，build与dotnet也按
当前指纹重新验证。固定600秒隔离复验仍仅一次，不改原失败或数值断言。
