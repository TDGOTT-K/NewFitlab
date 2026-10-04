# 资格资源读取与故障顺序

冻结公开Analyze的CPU/PG控制已实际执行，来源为EveFitting.cs847–863，证据及可复现探针见
evidence/qualification-rule-preflight。原Rifter请求与31原文件不变；六个控制只改变标记的源字段，
重新计算派生manifest并经T113准入。每项记录原/新记录、派生文件哈希及实际公开返回。

原顺序先读取CPU49/48、PG15/11及calibration，再逐资源行检查负值与生成超限warning。
消费者必须保此顺序，不能读取CPU后立刻拒绝负值或提前发布超限warning。
CPU负值与后续PG单位错误同时存在时，公开Analyze返回EVE_UNIT/ship/15；仅CPU负值则
EVE_RESOURCE_VALUE/cpu，仅PG负值则EVE_RESOURCE_VALUE/powergrid。CPU/PG单位错误分别
返回EVE_UNIT/ship/49、EVE_UNIT/ship/15。CPU超限与PG单位错误共存仍为EVE_UNIT/ship/15。
六项Details及Analysis均为null，不能把未成功发布的部分resources/errors/warnings当作参考结果。

资源读取、资格算术fault、规则超限warning是不同结果。新资格消费者保独立有序读取及原来源，
规则诊断完整收集，不因首个槽错误或CPU超限提前退出；用户查询索引/预算/故障前缀不受资格污染。
这项证据不授予完整资源资格、全部Analyze等价或完整同根惰性语义。

复现：用固定SDK构建evidence/qualification-rule-preflight/Probe.csproj，执行其Probe.dll，传入
主工作区绝对路径与未存在的round名。输出位于.tools/qualification-rule-preflight/<round>；
不得覆盖原round1或重建封存oracle。测试fixture程序集须与原证据指纹核对；演进后另记新运行。
既有结果仅归档源码、六控制清单与结果，完整派生store仍留原.tools目录，不复制六份数据入Git。
