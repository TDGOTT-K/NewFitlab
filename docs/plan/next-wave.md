# 当前施工方向与恢复断点

用户已明确恢复正式派工，execution_enabled=true，T158/T159原树、原request、捕获和失败保留。
持续主控goal、自动唤醒与执行者按新协议恢复；从WORKFLOW与board
实际断点继续，不重做首批连接、不恢复T126、不重新派已经完成的历史卡。

## 产品方向

第一条真实闭环是普通配装输入 → 数据与实例 → 自动效果应用 → 同一图求值 → 数值与解释。
已有普通自动计算/直接解释，有限安装、槽/尺寸、CPU/PG/校准、硬点/group、原始常规弹药
检查，以及原技能诊断和舰体allowlist冷检查。它们复用原Plan/应用/图/session，不另起计算器。
完整资格、兼容、技能adapter、五Pending、性能/跨平台和完整产品仍有缺口。
T201–T205/T110、战斗纵切、正式注册、大规模迁移及产品门控保持。

施工方式按docs/WORKFLOW.md：实现与测试并行，固定候选允许下一层开发；执行者定向检查
后尽早提交，主控对稳定组合完整验收。consumes绑定实际产物/规则，普通治理文档变更不再
要求反复刷新上游accept。没有consumes的旧卡仍严格门控，不静默放开未知依赖。

## 已有基线与证据边界

T150/T151/T152、T153/T154、T155/T156/T157已由主控集成并接受，实际接受记录保留在board。
最后产品基线31f2bb包含2358/2358数值断言（三TRX10/2205/143）、零警告构建及166项工具
回归；这不是升级后自动current。当前工具/构建/交接证据由board核验，旧数值证据原样保留。
1081份原始/补丁参考未重建。historical只停止重派，不代表当前产品验证通过。

| 能力 | 已有接法与当前材料 |
|---|---|
| 普通自动效果/来源 | 原可信展开与同图编译；architecture-realignment、native-explicit-graph |
| 有序资格根与缓存 | qualified-root-consumption；原根前缀/同session按序读，最后才发布用户值 |
| 安装/资源/group | 原有限资格沿Host直接消费，完整来源与warnings/拒绝保留 |
| 原始charge | 原配对结果共享group/size检查；native-ordinary-charge-validation/host |
| 舰体与技能 | 原应用绑定T150冷检查和原Plan.Diagnostics；无第二套准入/服务 |
| 武器原始来源T156 | 原ChargeValidation追加Scope1，Host仅一次调用，17个原产物保持 |
| 最终武器参考T157 | 五例完整公开参考已冻结，23个原产物；只证明限定参考，不等于生产消费 |
| 工具生命周期 | Windows Job整树、默认禁SDK节点复用；WORKFLOW与native-sdk-tree-lifetime |

旧参考与集成细节按对应spec/request及Git定向溯源，不要求每次重新阅读T127以来全部历史。
T126失败候选仍保留在原树，样本签名表与不成立的全图合同不得复活。

## 恢复后的实际工作

1. 从board coordinator/inbox读取当前游标；T158/T159旧执行进程已停止，原树均已协议2恢复。
   原request/退出/失败保持；实际运行与返回由board及真实进程核验，不能凭文档认定完成。
2. T158原24产物已精确集成并正式接受；当前组合2446/2446、零警告构建与256工具回归通过。
   原pilot故障控制补真实参数前提并保独立Scope1边界，原失败/冻结/断言保持；见
   final-weapon-pilot-fault-boundary。不重新派卡，current仍由board核对。
3. T159原37产物已精确集成并正式接受，组合2377/2377及零警告构建/交接通过。
   保round1/2/3及已知身份缺口、六获批原字节与历史副本，不因新工具/测试重编重捕获或追认。
   T160完整round2 manifest323b294d已按board1158具体批准，完整原件/身份/来源审计通过；
   获批完整参考已机械发布，3721原件已精确集成，11消费者主线定向通过；
   已正式accept并标historical；最新稳定组合2626/2626、280工具及零警告构建/交接通过，
   原树/捕获/失败保持，不重捕获或追认首失败。current由board核对。
4. T158/T161/T162均已正式接受；T161已实施同pair final/read接点和有限Scope3 flight，
   冷规划/消费按pair final→flight拼接，保Scope0/1/2全部旧行为，不切换普通Host默认入口。
   T162已实现typed final和三实际read的局部reload数值规则，保原decimal/IEEE顺序；
   稳定组合2555/2555、零警告构建、277工具与交接通过，current由board核对。契约见
   ordinary-weapon-flight-qualification与ordinary-weapon-reload-projection。
   原完整顺序仍为每pair final→flight→crystal/reload→DPS，再下一pair；两卡不是完整尾部。
   T160按ordinary-weapon-reload-reference正式捕获并精确集成，预检不可冻结，不消费T158/T159。
5. 真正普通reload Host接线尚缺最终56分支的条件根桥梁：T163实施Kernel内部首次初始化/
   实际trace，T164实施Dogma唯一物理布局/实际根游标，两者不消费flight/reload新接口，
   两卡原件已精确集成并正式接受，主线104/56定向与组合2626/2626通过。
   T165按conditional-admission-root-session消费两底层与T136/T138原接点，
   实现独立q/user游标、一deferred state及最终56实际选择；不接普通业务或Host。
   T165与T166原件已逐包亲审、精确集成并发布固定开发候选；原树exit0与191/350实际断言、
   主线120定向已核，完整组合接受仍待闭合。T166独立实现原PairPlan的group及
   显式38/161静态前提，冷不全配装拒绝、不决定最终56；按ordinary-weapon-tail-sequencing
   与T165并行，不等Admission接线才补业务规则。T167消费固定候选和原final/flight/reload，
   新Scope4沿原逐pair完整尾部，不切Host；合同ordinary-weapon-complete-tail。六例真实混合
   公开资格已实测四成功/两拒绝，独立正式参考T168完整f66b3e8d已按1223批准机械发布。
   T167原18件已亲审/独立Sol核并精确集成、原311与主线55定向通过；T168原3677件也已
   逐包亲审、精确集成，全部来源/历史身份及原17消费者断言已核。正式组合接受待闭合，
   不冻结预检、不以前述定向或参考代替完整验收。普通Host后继接线按稳定实际API准备。
   不读取未选尾部、不被该尾部unsupported截断后pair、
   不预热128层缓存。原线性session只有固定前缀，单加Skip不成立；普通工程缺口由主控
   有界修正，不raw56预选、不无条件读取或新增第二图/程序，也不改变旧Scope0/1/2。

主控审定共享接口并由T161精确写域单一实施，最终公共接线仍由主控串行集成；T162不写共享
文件。条件根底层已接受，Admission条件接线与完整尾部已集成、待组合接受。Host后继须按真实
产物依赖、参考与原读序拆分，不把T161的有限范围或T162的局部规则冒充普通配装完整换弹。

主控优先让生产保持连续。可以提前消费固定候选，候选未接受时只推进一层；不要以“主控还在
审查”取代真实依赖，也不要为了填满槽不断新增参考调查而推迟生产。共享Host接线由主控
统一处理，独立模块/测试可先写。有真实接口缺口时主控及时落实必要桥接，不把架构工作推给用户。

上游规则变化按dependency-change登记路径，只停实际受影响链。保留工人提交，修复先落main，
再rebase原工人提交、处理冲突、关闭修复并recover/resume；新base区分上游修复与工人产物。
参考新工具只适用于后继新卡，见reference-bundle-contract；测试修改不改变历史捕获身份。

## 验收与报告

current证据、已实现范围、已接受历史和产品缺口分别表达。原64位、字段/null、来源顺序、
完整图/全部根、实际断言与故障先后不裁；库存不能冒充执行trace，局部样本不冒充全局等价。
普通局部错误自行有因修复；同类基础故障重复出现集中修工具，不让每个工人重复绕路。
原失败/旧树不删除，旧预算身份不改写。当前完整dotnet预算900秒，产品tick指标不变。

按需board throughput查看最近窗口的生产/参考/工具进程分钟、并发、验证等待和评审积压；
它不等于写码时长或产品完成率。日常以有界coordinator/inbox/review-packet和短断点接手。
