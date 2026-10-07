# T900：首批基础施工阶段决策

状态：主控已审定，用户明确授权接手核验后开启已准备好的首批基础施工。

## 路径与理由

允许更新 `docs/plan/tasks.json`、`LEDGER.json`、`AGENTS.md`、`ARCHITECTURE.md`、
`README.md`、`docs/START.md`、`docs/COORDINATION.md`、`docs/ACCEPTANCE.md` 和本请求。
仅校正当前阶段、授权与验证边界；不改变公共 API、数值语义、产品规则或验收阈值。

## 调度边界

- 开启 execution_enabled，LEDGER.mode 为 execution；新主控承担 T900，原准备会话无日常职责。
- 先只启动 ready 的 T101，核验真实认证、独立工作树、写权限、共享消息、提交与返回回执。
- 试运行通过后，首波按依赖与路径互斥安排 T102、T104、T107、T109，最多四个执行者。
- T103、T105、T106、T108 仍须先满足各自依赖并逐卡评审；不自动推进大规模机制迁移。
- T201～T205 的 vertical_slice_contract_review 保持关闭。

## 验证与保留项

阶段切换提交后运行 handoff suite，证据必须 current，ready 才可派工。
试运行失败保留工作树、原始日志与回执，先定位最小工具或权限问题，不关闭沙箱绕过。
准备测试仅证明已列出的基础框架范围；27 项产品/质量能力均未验收。
产品取舍与旧机制行为修正仍按既有用户决策边界处理。
