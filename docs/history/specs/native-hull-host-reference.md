# 舰体限制与普通拒绝的完整公开组合参考

HullHostReference仅建立九项独立公开参考；消费已接受T147/T145/T149，不接生产/Host，
不决定完整首故障政策或新增Compile/Graph数值包装。每项重新解析原Rifter请求，
520/gyro1无charge，前四只在原显式属性后追加1298=26，后五追加1298=0。
定义Name=canFitShipGroup01、UnitId=115，船587/group25保持原值。

## 实测返回

九项T113成功；前七T114成功，末两State拒绝且Plan=null。

| 候选 | 唯一附加请求变化 | 实际公开Analyze |
|---|---|---|
| hull-bad-pair | gyro1移首项；gun1弹药209 | EVE_CHARGE_INCOMPATIBLE异常 |
| hull-state | gyro1 active/overheated=true | 完整Analysis：HULL_RESTRICTION、MODULE_ACTIVE_NOT_APPLICABLE、MODULE_OVERHEAT_NOT_APPLICABLE原序 |
| hull-skill | 省略3318 | 完整Analysis：HULL_RESTRICTION、SKILL_REQUIRED原序 |
| hull-installation | gun2 slot0；追加offline rig31680/slot0 | 完整Analysis：HULL_RESTRICTION、SLOT_OCCUPIED、RIG_OFFLINE原序 |
| source-pair-after | 原items序，gun1弹药209 | EVE_CHARGE_INCOMPATIBLE异常 |
| source-pair-before | 上项仅gyro1移首项 | HULL_RESTRICTION_SOURCE异常 |
| source-diagnostics | gyro1 active/hot；省略3318；gun2 slot0；同offline rig | HULL_RESTRICTION_SOURCE异常 |
| source-structure-after | 原items序，gun1 online=false/active=true | 独立公开EVE_ITEM_STATE异常，Message=gun1 |
| source-structure-before | 上项仅gyro1移首项 | 独立公开HULL_RESTRICTION_SOURCE异常 |

三份Analysis的StaticCoverageComplete=true、Warnings为空；保留全部公开字段和数组位置。
HULL_RESTRICTION的Details.FieldPath=/items/3/typeId、TypeId=520、InstanceId=gyro1，
Dependencies=[module.gyro1/1298]。技能错误依赖原序[module.gyro1,skill.3318]，Used=+0、Limit=1。
槽占位FieldPath=/items/1/slotIndex、ResourceId=high、InstanceId=gun2；rig离线InstanceId=rig1。
未返回Analysis的六份异常都保存Code/Message/Details/Issues，Analysis/Details/Issues均null。
异常前可能累加的诊断没有公开返回，不自行重建或称为观察结果。

成功目标计划的原技能诊断数依候选顺序为2/0/1/0/2/2/1；这是输入来源证据，
不能当成异常的中间Errors。公开返回受请求原序影响；上述固定组合不证明所有规则的全局优先级。

## 结构拒绝与独立StoreCarrier

末两目标T114错误Category=State，Path后项/items/0/active、前项/items/1/active，
Detail=Active/overheated requires Online.，Source=null；目标Plan/Sources/PairSources均null，
Control.SourceManifestSha256=null，不以载体Plan替代目标Plan。

仅这两项授权IndependentPublicObservation=true。合法原Rifter在同一派生files上真实准入，
通过EffectFixture仅取Store调用目标公开Analyze；载体PublicAnalyzeExecuted=false。
载体Input原字节、hash、完整准入、Binding/subset/sourceManifest及独立Store身份分别保存。
载体InputSha256=62e5777c0b5aa18a3f5e1bc31462a282b48523cafad8593d8802801c34b298a8，
实际Store显式1298=+0逐位断言。没有用导入原31文件的InstanceFixture.Store丢掉派生1298。
这不授予生产准入绕过，也不把载体Analysis冒充目标结果。

## 字节、来源和复现

完整原请求/manifest/31文件只读；每项独立派生manifest/provenance/input及全部原新行/对象，
所有重复目标记录同时修改。派生文件逐长度/SHA256/Git blob、subset/sourceManifest独核。
前四派生manifest SHA为a61fa6c8adc08cbb5b2cab341baec200eeb31d54b8e6a64e307038350b0ccd19；
后五为0a968bf52efcdab8e7df95e15565dc03f22f42e9bbb4f4686e946988731881d3。
admission manifest与store manifest分别保存，本数据中其原字节相同；实际独立store另保全文件哈希清单。

成功目标保Hull全部原Attributes/定义、船type/group、技能280/Origin/RequiredSkills/diagnostics、
声明状态、安装/effect/pair输入及来源；另有完整sources-full，仅留工作树。
来源核查局部缓存文件哈希/解码，但每条引用检查完整File身份、Line、RawLine、Raw、id和值位。
首轮独立checker核79,620引用及派生provenance/store清单。来源不是动态执行trace。
raw Core与实际Probe加载Core独立SHA均为6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f；
四直接源码SHA/window固定于identity及requests/T152/reproduction.md，并对原T147/T149独核。

完整比较器检查字段集合、null、数组序、原始JSON数字64位与公开double位字符串。
有限破坏反例实际断言XunitException；每轮目录拒覆盖，测试不能冻结或更新期望。
九份observed及identity经主控997独核批准，仅CreateNew机械冻结完整原字节；
十份文件的长度/SHA256与首捕获完全相同，冻结回执留.tools/T152-freeze-receipt.json。
原T147十八完整Analyze/两独立Compile及T145/T149完整组合参考仍按原断言回归，不裁输出。
原始捕获、来源全记录、store/31副本、首次1081Seal和验收回执只留工作树，不纳入源码提交。

五Pending、完整安装/技能adapter/动作/资源/首故障、兼容、战斗、正式注册、性能及产品门控保持。
