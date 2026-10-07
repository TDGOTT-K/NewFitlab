# 空无人机三资源资格预检

八例均通过T113/T114；冻结公开Analyze/Compile执行16次，一例成功、七例拒绝。可供后继参考，不是正式冻结或资格完成。

基准复用T168 gun-missile原字节，与获批bundle相同，完整SHA见index。两入口成功，80字段Analysis、完整Compile/图/全部根保存；三资源Used/Capacity/Remaining均为0000000000000000，顺序droneBay(m3)→droneBandwidth(Mbit/s)→activeDrones(count)，Errors/Warnings空。

| 数据控制 | 两公开入口真实Code / Message |
| --- | --- |
| 352默认值=-1、0.5（两例） | EVE_DRONE_COUNT / Integral nonnegative drone control limit required. |
| 舰体283=-1 | EVE_DRONE_VALUE / droneBay |
| 定义283单位9→128 | EVE_UNIT / ship/283 |
| 舰体1271=-1 | EVE_DRONE_VALUE / droneBandwidth |
| 定义1271单位128→9 | EVE_UNIT / ship/1271 |
| 舰体283=-1且定义1271单位128→9 | EVE_UNIT / ship/1271 |

七例Analysis/Compile=null，异常顺序Code/Message/Details/Issues，末两字段null，双入口异常一致。352无角色显式值，改定义defaultValue；单位控制改真实定义。

混合首错确认：pilot352先检非负整数，ship283/1271各即时验单位；后容量单位错误优先于早容量负值，再按三行做值检查，与冻结EveFitting.cs:913–920一致。库存和成功Attributes不是事件trace；失败没有伪造已读值。

建议同图/session在全部武器尾部成功后消费三根，复用Resource/Failure保数值/来源/前缀，不改Scope4或169/170/171合同。仍须核“早count错误不读后容量”的实际前缀及失败发布。本次未测非有限、非零容量、352单位、后续458/DroneBay/fighter，不承诺等价。无客户产品取舍，不放开无人机输入/adapter/完整资格/五Pending。

证据：[index.json](evidence/index.json)。cases/名称下保原request、原/派生31文件/manifest、控制原始行、Data/Plan、Store/ZIP/hash、observed、前后identity、receipt。prepare/probe精确路径见index；执行3.4–4.2秒，预算120秒，封存前后不变。

当前main helper DLL/PDB/源码身份不冒充历史；实际Core为6ffe406f…31f、PDB e153023c…852，PE/PDB绑定通过。项目属性/Core引用同旧qualification-rule模板，仅调整HintPath深度；锁与mixed-tail逐字节相同。locked prepare保原锁/audit/TLS，零警告构建，首参数失败保留。未改tracked/任务状态或跑完整verify。
