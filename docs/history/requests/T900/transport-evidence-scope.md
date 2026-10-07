# T900：执行连接探针与生成证据路径修复卡

状态：主控已审定的局部工具修复；不改变产品、机制或公共 API。

## 问题与最小复现

执行卡要求 board verify，但验证器在 `evidence/<run>/` 生成未跟踪的回执与日志。
普通执行卡只允许专属源码/规格路径，现有 scope 将这些必需证据也判为越界。
此外 launch 提示词只要求遇到问题时发送消息，不能保证正常任务证明共享消息往返。

## 允许路径

`scripts/workboard/scope.py`、`scripts/workboard/dispatch.py`、`scripts/board.py`、
`tests/tooling/test_scope_evidence.py`、`tests/tooling/test_transport.py`、
`docs/COORDINATION.md` 和本卡。

## 语义条件

- scope 仅豁免任务声明套件、套件定义相同且产物哈希完整的生成回执，文件必须未跟踪，
  派工基线及任务提交历史也未跟踪。实际文件集合须与清单完全一致，落点限定在该 run。
  失败或源码过期的历史回执可留存，其失败原因必须在 scope 中明示。
- 留存不等于通过；accept 仍只选择 current 证据。已提交/已跟踪的证据改写、未知文件、
  套件定义变化、产物改写/丢失及非本卡套件的证据仍按允许路径检查。
- 提交产物的集成核对不变；执行者保留生成证据，不把它们混入任务源码提交。
- launch 提示词要求开工 handoff 探针、inbox 阅读与最终交接，主控通过实际日志核验消息往返。
- 保持现有模型配置与 workspace-write；真实权限故障另以原始失败证据定位最小授权路径。

## 受影响卡与验证

所有执行卡的 verify → scope 流程；T101 为唯一真实连接试运行。
先加实际生成证据的回归，证明当前检查误拒；再验证有效证据可留存、上述反例仍拒绝。
新增离线 launch 生命周期回归，不将替身测试宣称为真实模型/Windows 权限验收。
固定 build、dotnet、tooling、handoff 全部复验，证据 current，零失败零跳过。
