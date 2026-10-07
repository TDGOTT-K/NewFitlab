# 校准资源冻结参考

本规格描述未修改冻结提交 `d45e7547f6daba2a9d94707ac30d85b2e60b59c8` 的公开 Analyze，
不授予新引擎资源规则、完整安装或普通 Host 产品资格。测试仅消费稳定 T113/T114、
EffectFixture 的独立 SDE 与公开 Wire.Parse → Analyze；不调用私有构图，也不自写期望计算器。

## 读取、求和与错误顺序

EveFitting.cs 814–865 中先执行槽容量/rigSize、硬点及 group 数量/online/active 检查，随后：

1. 依次读取 ship/49、ship/48（CPU，单位106），ship/15、ship/11（PG，单位107）。
2. 按原模块输入次序，对所有含 marker2663 的模块读取1153，单位必须为null，使用原版 Sum归约。
   离线rig仍参与；不是仅统计在线模块，也不使用来源名称排序作为归约顺序。
3. 读取ship/1132，单位必须为120。每根求值成功后立即检查单位；不等全部根读完才检查。
4. 上述全部读取完成后，按cpu、powergrid、calibration逐行检查Used/Capacity的负值和非有限，
   错误为EVE_RESOURCE_VALUE/资源id；随后才追加该行及RESOURCE_EXCEEDED warning。

求值器本身会拒绝非有限属性；两个有限MaxValue的Sum溢出则在资源行检查中拒绝。
CPU负值与后续校准单位错共存，先得到EVE_UNIT；CPU超限与后续校准单位错同样没有可发布警告。
CPU负值与校准负合计共存，最终为cpu错误；CPU超限与校准负合计共存，最终为calibration错误。
所有抛错控制的公开Analysis为null，Code/Message/Details均精确固定；不能返回部分Analysis。

## 真实输入与固定控制

原Rifter/Caracal请求与31原数据文件保持。原31680消耗200、尺寸1；原34268消耗25、尺寸2。
Rifter+31680与Caracal+34268合法；交换尺寸保留RIG_SIZE；离线31680保留RIG_OFFLINE。
新增rig使用rigZ/rigA/rigM及互异slotIndex 0/1/2，未把占位错误误判为校准错误。

| 控制 | 公开Analyze结果 |
|---|---|
| 两枚31680，原capacity400 | Used400、Remaining+0、WithinCapacity=true；无错误/警告 |
| 相同输入，只改capacity399 | Used400、Remaining-1、WithinCapacity=false；仅校准超限warning |
| 两枚31680，其中rigZ离线 | Used仍400；仅RIG_OFFLINE，warning空 |
| 两枚31680的1153改为-100 | EVE_RESOURCE_VALUE，Message=calibration，Details=null |
| capacity改为-1 | 同上 |
| 两枚31680的1153改为double.MaxValue | Sum非有限；同上 |
| 1153单位改为120 | EVE_UNIT，Message=module.rigZ/1153，Details=null |
| 1132单位改为106 | EVE_UNIT，Message=ship/1132，Details=null |
| 以上两单位同时错误 | 先module.rigZ/1153 |
| CPU49改为-100或200，加1153或1132单位错 | 对应后续校准EVE_UNIT；Analysis=null |

超限warning的Details完整保留FieldPath=/items、TypeId=587、InstanceId=ship、
ResourceId=calibration、Used400、Limit399、SkillTypeId=null、Dependencies=[ship/1132]；
FitIssue.InstanceId本身为null。不能把它改成Analyze拒绝。
独立公开Compile在400成功、399抛EVE_COMPILE_COVERAGE，不能将两入口混用。

顺序控制只将31680的1153改为9007199254740992、34268的1153改为1，使用三rig：
rigZ(31680)、rigA(34268)、rigM(34268)。原序Sum位模式`4340000000000000`；
反序rigM、rigA、rigZ为`4340000000000001`。两者都保留两个RIG_SIZE及QUANTITY_LIMIT，
对应错误和依赖随原输入次序变化，另有校准超限warning。未裁诊断凑纯成功。
公开校准metric的SourceAttributeKeys/DependencyAttributeKeys在两者中均按名称排序；
它们用于解释，不能反推计算顺序。1153迹线则按实际rig次序另行保存与断言。

## 断言、来源与边界

QualificationReference固定35个Analyze控制及两个Compile入口控制。包含原普通占位/slot31、
纯CPU/PG超限和既有六故障；这些原断言额外与既有证据JSON直接比较，不修改旧期望。
expected.json来自真实公开入口的输出投影：全部Resources、Errors、Warnings、完整Details与
Dependencies、1153迹线及两个校准metric。所有double编码为原始16位十六进制IEEE位串，
包括Used/Capacity/Remaining、诊断数值、迹线基值/结果和metric值；字段集合、null及数组次序均断言。
完整Analyze仍包含hardpoint/group、武器、防御等未迁移项；完整返回保存在探针目录，不删字段。

controls.json标明ALTERED CONTROL，包含完整原/新记录、精确文件/行、派生manifest/subset哈希
和输入哈希。每例重新通过真实T113准入与T114实例准入，测试固定这些哈希及改变字段。
原数据只读；派生manifest/完整输出在.tools保存，不递归提交派生store或原数据副本。
复现入口、实际加载Core、源码SHA与调用窗口见[复现合同](../requests/T137/reproduction.md)。
冻结参考成功仅证明后继同图资源消费者具有可成立的对照，不表示该消费者已实现，
不提升Installation/Resources等Pending，不解除战斗、正式注册及产品验收门控。
