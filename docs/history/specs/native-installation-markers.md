# 普通安装前置检查

`EveOrdinaryInstallationValidation.Validate(instances)`只消费同一已准入实例的Data，
返回不可变`EveInstallationValidationResult`；不准入、不解析JSON、不展开效果、不构图或求值。
Slots是全部合法单marker的描述，不是执行计划，失败时仍完整保留。
Diagnostics按模块输入顺序收集，不遇错即停；Succeeded仅表示本前置检查没有诊断。

| marker | Slot枚举 | 冻结槽名 | 容量属性 |
|---|---|---|---|
| 12 | High | high | 14 |
| 13 | Mid | mid | 13 |
| 11 | Low | low | 12 |
| 2663 | Rig | rig | 1137 |

模块须恰有一个支持的marker，不要求default、effect类别或签名。零/多marker产生
SlotUnsupported / SLOT_UNSUPPORTED，消息`Module needs exactly one supported slot marker.`，
Details=null，跳过当前模块占位和rig检查后继续。缺typeDogma产生独立typed DataMissing /
SDE_RECORD_MISSING，消息typeDogma:<typeId>；不是冻结Analyze的FitIssue，不能当空marker。

合法槽按(slot,原SlotIndex)占位，离线仍占位，Active/Overheated不改变占位。
重复产生SlotOccupied / SLOT_OCCUPIED，消息为冻结槽名。Details含原/items/<moduleIndex>/slotIndex、
TypeId、原输入InstanceId、ResourceId=槽名；Used/Limit/SkillTypeId/Dependencies均null。
rig离线在占位诊断之后追加RigOffline / RIG_OFFLINE，消息`Rigs cannot be offlined.`，Details=null。
省略index由既有输入准入固定为0；跨槽相同index不冲突。

Origin保原Module、DeclaredState、TypeDogma对象、TypeSource/DogmaSource、模块输入序号、
实例序号及未加前缀的输入id。槽描述额外保原marker引用、effect元数据来源、原index及容量属性。
公开结果只能由检查器构造，集合封闭只读。准入保证marker effect引用存在，不手造不可构造实例反例。

## 验证与边界

测试经真实数据/实例准入、独立SDE store、未修改冻结Wire.Parse→Analyze，逐字段比较三个诊断
及其顺序/null；原合法Rifter/Caracal、四槽、两真实rig、同/跨槽index、重排、离线占位、
Active/Hot、省略index、多拒绝及rig重复/离线顺序均为固定控制。
零/多marker派生控制只改变原type484对应引用；不使用会自动补12的SetEffects，不改原夹具。
缺typeDogma单独核typed失败、后续合法槽和错误仍保留；来源按对象身份、集合按实际拒绝修改核查。
不匹配尺寸的34268装入Rifter时原RIG_SIZE仍明确断言；本检查成功不代表完整参考接受。

不包含槽容量、rigSize、hardpoint、数量、CPU/PG/calibration、弹药兼容或状态资格整合。
不绑定共享应用/Host/online/Graph，不提升Effects/Installation/Resources等五Pending，
不解除战斗、注册与产品验收门控。完整安装资格和后继同图数值检查另验。
