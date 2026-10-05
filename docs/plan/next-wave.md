# 当前施工方向与恢复断点

用户已明确恢复正式派工，execution_enabled=true；原树、原request、捕获和失败保留。
持续主控goal、自动唤醒与执行者按WORKFLOW和board实际断点继续；已接受T150至T170不重派，
当前推进T173默认Scope5、T174独立机库参考与T175核心，不重做连接、不恢复T126。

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

T150至T172的实际接受与原验证记录保留在board、Git及evidence；current须由board核验。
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

## 当前稳定产物与后继

真实Sol/high恢复、消息/权限/提交返回已核；T150至T172已正式接受，完成卡不重派。
原工作树、请求、提交、退出、捕获与失败保持；完成卡标historical，不因证据过期重派。
T158原Scope2最终武器、T161有限Scope3 flight与T162局部reload继续保持旧行为。
T163/T164底层、T165同session条件桥梁、T166原PairPlan静态前提及T167完整Scope4尾部均已接受。
T166/T167按combined-final-acceptance同事务闭合，原pin/逐卡/候选门控不变。
历史稳定组合3071/3071（三实际TRX10/2880/181）；不用历史通过替代当前源码证据。

Scope4沿同一图/session逐pair final→flight→静态前提→最终56→选中三读各即时unit→
原reload→最后DPS→下一pair。不读跳过根，不以库存冒充trace，不预热128层缓存，
PlanOrdinal与实际ReadIndex分开，q/user独立，原Scope0至3保持；默认Host按T169消费此scope。
T168完整六例混合参考f66b3e8d已按board1223具体批准、完整机械发布并正式接受。
四成功/两精确拒绝、816输入/3648成员、80字段、全部来源/历史身份/原64位保持，不重捕获。
原T157/T159/T160参考及失败身份继续保留，不强迫原版拒绝样本成功。

1. T169默认Scope4与T170完整普通JSON已接受，原显式v1/Scope0至3保持；固定candidate/
   工作树/失败身份保留。旧交错控制沿原图Begin/Consume/Complete，全部实质断言保持。
2. T171按ordinary-static-files-contract接五路径本地只读Files/CLI，严格queries-only，原错误/
   退出/完整字节与真实link保护保持。自然成功和原弹药拒绝已实际验证公开Host+T170可达，
   消费169/170固定产物，T171已接受。
3. T172最窄Scope5按ordinary-empty-drone-resource-suffix施工；T170接受已闭合共享pin。
   仅全部武器尾部后同session消费空drones三资源，不切默认Host；与T171分域并行。
   T172已接受，main默认入口仍Scope4；Scope5等待默认闭环验收。
4. T173沿同一共同Prepare单行接Scope5，并完成必要旧结构迁移及Host/JSON/Files/CLI真实验证。
   171/172已接受；T173固定返回待主控评审，原launch pin及38-owner闭包保持。
   存盘失败与恢复身份见storage-recovery，不以定向候选放开产品/数值门控。

T174独立两-Link Capture冻结空drones后段九例，按ordinary-empty-drone-bay-reference封完整
编译/第三方/运行身份并经具体manifest批准；prior不追认，参考与T173并行。
Scope6生产按ordinary-empty-drone-bay-contract沿原图/session接范围与Bay、默认Host及输出；
共同Prepare须消费T173停止写入后的固定提交，不竞争在途文件。非空drones等门控保持。

T175隔离实现Scope6 planner、同session Bay与条件JSON，消费19 accepted provider的63范围；
与T173/T174写域不交叉，不等两者评审才能开发。因其改变T172共享pin，T175的main集成/
候选发布须在T173正式接受后。T176消费T173固定产物、T175稳定产物与具体获批接受的T174，
接默认共同Prepare及两模式/完整输出/Files/CLI九例；最终175+176真实生产链组合验收。
不把裸producer称默认产品，不将兄弟任务175+173组合用来绕过173原pin。

按WORKFLOW保持生产连续；固定未接受候选仅推进一层。独立模块/测试先做，共享Host
接点统一处理；主控审查顺序不是施工依赖，真实接口缺口有界修正，不制造填槽卡。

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
