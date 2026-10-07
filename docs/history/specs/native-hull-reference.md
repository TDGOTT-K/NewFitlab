# 原始显式舰体安装限制公开参考

HullReference只建立冻结公开入口的可执行参考，不实现生产安装规则、不创建资格根。
载体固定为原Rifter请求的587/group25与无charge的520/gyro1（原items索引3）。
不消费T144/T145产物；数据和实例使用稳定T113/T114真实公开准入。

## 实测边界

18个控制全部取得Data和Plan，实际执行公开Analyze，未绕过准入、未自行构造Plan。
只在原520显式属性后追加现有1298/1302；定义仅有有限改名或单位控制，
offline只改变gyro1的online字段。原模块、技能、弹药、效果与其它记录保持。

| 控制 | 实际公开结果 |
|---|---|
| 原无规则、group25、type587、改名fitsToShipType且587、group26或type587 | 完整Analysis，Errors为空 |
| group26、type621、改名fitsToShipType且621、两者全不匹配 | 完整Analysis，HULL_RESTRICTION |
| 全不匹配且offline、反转追加两规则顺序 | 完整Analysis，HULL_RESTRICTION |
| 0、-1、25.5、2147483648、group错单位、先匹配后非法、type错单位 | Analysis=null，HULL_RESTRICTION_SOURCE |

改名是ALTERED CONTROL，不表示原SDE已有fitsToShipType名称。单位控制只交换现有115/116。
例中合法规则按OR匹配船type/group，无规则允许；模块离线不能绕过限制。
前一规则匹配、后一规则非法仍抛来源异常，不能提前按首个匹配成功。
这些事实只覆盖列出的控制，不证明完整Analyze首故障或完整安装资格。

HULL_RESTRICTION保完整Code/Message/InstanceId/Details，FieldPath为/items/3/typeId，
TypeId=520、InstanceId=gyro1。Dependencies按Ordinal排序，反转追加规则不反转错误依赖顺序。
来源异常保Code/Message/Details/Issues四字段，后两项实际均null；不把异常改成Analysis错误。
完整Analysis的所有字段、Resources、并存诊断、数组顺序和null均参与比较，不裁成安装投影。

公开Compile独立重新运行：原无规则成功且ExportGraph有Snapshot；group26不匹配失败，
Code=EVE_COMPILE_COVERAGE，Details/Issues均null且无Snapshot，不从Analyze推断Compile。

## 身份和来源

原始31文件逐一核长度/SHA256/Git blob；每控制保完整派生31文件、manifest/subset/input及
sourceManifest身份、原新记录和行号、独立SdeStore、公开原返回。原输入与原文件只读。
StaticDataFixture.Seal会重新序列化派生provenance/manifest；因此无规则控制也记录原/派生
manifest身份，不能把派生manifest当作原manifest；原JSONL未改。

来源另保定义Name/Unit/完整记录，模块全部原始显式值、Origin及记录来源，船type/group完整来源。
它们是来源证据，不是动态执行trace。原始数值、实例值和公开double按IEEE64位比较。
raw Core与实际加载Core分别核SHA，直接冻结源码SHA/窗口见identity及复现说明。

Probe拒绝覆盖输出目录；固定期望只能机械取已确认的公开输出，测试不更新期望。
严格比较器核字段集合、数组顺序、null、原始数字位及公开十六进制double位，并有有限破坏反例。
完整原输出、store、31副本、Seal与验证回执只留工作树，不作为源码提交。

## 保持的责任边界

本卡不接Host、不改生产/公共夹具/旧参考，不引入group589、mutation、特殊舰体或新adapter。
Effects、ChargeCompatibility、ActivationApplicability、Installation、Resources五Pending保持。
技能诊断主路径、完整首故障、兼容、校准提交/部署、战斗、正式注册与产品验收门控独立保持。
