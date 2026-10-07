# 纵切前必须绑定的领域排序

注册门控保持关闭。本请求不要求增加公开 API，也不授权修改其他模块。

冻结 `Simulation.cs` 的顺序并非一种通用来源排序：

| 位置 | 冻结顺序 | 新框架需要明确的约束 |
|---|---|---|
| ActivateDueAbilities，510～511 | 既有 scramble 续费组优先；组内 ship.Id、ability.Id ordinal | 先确定分组/来源/能力次序，再发出事件或命令 |
| Boundary，219～245 | 队名 ordinal；所有 observation/decision 采集后才按队应用 intents | 采集与应用分开，不按实体索引提前应用 |
| Boundary，321 | 存活且到期的炸弹按 bomb.Id ordinal | 初始拦截完成后再选择引信候选 |
| Boundary，351 | 普通导弹沿 World.Missiles 的现有次序 | 不擅自增加 Id 排序 |
| Boundary，385 | 目标分组按 TargetId ordinal；组内保留 damage 追加次序 | 同一前态取样，保持浮点归约和事件次序 |
| Boundary，431 | 死亡沿 World.Ships 的现有次序 | 不把伤害分组顺序直接当死亡事件顺序 |

Kernel 的 `SourceThenProducer` 默认按 `(source.Index, producer.Value, sequence)` 重排命令。
它不能自行证明与上述 ordinal 字符串身份、输入集合次序和内部事务一致。
`Emission` 已能保留确定发出次序，但必须先由领域适配器按冻结语义产生正确次序；
`AfterEvent`/`AfterPhase` 也不能替代同一前态取样、先集中计划后分组结算的规则。

主控在纵切启用前应固定每个处理器的 OrderKey、结算策略和命令策略，并用乱序输入身份的
实际夹具审定。任何需要新增共享契约的部分由主控处理，不由执行者修改各模块补丁兜底。
当前六类 oracle 回归与共享通用反例，不能独立证明新 EVE 领域适配器已满足这些约束。
