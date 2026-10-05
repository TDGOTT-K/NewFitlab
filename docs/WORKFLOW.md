# 开发、验证与接手入口

本页是当前工程操作规则，替代旧卡的人工数字窗口、逐方法审批、每卡全套后才能提交、
以及依赖必须正式accept才能开工的顺序要求。产品规则、冻结旧行为、写域与最终验收标准不变。
用户要求保存无损断点后暂停施工、派工与自动唤醒；恢复须用户明确指令，再按此协议推进。

## 保持生产连续推进

主控先准备下一项真实生产能力，生产实现、独立参考与测试可以同时做。合理目标为两条
生产支线加一条验证/参考工作；最多四执行者，不为填槽造任务。有可用槽而生产无任务时，
断点写实际缺失的接口/规则/产物，不写“等上张卡验收”作为唯一理由。

执行者负责最小可靠实现、关键成功/失败断言与定向差分；独立执行者补边界/来源核验。
同一稳定提交可以同时供测试和下一生产任务消费。测试期望来自规格/冻结引擎，不从新实现
反推。主控处理公共接线文件，独立功能各写模块和测试目录，不因都碰Host就串行整张卡。
候选交付后执行者停止写入原树；修订候选须由主控收回后明确续作，不与消费者悄悄竞争。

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

完成定向检查即可commit/submit稳定候选，报告产物、开发回执、缺口、下一步。无需逐卡先跑
全套dotnet/handoff才返回；旧卡suites定义最终接受要求，不是工人提交前置条件。
主控审查并串行集成相容候选，及时对稳定组合运行一次必要完整套件，再逐卡accept；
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

## 固定候选允许下一层施工

任务的depends保留真实依赖；新增consumes逐依赖声明消费的代码/接口/规则路径及allow_candidate。
路径属于上游写域，必须覆盖真实消费契约；不能故意只列几个样本而隐去共享行为。
未迁移consumes的旧卡继续严格门控，不静默把所有历史卡放开。

已接受产物的这些路径与当时Git对象相同，就可以开发；计划文档更新或无关全局证据过期
不再要求重新accept上游。正式证据仍如实stale，开发许可不伪装当前产品验证。
若上游尚未接受，主控先集成稳定提交，核范围/接口及当前dev-build、dev-test，然后发布：

```powershell
python scripts/board.py candidate Txxx --owner coordinator --check artifacts/probes/build-id/result.json --check artifacts/probes/test-id/result.json --note "已核接口、实际消费规则和保留缺口" --integrated-head <提交>
```

发布只确认可供开发，不accept。每次launch把实际依赖提交、路径及Git对象封入dependency_pins，
工人不读取上游不停变化的工作树。一个未接受候选只向前推进一层；消费它的任务可以实现和
提交，但上游未接受时不能再发布给下一层，不能最终accept。既有产品门控始终先检查。
共享写域只在上游已提交并发布稳定候选后释放；同时运行的写者仍互斥。

## 上游出问题时局部停工

接口、单位、顺序或其他实际消费规则需要改变时，主控在修复前登记影响路径：

```powershell
python scripts/board.py dependency-change Txxx --owner coordinator --paths src/实际范围/ docs/specs/实际契约.md --reason "变化及影响"
python scripts/board.py control Tyyy
```

工具按实际pin/依赖边向下传播，只hold受影响任务，阻止提交/接受和新认领；独立工作继续。
影响范围由明确声明的依赖决定，工具不推断C#调用语义；共享基础变更前主控先核依赖声明，
补齐缺失的消费边。已接受任务发现真实缺陷可明确收回并修订，不能把证据过期当成重做理由。
协议2的wrapper每秒查hold，必要时终止该任务整树，旧token保持封锁、工作树和失败不删。
工人每个小步骤检查control，及时commit保存；进程中断不会自动替模型保存尚未写盘的想法。
旧wrapper不具备自动停止功能，主控须核真实进程并停止，不能只看board状态认为已经停了。
实现内修复若确认不改变下游约定，主控可让下游继续基于原固定版本，集成时补入并定向验证；
重大未知影响先hold，不能因文件没有冲突就假定语义兼容。

修复落main并发布新的检查点或正式接受后，用dependency-resolved <change-id> --owner
coordinator --reason "核验结论"关闭修复。旧hold不自动解除；核原exit/整树已停，保存原提交，
把工人自身提交rebase到含修复的main（不把修复cherry-pick冒充工人改动），处理真实冲突，
recover后launch --resume。新request重新绑定pin并记录previous_base/resumed_from，旧request不改。
新基线为main与工人HEAD的共同祖先；基线后的改动仍须属于工人写域。旧产品合同/套件变化
仍要求主控明确处理，不能借恢复扩大权限。consumes/work_kind工程元数据可迁移，写域不扩。
新增辅助来源owner只准按resume-helper-source-pins在停止原树的新代次纯增补；核原传递
闭包及accepted/base/worker/common-base/main全部Git对象相同，旧request/失败不回写。
来源指纹纯增补允许原树恢复：完整保旧inputs与asset selector对象，suite集合、command、
预算与断言字段逐值/类型不变；删除/替换旧来源、改变既有排除范围均拒绝。新request记录
本代resume_source_extensions，旧request/exit与捕获身份不改。这不是旧验证current或产品接受。
新launch把当前操作规则按运行代次放本树.tools/workflow，并在prompt给出主控board入口及--root本树；
旧树不必修改跟踪的工具代码就能用新dev/control命令。request保存入口和规则SHA，旧身份不改。
协议2直接运行原生Codex可执行文件，保留全部模型/配置argv；桌面.cmd入口解析到其最新安装
runtime，实际命令另存launch.json，不经cmd重新解释引号。版本探针不等于真实模型会话验收。

## 环境与参考不重复审批

launch在模型开始前校验固定SDK10.0.401、原生locked restore、两本树缓存与完整raw/patched参考。
失败留原request/preflight/restore日志，blocked且model_started=false；不改原锁/audit/TLS。
默认禁MSBuild节点复用；已有树用board prepare，新Probe用prepare --project 相对路径。
与已审定模板完全同依赖图的Probe项目/锁可按完整内容机械核对后自主prepare，换行差异如实记，
不逐份等待主控再批；新增包/版本/构建行为才审查。库包来源、版本、contentHash不能忽略。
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

日常读board coordinator/inbox/review-packet，coordinator-save保存短断点，不反复全板status。
coordinator显示完整pin元数据及全部entries的计数/SHA，不倾倒重复bundle；实际调度/claim/
launch request仍核并封存完整entries。显示摘要不代替来源或接受，见coordinator-pin-display。
交接来源单次读取见handoff-source-read-snapshot：名称共享不缓存准入，catalog仅本次共用来源
digest；下一响应和独立指纹仍实际读字节，所有完整来源/产物/链接/同mtime门槛保持。
大产物集的Git对象核验使用固定argv及完整literal筛选，见integration-large-paths；不裁集成文件。
work_options说明可开发路径与真实阻塞，当前无生产工作时优先解决解阻，而非继续造参考卡。
按需board throughput --hours 6查看进程并发、生产/参考/工具类别、验证等待及评审队列年龄。
运行分钟不是写码分钟，旧回执近似时间/未知结果显式标注，不把行数/测试数换算产品完成率。
重复流程错误集中修公共入口；普通失败一条短回执即可，不每个长行/参数错误都开审批包。
同类基础故障复发两次升级集中修复；旧卡“最多两轮”不把互不相关的常规修正累计成停工额度。
