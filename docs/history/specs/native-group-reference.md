# 硬点与装备组限制的冻结参考

参考为未修改提交`d45e7547f6daba2a9d94707ac30d85b2e60b59c8`的公开
`Wire.Parse → EveFitting.Analyze`，独立检查公开Compile。仅建立后继消费者的对照，
没有生产规则、Host接入或完整安装/资源资格；五个Pending和战斗、注册、产品门控保持。

## 硬点

冻结EveFitting.cs 814–846在槽容量/rigSize检查后，先launcher marker40/ship101，
后turret marker42/ship102。匹配marker的所有已装模块都计入，包括离线、未激活模块。
同一模块含两个marker时分别计入两类。fitted名称展示按Ordinal排序，不沿输入次序。

ResourceUsage保Id、Unit=count、Used、Capacity、Remaining及WithinCapacity。
超限追加HARDPOINT_LIMIT到Errors，消息保种类、用量、容量和全部已排序名称；
FitIssue.InstanceId=null。Details保FieldPath=/items、原船TypeId、ResourceId、Used、Limit，
Dependencies仅对应ship/101或ship/102；其余字段null。不提前停止后续group检查。
硬点行计算在group之前，完整Analysis.Resources中却在其他资源之后追加；两种顺序不能混用。

## 组限制与顺序

modules按原Items顺序创建，以实际type的groupID分组，组顺序为首次出现顺序，组内保持输入顺序。
每组依次执行：

| 属性 | 读取与计数范围 | 超限错误 |
|---|---|---|
| 1544 | 该组全部已装模块 | QUANTITY_LIMIT |
| 978 | 该组Online=true模块 | ONLINE_GROUP_LIMIT |
| 763 | 该组Active=true模块 | ACTIVE_GROUP_LIMIT |

各范围读取所有成员的最终图属性，取其中正值的最小值作限制；没有正值则不限制。
恰好相等通过，超出才报错；零不限制。不会把离线计入online，亦不会把非active计入active。
Dependencies包含对应范围的全部读取键，不只包含提供正限制的成员；次序保原组内顺序。
消息为`group <groupID>`；FitIssue.InstanceId及Details除Dependencies之外的字段全为null。
无数量取整或正值校正。源码的负值过滤可见，但本固定控制只实测零与正限制。

Active读取基于原请求标志，即使更早已有MODULE_ACTIVE_NOT_APPLICABLE也继续收集规则错误。
固定gyro控制因此依次保留该状态错误和ACTIVE_GROUP_LIMIT，不能把它包装成合法激活。
合法active边界使用原炮/导弹装备，不扩adapter或以样本TypeId定义通用支持。

## 固定公开控制

所有16个控制均真实通过T113数据准入、T114实例准入；Analyze返回完整对象，
StaticCoverageComplete=true，无warning。9例有规则错误，7例无错误，不把准入成功等同规则合法。

| 控制 | 实测结果 |
|---|---|
| 原Rifter、原Caracal | 分别turret3/3、launcher5/5，无错误 |
| three-rig | 两条RIG_SIZE后QUANTITY_LIMIT group1308，全部保留 |
| turret-over-offline | 离线一炮仍3/2，HARDPOINT_LIMIT |
| launcher-over-reversed | 5/4，名称排序不随输入反序 |
| group-exact / group-exceeded | 炮组数量3、在线3、激活2；限制3/3/2通过，2/2/1依次三错 |
| offline-excluded | 三炮中一离线，限制3/2/2通过，数量仍读全部三炮 |
| inactive-excluded | 仅一炮激活，active限制1通过 |
| zero-unlimited | 三炮激活，三个限制0，均通过 |
| multiple-groups及反序 | 炮组55三错、gyro组59两错；反序改变组顺序及组内依赖 |
| multiple-diagnostics | 槽31错误→launcher超限→turret超限→组数量/在线/激活三错 |
| gyro-active-rejection | 状态错误→group59激活超限，Details/null完整保留 |
| launcher-group-exact / exceeded | 五launcher全激活，三个限制5通过，4依次三错 |

除原两例外明确标ALTERED CONTROL。three-rig沿已有输入派生；其他只改变记录列出的限制、
请求名称/状态/次序/数量，双marker例仅给原炮追加40并保原42。原31文件和原请求不改。
多诊断例合法进入公开Analyze，不是Compile合法配装，也不掩去其他错误凑成功。
独立Compile对group-exact成功并导出图，对group-exceeded精确抛EVE_COMPILE_COVERAGE，
Message及Details=null均固定。不是从Analyze返回对象推断Compile结果。

## 投影与来源

共同投影保全部Resources、Errors、Warnings、StaticCoverageComplete及AnalyzeFailure。
所有double（含资源行、Details及完整DogmaTrace）编码原始64位；测试逐字段集合、数组次序、
null和位串精确比较，不计算期望公式、不自动更新期望。完整Analysis另留探针输出。

Sources保两种硬点fitted顺序、实际输入group顺序、各组1544/978/763读取键与完整对应迹线。
RuleReadOrder是按已核源码及本次真实准入实例得到的规则调用计划，不是动态事件流；
公开DogmaEvaluator.Traces()在202行按名称排序，不能证明首次求值或缓存命中顺序。
规则前可能已有其他投影读取，不能从本子参考推断完整Analyze首故障或全图惰性等价。

来源窗口、真实Core身份、完整派生记录/哈希、封存和重现入口见
[复现合同](../requests/T139/reproduction.md)。这些控制证明有限参考可成立，不表示新消费者已实现。
