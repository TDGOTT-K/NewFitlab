# T900：战斗纵切对照分支加固

用户授权：在独立工作树平行实现审查反馈，供两个实现比较；本分支起点为
`c4dc84f422bcfed479c902c9646bdebc45d0f62f`，不集成主线、不派工、不解除战斗门控。

## 范围与架构决定

- 封闭 CombatDefinition 及舰船锁列表的数组写入口，准入取得所有权后只公开只读 span。
- Kernel 增加可选 `IBoundaryScratch.ResetBoundaryScratch` 契约：在 Restore 时清空不跨边界的
  临时工作区，包括异常留下的内容；不能用于保存游戏状态，不新增调度或持久化框架。
- Defense 按实际命中目标分组，保留目标、到达与来源/因果顺序；诊断计数不进入游戏哈希。
- 准入拒绝非有限电容及未知枚举，在冷路径按冻结算法归一化相对伤害权重。
- 差分记录须完整覆盖固定用例的每秒边界，JSON 必需字段不能默认补零；冻结记录不重捕获。
- 允许路径：上述 Kernel 接口/Restore、api 快照、Combat 准入与规则、Combat 测试/捕获器、
  本请求、ARCHITECTURE.md、docs/specs/combat-kernel.md 及 evidence/。
- 受影响任务：T201～T205/T110 的未来接法；现有派发图、门控、LEDGER 不变。

## 有界验证

复现异常前后恢复、同定义分叉、输入别名修改、非法准入、冻结权重差分、空/截断/缺字段记录、
同刻多来源多目标批处理与闲置舰船数量变化。保留四个冻结战斗差分，不放宽精度。
运行内核 API 基线检查、固定 build/dotnet/handoff 套件并保存源码指纹、日志与 TRX。
旧引擎只定向阅读 Resources、LayeredDamage、Dogma/ShipMetrics 和既有捕获窗口。
不声称完整 EVE、B1/B2 性能或跨平台已经验收。
