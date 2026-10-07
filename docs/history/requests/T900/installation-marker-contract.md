# 安装前置标记、占位与离线改装件

T133消费同一个EveFitInstancePlan，仅做不需要数值图的安装前置检查。
不查询/构图/展开，不包含槽容量、rigSize、hardpoint、数量、CPU/PG/calibration或弹药兼容。
本检查成功不提升Installation/Resources等五Pending；后续数值资格沿同一图一次规划。

依据：冻结d45e7547的EveFitting.cs169–171/721–734，SHA256
e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16。
主控已亲读冻结窗口、实际公开参考及当前实例与online阶段；不依赖旧T126。

## 规则与产物

提供EveOrdinaryInstallationValidation.Validate(instances)，消费instances.Data，返回不可变检查结果，
包括全部有效槽描述与原序诊断；保原模块、DeclaredState、typeDogma及marker来源对象和输入位置。
结果不构造任何可执行计划，不写回/复制已准入实例，不另解析JSON。可自主选择小型明确类型名称。
槽和诊断种类用枚举；Code/Message/结构化Details保原公开Analyze字段、null及顺序。
不能用字符串充当内部状态或仅返回第一错误。

按输入模块原序，读原typeDogma的全部effect引用；只有12/high/14、13/mid/13、11/low/12、
2663/rig/1137为支持槽marker（最后数字为容量属性）。恰一个marker才产生槽描述。
没有或多个marker：SLOT_UNSUPPORTED、`Module needs exactly one supported slot marker.`、输入id、
Details=null，跳过该模块占位/离线检查，继续其他模块。不额外要求marker default/类别/签名。
有效槽按(slot枚举,原SlotIndex)记占位，与Online/Active/Hot无关；重复产生SLOT_OCCUPIED，
Message为原槽名，InstanceId为当前输入id，Details准确为FieldPath=/items/<moduleIndex>/slotIndex、
TypeId、InstanceId、ResourceId=原槽名，其余字段null。不同槽相同index不冲突。
rig且!Online在占位之后追加RIG_OFFLINE、`Rigs cannot be offlined.`、输入id、Details=null。
有效槽即使诊断失败仍留描述，供后继核完整输入；不把失败解释为可执行部分Plan。

T114解析时slotIndex默认0，module的DeclaredState已保该值；不把null重新解释为一种安装状态。
缺typeDogma不伪装空marker：以typed DataMissing/SDE_RECORD_MISSING明确拒绝并保位置/来源。
这属于数据缺失，不是冻结FitIssue；在结果中区别于三个安装诊断，不宣称原Analyze返回了FitIssue。
准入保证引用的effect来源存在；关系不可公开构造的反例记类型保证，不手造Admitted对象。

## 参考与验收

已实测公开Wire.Parse→Analyze/Compile，raw Core SHA256
6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f：
ordinary-qualification-preflight/round2有在线/离线同槽冲突；两者均SLOT_OCCUPIED/high/gun2，
且Details为/items/1/slotIndex、type484、ResourceId=high。不得因离线把占位取消。
rig-qualification-preflight/round1有原31680合法在线与离线；离线仅RIG_OFFLINE。
installation-marker-preflight/round1精确改变原type484数据：删12或保12追加现存13，
均依次返回gun1/gun2/gun3三条SLOT_UNSUPPORTED，原字面消息及Details=null。
两数据控制明确为派生控制、其余记录和输入原字节保持，不冒称冻结原始SDE已含这些形状。
完整证据在evidence对应目录；不复制整个store为测试期望，不改原31文件/manifest。

固定控制：原合法Rifter/Caracal、原四槽映射、同槽与跨槽同index、三模块冲突及重排、
在线/离线占位、rig在线/离线与重复后顺序、省略index=0、缺/多marker、来源与结果不可变。
所有诊断期望来自冻结公开Analyze，保全部相关诊断字段/次序；相关案例有其他资格错误时另记录，
不能删原错误凑完整产品接受。新的普通数据控制仅改变对应声明，不使用会自动补12的共享SetEffects。
若四槽的新形状不能通过当前真实准入/参考，先写具体缺口，不靠手造计划凑覆盖。
缺数据控制核typed失败；完整安装/容量、状态/输入拒绝顺序的最终整合由后继卡验收。
T133仅独立产物，无共享应用/Host/online/Graph改动，与T129路径隔离。
初始直接源码和测试可有界补读、记来源；build/dotnet/handoff固定，完整套件先消息预约。
