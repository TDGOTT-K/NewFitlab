# 开发、验证与接手入口

本页是当前工程操作规则，替代旧卡的人工数字窗口、逐方法审批、每卡全套后才能提交、
以及依赖必须正式accept才能开工的顺序要求。产品规则、冻结旧行为、写域与最终验收标准不变。
用户已批准正式 AO 切换与当前接入包自动施工。AO负责新派工、消息与恢复；旧board自动派工、
旧持续goal与newfitlab旧自动唤醒保持停用，不同时运行两套派工。

## 保持生产连续推进

主控按 COORDINATOR.md 自主安排后继工作、分工与并行规模，结合依赖、测试积压和机器容量
判断推进节奏。生产实现与独立验证围绕固定版本交接，稳定产物可同时供测试和后继开发消费。
生产者交付实现与最小编译结果；独立测试者从规格和冻结 oracle 建立断言，核对生产、测试及
组合提交。失败与复现直接反馈生产者，简短结论和证据送主控；修复产生新版本并保留原失败。
具体阅读、检查和协调顺序按任务需要选择。主控主动准备可推进的后继，并对真实阻塞作判断。

## 开发检查与完整验收分开

```powershell
python scripts/board.py dev-build src/NEngine.Admission/NEngine.Admission.csproj
python scripts/board.py dev-test tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj --filter FullyQualifiedName~WeaponSourceValidation
python scripts/board.py probe --timeout 60 -- python tools/check_source.py
```

dev-build/dev-test由Python产生独立argv，避免PowerShell拆分-m:1等参数。只接受单项目，
测试必须非空filter、实际执行、零失败/跳过，最多120秒；回执在artifacts/probes。
它们记录源码前后快照、日志/TRX哈希，新增删除源码/锁也使证据失效；治理md不使其失效。
指纹是保守源码范围，不是按方法推断影响。两者acceptance_evidence=false，不能正式accept。
普通probe保留用于来源调查及小工具；旧probe没有源码证明，不能替代候选检查点。

生产最小编译后即可提交稳定候选，报告产物、固定SHA、开发回执、缺口与下一步。
独立测试完成定向检查并保存原始输出；旧卡suites定义最终接受要求，不是生产提交前置条件。
代码细审委派Sol专项审查，主控核短结论并串行集成，及时对稳定组合运行必要完整套件后accept；
不无限攒包等所有支线结束，也不因某卡早返回就阻断其他施工。工具变更加tooling，
纯治理文档仅handoff。完整数值/来源/逐位/零跳过要求保持，失败先定位再有因复验。

后继合法扩展共享文件使逐卡pin校验互相等待时，可用accept-batch在一个最终事务中共同闭合
已评审、精确集成的稳定组合。原pin/单卡/candidate门控不变；完整当前证据与逐项变更归属
规则见combined-final-acceptance，不先释放中间接受状态，不把组合审计记录变成开发许可。

verify自动排队：build/dotnet/tooling占共同Git目录重槽，handoff/oracle走轻通道；
同树互斥，跨树轻检查可并行。等待和执行时间分开；这是资源互斥，不是FIFO或产品许可。
Windows进程原子绑定Job，整树结束才释放；超时/取消整树清理，原失败保留。
其他平台原进程组路径不冒充Windows整树验收。正常prepare/probe不向主控申请数字窗口。
JSON状态回执在Windows读句柄短暂阻止原子替换时有限重试，持续拒绝仍失败并保原新字节；
规则及真实读句柄回归见atomic-receipt-sharing，不把状态写入失败当作构建或测试通过。

## 固定候选与风险判断

任务的depends保留真实依赖；新增consumes逐依赖声明消费的代码/接口/规则路径及allow_candidate。
路径属于上游写域，必须覆盖真实消费契约；不能故意只列几个样本而隐去共享行为。
主控按角色同步任务卡与机器写域，不让执行者自行越界；旧launch/claim与逐helper owner
门控不接回AO生产路线，旧request、来源闭包与失败原样保留供验收溯源。

已接受产物的这些路径与当时Git对象相同，就可以开发；计划文档更新或无关全局证据过期
不再要求重新accept上游。正式证据仍如实stale，开发许可不伪装当前产品验证。
每次交包固定实际依赖提交、路径及Git对象，不消费变化中的上游树。Sol按接口稳定性、
错误影响、测试积压、可复用成果与返工成本决定是否继续依赖未接受候选，不固定层数或包数。
决定简记依据与停止条件；推测开发不等于正式接受，最终accept仍须闭合真实依赖和完整证据。
同一写域的同时写者仍互斥；共享接线由主控串行集成，不能只凭无文件冲突判断语义兼容。

## 上游出问题时局部停工

接口、单位、顺序或其他实际消费规则变化时，Sol先核实际依赖与影响路径，只暂停或回撤
受影响部分，独立工作和可复用成果继续；实现内修复不改合同则保留后续固定版本成果。
重大未知影响先暂停实际受影响工作。模型决定语义影响，程序只做消息、版本、进程与证据操作。
恢复先核真实进程退出、保提交与未提交文件，再固定新基线和依赖版本，不修改旧request、
exit、捕获或失败。旧产品合同/套件变化须明确处理，不能借恢复扩大权限或追认旧证据current。
来源纯增补仍保旧inputs、asset selector、suite、command、预算及原断言，完整来源资格不降低。

## 环境与参考不重复审批

AO 不自动运行旧 board launch 预检。生产/测试执行前在各自工作树显式使用
`python scripts/board.py prepare` 校验固定 SDK10.0.401、原生 locked restore、仓库共享包缓存与所需
raw/patched参考；失败留原始 preflight/restore 日志并停止受影响施工，不改锁/audit/TLS。
默认禁MSBuild节点复用；已有树用board prepare，新Probe用prepare --project 相对路径。
与已审定模板完全同依赖图的Probe项目/锁可按完整内容机械核对后自主prepare，换行差异如实记，
不逐份等待主控再批；新增包/版本/构建行为才审查。库包来源、版本、contentHash不能忽略。
同仓库工作树通过 Git common-dir 定位共享 NuGet 包，HTTP 缓存与构建输出仍在各工作树。
已回收重复缓存的旧树再次使用前运行 prepare，重新绑定共享包；历史回执及旧失败保持原样。
验证输出中的重复数据可保存为带哈希与身份的无损引用，须有完整还原检查；数值断言和原始
公开参考输出保持。大型验证先用代表性单例测量存储量，再按案例数量与余量安排运行规模。
成功prepare的环境receipt已是完整参考封存基线，probe自动前后核验；新工作不再重复建立
T127专用Seal。旧捕获的原封存链继续保留，不回写历史。

本机Store版pwsh在原子Job启动时实际拒绝创建进程；仓库.tools/pwsh-portable保存同一已安装
7.6.6发行目录的独立副本，原pwsh.exe哈希相同。完整suite在子进程环境优先选该副本，
WindowsJob按该环境PATH解析实际可执行文件，回执保存实际路径；不改用户全局PATH或原套件。
新机器需提供能正常受Job管理的独立PowerShell，缺失不能把启动失败当测试通过；SDK/锁仍固定。
启动异常也生成失败result.json，旧缺回执启动失败不补写成新结果。

参考新工具见reference-bundle-contract：捕获依赖/实际运行身份与消费者测试分离，
候选保存完整原字节/历史DLL/PDB；改测试不重新捕获，只改真实捕获输入才失效。
独立主控一次审查指定manifest SHA后机械发布，完整字段/64位/null/来源顺序不裁。
旧T157/T159保持原合同和字节，不能用新工具追认旧身份；不要为了套新工具重做已有参考。
历史源码例外仅识别ReloadReference、MixedTailReference、EmptyDroneBayReference的Approved/.bundle，
逐根核完整manifest/批准目标/所有历史成员；任一损坏不给任何源码例外，邻接目录仍走原门控。
精确入口不批准预检或未审候选；新机库参考必须另经具体manifest审查批准。

## 清醒接手与度量

日常读AO队列、短交接与证据入口并保存短断点，不反复全板status；旧board coordinator/
review-packet仅作旧状态与证据溯源。完整来源/pin仍须保存，摘要不代替来源或接受。
交接来源单次读取见handoff-source-read-snapshot：名称共享不缓存准入，catalog仅本次共用来源
digest；下一响应和独立指纹仍实际读字节，所有完整来源/产物/链接/同mtime门槛保持。
大产物集的Git对象核验使用固定argv及完整literal筛选，见integration-large-paths；不裁集成文件。
AO短断点说明可开发路径与真实阻塞，无生产工作时优先解阻，不继续造无用参考卡。
观察生产等待、测试积压、修复token与消息开销；旧board throughput只用于旧运行溯源。
运行分钟不是写码分钟，旧回执近似时间/未知结果显式标注，不把行数/测试数换算产品完成率。
重复流程错误集中修公共入口；普通失败一条短回执即可，不每个长行/参数错误都开审批包。
同类基础故障复发两次升级集中修复；旧卡“最多两轮”不把互不相关的常规修正累计成停工额度。

## 机器门控适配边界

任务卡与tasks.json的角色写域、outputs/read/suites须同步；旧调度门控保持关闭，产品suite不缩减。
新AO固定测试树与既有verify重槽、旧交付登记/accept兼容性须先在隔离副本实测；未实测不称接通，
禁止直接写SQLite伪造接受。现有共同Git重槽直接复用，不外套同锁。旧门控源码未因本文自动改变。

ao_delivery对显式enrolled reference使用tasks.json的ao_reference窄角色策略；producer键仅传输
真实来源owner/session，独立Consumer从该固定来源提交起步。完整Git归属不使用展示截断。
三份已批准发布控制文件SHA、真实独立decision及全部历史成员保持；不重捕获或自动批准。
旧released行仅在主控精确固定完整digest且无hold时事务迁移为新epoch submitted，整行保留。
其他旧状态或不同交包仍拒绝；实际包仍须DB副本演练，最终接受沿用现有完整证据与accept-batch。

交包可另给evidence_head：须为已测试head的真实后继，仅自身testing/内非配置md/json证据。
production/test/head继续绑定实际执行代码与原回执；旧验证树不能移动，失败不能变通过。
登记artifact head为evidence_head，保tested_head；所有最终输出/集成仍核真实完整对象，
candidate依赖同时记录artifact与tested身份。不允许证据提交改源码、输入、锁或其他角色。
reference实际执行HEAD若在test_head之后包含原失败证据，同样按窄证据差分/真实祖先核，
另存pretest_evidence；独立代码pin、真实执行pin与最终证据pin分别保留，不捏造执行身份。
tooling完整套件预算600秒，容纳现有391个真实Git/SQLite/进程树用例与正常调度波动；
390用例实际439.534秒，450秒旧窗口在新增闭包用例末段超时，失败回执完整保留。
只调整工具完整运行窗口，原command/minimum/全部断言/零跳过及dotnet900秒预算保持。

固定组合可显式enroll ao_roles/ao_composition：身份、原独立test delta、只读上游delta和
逐provider实际消费base均由主控固定，普通write不扩大。未enroll任务保原拒绝边界。
import实核新生产/原测试/新测试/继承输入/最终证据全部Git对象与完整union；原回执仍绑定
实际执行head，继承来源不能成为执行者写权限。review/integration重新核精确固定继承对象，
final accept-batch同时核原consumes及完整继承pin的accepted/candidate闭合、实际消费锚点。
原生产base未含稍后才加入的上游测试/参考时，不虚构消费于该base；保存真实独立锚点，
当前main和最终稳定组合仍须逐对象匹配。原失败/证明树保持，不重组或重测原93/377迁就入口。
