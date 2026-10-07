# 普通常规武器弹药配对冻结参考

参考只覆盖原Rifter的484/178与Caracal的501/209及下述派生控制。
冻结提交为`d45e7547f6daba2a9d94707ac30d85b2e60b59c8`，公开入口为
`Wire.Parse → EveFitting.Analyze`，禁用分析缓存；两个Compile另行真实调用。
测试不实现生产配对规则，不修改Host或原期望，不授予其他武器/弹药族资格。

## 实际边界

EveFitting逐原Items建立module/charge与OtherId后，常规武器进入EveWeaponBaseline。
这一步不以Online为条件，发生在效果应用和后续CPU资源读取之前。
该入口从原始SdeStore读取配对数据，不能用效果应用后的图值替代，也不是新增资格图根。
裸武器入口仍会读取周期及伤害等后续数据；本参考不将配对通过等同整个Analyze成功。

允许组按604、605、606、609、610顺序，只处理模块typeDogma中显式存在的字段。
每个已存在字段通过SdeStore.Attribute读取，先核unitID=115，再核非负，然后比较弹药group。
没有显式字段时不使用定义默认值填充。常规炮另读模块和弹药128，单位117，数值直接比较。
这里的顺序来自已封存源码；下表才是本次实际公开入口证据，未测的字段组合不宣称已覆盖。

| 控制 | T113/T114 | 公开Analyze实际结果 |
|---|---|---|
| rifter-original、caracal-original | 均通过 | 成功，完整资源保留，Errors/Warnings空 |
| rifter-cross、caracal-cross | 均通过 | EVE_CHARGE_INCOMPATIBLE |
| offline-cross | 均通过 | EVE_CHARGE_INCOMPATIBLE，离线仍检查 |
| size-mismatch：原炮弹128改2 | 均通过 | EVE_CHARGE_SIZE；原Rifter为尺寸匹配正例 |
| explicit-second-group：原604移到已有605 | 均通过 | 成功，Errors/Warnings空 |
| group-unit：604单位改117 | 均通过 | EVE_UNIT，attribute 604 expected SDE unit 115. |
| group-negative：604值改-1 | 均通过 | EVE_VALUE，attribute 604 must be nonnegative. |
| group-missing：移除所有显式允许组 | 均通过 | EVE_CHARGE_INCOMPATIBLE |
| pair-before-cpu：交叉装载且49单位改107 | 均通过 | EVE_CHARGE_INCOMPATIBLE |
| cpu-alone：仅49单位改107 | 均通过 | EVE_UNIT，ship/49 |
| explicit-last-group：原604移610 | T113拒绝，T114未执行 | 未调用Analyze，不伪造旧引擎结果 |

最后一例原封存数据缺610定义，真实错误为MissingReference：
`tests/fixtures/eve-static-3503375/typeDogma.jsonl`第15行，
`dogmaAttributes[18].attributeID`，Id=484，Detail=`Missing dogmaAttributes/610`。
保留无Data/Plan边界，不添加610定义使其强行成功；它不是替代允许组成功证据。
主控决定736限定补充已有605正例，独立保存其输出及期望，不覆盖原轮次。

12个实际公开Analyze控制中3成功、9异常；另有1个T113拒绝控制。
9个Analyze异常均完整保Code/Message/Details/Issues，Details/Issues及Analysis均为null。
不会为失败补造资源、诊断或图。CPU单独对照与组合故障证明这两个固定故障的先后，
不承诺其他机制的完整首故障等价。
两个独立Compile为原Rifter成功（有ExportGraph），交叉Rifter直接
EVE_CHARGE_INCOMPATIBLE（无Snapshot），不是从Analyze推导的编译资格。

## 投影与来源

成功投影保全部Resources、Errors、Warnings和StaticCoverageComplete；完整未筛选公开Analysis
留在探针输出。配对来源保模块/弹药原数组顺序、类型/组/类别/Online、原始SdeValue、
T114实例值及Origin。来源按完整文件身份（路径/长度/SHA/Git blob）、记录ID/行号绑定；
不在每个数值旁重复整条SDE记录。所有double统一十六进制64位，不用容差。

每个派生控制标ALTERED CONTROL，保存完整原/新请求及改动记录、精确文件/行、
原manifest、派生manifest/subset/input/sourceManifest哈希，以及真实准入状态与错误。
原请求字节SHA单独保存，派生请求哈希不假装等于原文件字节哈希。
所有31原文件逐长度/SHA/Git blob核查；真实加载Core及四个冻结源码文件SHA固定断言。
SourceManifest=null表示未形成实例计划，不表示可以填入猜测身份。

`ChargeReferenceTests`只读expected/controls/identity及独立alternate期望，不能自动更新。
期望来自公开入口原返回及其机械投影，不含自写期望计算器；字段集合、数组顺序、null与来源
精确比较。原文件/旧比较器/冻结期望不改，详见`docs/requests/T142/reproduction.md`。

Effects、ChargeCompatibility、ActivationApplicability、Installation、Resources五Pending保持。
这份参考不启用新弹药业务规则，不覆盖beam/晶体/Vorton/bomb/defender/脚本等特殊族，
不表示完整配装产品、战斗纵切或正式注册已验收。
