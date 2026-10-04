# 原始显式舰体安装限制公开参考

普通安装尚未消费冻结EveHullInstallation的源声明allowlist。T147只建立可执行参考，
消费稳定T113/T114与已有公开捕获链；与T144/T145无产物依赖或写入交叉，不改生产。
不是T141同组装备数量规则，不创建图资格根，不引入group589、mutation或新装备adapter。

## 直接来源和比较对象

冻结Dogma/EveHullInstallation.cs全文1–27，SHA256
`1dbbc117772e0b3f5a7230459a69906a471639c69470b78e31b6f057342c3592`。
EveFitting313–377、1033–1055说明逐模块检查与显式Attributes来源；公开Analyze/Compile入口
及FitIssue/异常契约可自主有界补读，记录窗口、SHA及理由，不逐方法审批。

Rules按定义名称识别canFitShipGroup*、canFitShipType*和精确fitsToShipType；单位115/116，
显式值须正Int32整数。先验证全部规则再OR匹配船TypeId/GroupId；无规则允许。
Check只消费原module显式Attributes与definitions，不消费默认值或最终图值。
失败Details包含原请求index/type/id及Ordinal排序的Dependencies。以上是源码事实，
实际成功/拒绝、完整错误/异常/数值与Compile资格必须真实公开运行后才能冻结。

## 首轮有界控制

从原Rifter请求与31文件派生，不改原文件/旧期望。唯一无charge的520/gyro1作为载体，
原typeDogma第18行可追加1298/1302；定义在dogmaAttributes412/416，单位115/116已存在。
船587/group25；621/group26只作不匹配值，不更换船或装备。

最多18distinct Analyze控制：原无规则；group25/26与type587/621各正负对照；
把1302定义仅改名fitsToShipType的正负对照；group不匹配+type匹配OR；两规则均不匹配；
该不匹配模块仅离线；显式0、负1、分数、Int32上界+1、group错单位；
前一条匹配且后一条值非法；type错单位；两合法非匹配规则反转显式输入顺序。
派生改名明确ALTERED CONTROL，不能说现成SDE含该名称。反转控制只反转追加规则，
不重排原模块或改其原属性。原gyro的状态/效果/请求技能/弹药和其它31记录保持。

先实跑并报T113/T114及旧入口实际结果，再由主控确认成立的冻结范围。若准入拒绝，
保真实错误/no Data或Plan且标PublicAnalyzeExecuted=false，不强迫成功、不伪造旧返回。
本卡不授权用派生SdeStore绕过数据/实例准入；需要独立入口时先给有界工程请求。
最多一次有因触达调整，保原轮次；不因未知结果扩大族或补全裸数据。
原无规则及group不匹配各增加独立公开Compile观察，保完整异常四字段、Issues及有无Snapshot，
不从Analyze推算Compile。是否成功是实测结果，不预设。

首轮18控制已实测T113/T114全部成功；主控亲读Capture/Cases/Sources/check_capture，
独核558派生文件长度/SHA/blob、允许追加/改名/单位的精确记录形状、原新请求、完整源
记录/位值及原raw-loaded Core身份。原样/group/type/改名匹配与OR五项无Errors；
六非匹配（含offline/反转）保完整HULL_RESTRICTION及Details/Ordinal Dependencies；
七非法源均HULL_RESTRICTION_SOURCE，完整异常四字段/null Analysis保持。
两个独立Compile原样成功有Snapshot，group非匹配EVE_COMPILE_COVERAGE/no Snapshot。
可机械冻结完整原actual/control/sources/identity及两Compile，不裁11份Analysis或自算期望。
没有准入拒绝分支需要触达调整，不由这个批准授予生产消费者或完整资格。

## 捕获与冻结

可复用ChargeCases原请求/ChargeCapture.Control及既有EffectFixture、CalibrationCapture.Options；
新增独立捕获与局部派生工具，不修改公共夹具/旧捕获。测试项目内公开Capture供独立Probe调用。
每轮拒绝覆盖既有输出，保存input、完整manifest、31派生文件/store、changes原新记录/文件/行、
actual完整公开Analysis或Code/Message/Details/Issues/null及两个Compile实际返回。
完整Hull来源额外保定义Name/Unit、模块原始显式值及Origin、船Type/Group来源；
来源不是动态执行trace，原始double和公开数值均IEEE64位，不自算期望。

核原31文件长度/SHA/Git blob，原/派生manifest/subset/input/sourceManifest身份、
实际raw/loaded Core相同及直接源SHA。新期望只机械冻结公开原输出；字段集合/null/数组序保持，
不裁并存诊断、Resources或其余Analysis。大JSON按控制键解析，机器来源与重复内容单独核。
测试只读固定期望，不能更新。加入有限比较器破坏反例证明漏字段、顺序、null、值位不能误过。

只写独立HullReference测试目录、native-hull-reference规格及requests/T147。
不提交store/31副本/生成evidence；原输出和失败保工作树。首次Seal在数字前，后续仅Check。
固定SDK/锁/源/audit；完整build180/dotnet600/handoff60经唯一窗口明确授权。
技能诊断进入主路径、完整首故障、五Pending/兼容/战斗/注册/产品门控仍独立保持。
