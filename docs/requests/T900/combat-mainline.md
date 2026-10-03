# T900：主线实现选择

用户决定：“就把你这个分支当成主脉吧”。当前 main 采用 codex/combat-hardening 的
`32d41047350cfca0a509543676c844f0d92b5730` 作为后续实现基础，保留其祖先中的 Claude 战斗纵切。
Git 合并保留原主线暂停提交及完整来源，不重置分支、不删除其他工作树。

## 接手边界

- 主工作区为 `D:/AI/Workspaces/NewFitlab`，后续任务从 main 分出工作树。
- 战斗模块接法从 docs/specs/combat-authoring.md 进入，共同契约见 combat-kernel.md。
- API 选择：注册 BoundaryBuffer 管理临时工作区，TableWriter.View 发布只读能力，
  领域 Commands 统一跨模块发送，接收者计算写入结果；不恢复旧的手工缓存回调与裸数组定义。
- 四个冻结对决和运行契约已有有限验证；完整战斗、死亡/运动/无人机、B1/B2 和跨平台未验收。
- execution_enabled=false、continuous.enabled=false 保留；选择代码主线不自动恢复派工或唤醒。
- T201～T205/T110 与正式注册门控不变。后续获准开工前，主控将模板卡的旧路径/读包收敛到
  当前 Combat 目录和实际接口，再按具体机制夹具放行；不按旧模板直接派工。

## 集成验证

主线运行固定 build、dotnet、handoff，证据 current 才能说明当前文件。
台账记录已实现基础及未验证范围，不把用户选定方向写成产品验收，也不声称新增独立模型审查。
允许更新 START、COORDINATOR、T900 职责/持续范围、AGENTS 阶段说明、coordinator 读包、LEDGER、
本请求及相应证据；不修改任务执行开关、兼容政策或差分豁免。
