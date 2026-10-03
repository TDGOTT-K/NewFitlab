# 战斗模块作者入口

适用范围：codex/combat-hardening 的战斗基础。先读任务卡、AGENTS.md 与本页，再按表定位；
本页不是新机制的施工授权，不解除 T201～T205/T110 或正式运行注册门控。

## 最小阅读范围

下表路径均相对 `src/NEngine.Rules.Eve/Combat/`。只读正在修改的机制实现，跨模块依赖先读 API
和发送端；不为一次炮台修改通读 Admission、Kernel 或冻结捕获器。

| 当前工作 | 所属实现 | 只读依赖/共同接法 | 首要回归 |
|---|---|---|---|
| 周期武器 | Turrets/ | Cycles/ModuleCycle；CapacitorApi/Commands；DefenseCommands；SpaceApi；TargetingApi | CombatDifferentialTests、CombatCommandTests |
| 付费后延迟生效 | Repairs/ | Cycles/ModuleCycle；CapacitorApi/Commands；DefenseCommands | CombatRecoveryTests、CombatCommandTests |
| 同刻跨目标结算 | Defense/ | DamageVector；EveSequence；Kernel/Runtime/BoundaryBuffer | DamageBatchOrderTests、DamageBatchWorkTests |
| 解析资源 | Capacitor/、Recharge | CreateTable；StateWriter | CombatCommandTests、CombatDifferentialTests |
| 后续运动或锁定 | Space/ 或 Targeting/ | 只读 API；任务卡指定的旧源码窗口 | 原卡领域差分仍须新建，现有占位不算完成 |

公共契约细节见 `combat-kernel.md`；事件阶段只需看 EvePhase.cs，运行调度无需每卡重审。

## 三种数据，三条路径

1. **编译定义**：准入完成校验、编号、权重归一化和采样身份编译；运行只读。新外部输入必须有
   明确支持范围，不能让未知枚举或字段静默落入已有机制。
2. **跨边界状态**：unmanaged `*Row` 加 `IRowCodec<*Row>`；Initialize 调 CreateTable，
   写句柄留在所属模块。读 API 接受 ITableView，不能传出 TableWriter。
   发布时直接用 `new XxxApi(rows.View)`，不要记表的注册序号；View 是独立对象，不能转回写句柄。
3. **本边界暂存**：Initialize 调 CreateBoundaryBuffer，按容量 Add/Sort，消费完 Clear。
   不写恢复回调，不手工保存数组计数；内核负责容量错误、恢复清空与未消费检查。

codec 逐字段写出；不要散列 struct 内存。CombatCodecTests 会自动发现新 codec 和新增叶字段，
漏字段、double 符号丢失、int64 截断不能通过。若引入新标量表示，应补 Probe 的显式样本。

## 跨模块调用的实际模板

```csharp
// Bind（每个模块实例一次）：
defenseCommands = DefenseCommands.Bind(context);
// Handle：只表达请求，不选 receiver/code/token 的组合，也不计算别人的写结果。
defenseCommands.Repair(ship, ship, module, activationCause, repairLayer, paidAmount);
```

Defense 决定实际能修多少，修改自己的行并发出实际结果事件。生产者维护自己的付费周期、
下一次激活和待完成状态；不能把“请求已发送”当作“结果已生效”。
读取兄弟模块 API 没有写权限。电容资格检查和支付仍依赖 AfterEvent 屏障，不能私自改阶段。
新增领域发送端沿用 CapacitorCommands 或 DefenseCommands，不再造消息总线或通用服务容器。

## 模块内只需承担的规则

- 冻结语义决定失败优先级、支付时点和下一次定时，不能把不同机制强塞进通用激活基类。
- 公共 ModuleCycle 只封装时间/排序接法，不替机制决定开关、弹药、锁定或失败行为。
- 事件使用枚举和稳定 cause，十进制文本排序使用 EveSequence，不能直接比较数值序。
- 每个计时器在行里存必要的关联身份/句柄；新跨边界状态必须能从快照完整恢复。
- 未支持分支应在准入拒绝，只有运行时才能知道的能力缺口确定中止。不能 catch 后继续模拟。

## 有界自检与交接

开发时运行 `./ne.ps1 test 'FullyQualifiedName~Combat|FullyQualifiedName~BoundaryBuffer|FullyQualifiedName~ScratchRecovery'`。
交付时固定运行 board verify build、dotnet、handoff；局部筛选通过不等于完整套件通过。

任务回执只需给出：代码提交、变化的规则分支、固定夹具、当前 evidence/result.json、尚未支持的行为。
若要新增阶段、跨模块 API、捕获字段或容量来源，在任务 requests 写最小变更；主控处理共享点，
执行者继续不依赖该变更的工作。不得自行重捕获期望、修改内核 API 快照或提高差分容差。

主控评审只需定向核对：准入支持范围；写权限与状态生命周期；阶段及 cause；真实冻结差分与反例；
证据指纹。工作区和 codec 的通用生命周期已由固定测试承担，不要求每个执行者重新证明内核。
