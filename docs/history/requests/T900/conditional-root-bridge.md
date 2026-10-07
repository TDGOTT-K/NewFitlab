# 普通reload条件根的有限桥梁合同

T900审定的普通工程解阻；不迁移战斗、晶体/特殊family或通用谓词框架。
旧编译在首unsupported资格根截断，session以Reads.Count兼作计划下标，初态计算全程序。
完整reload不能只加Skip、raw56预选、先算未选尾部或另起图/程序。

T163只补Kernel内部首次初始化，T164只补Dogma冷布局与实际根游标；两者没有互相产物
依赖，也不消费T161/T162/T160的新接口。后继Admission条件session消费两份稳定接口，
再接普通尾部。原Compile/Prefix/Segmented、Kernel公开API及旧eager路径保持。

## T163：同一初态首次初始化

新增internal AttributeState.CreateDeferredInitial(program, recorder)、
InitializeInitialSlots(ReadOnlySpan<int> dependencyPostOrderSlots)，以及internal
AttributeInitialTrace与recorder.FinishInitialized。公共签名和API快照不变。
私有deferred构造只分配原数组/guards/pending/dynamic/scratch，不跑全topology Recompute。
旧构造、ReplayInitial/Finish、运行Settle/Snapshot保持。新态自己持每slot的initialized位，
只按可信已编译闭包postorder调用原Recompute；重复或跨根重叠slot不重算。
logical资格cache不放Kernel，initialized不能证明资格成功。不改Evaluate数学或另写算术。

FinishInitialized只返回实际initialized槽和实际events的封闭不可变快照，保原物理slot ID。
不把sparse列表包装成原public Replay，不冒充未算槽为0/Fault.None，后续初始化不改已返trace。
解释和求值同一初始化路径，前者仅加recorder；deferred state只由后继backend拥有，不外泄
运行态。内部mask/访问器按最小实现组织，不做Release重复准入检查或无关防御性复制。
新测试核未选独占fault尾部零计算/事件、选中故障/64位、formula/penalty/bounds、重叠一次、
交错session与trace封闭；对原eager/冻结oracle核可选闭包，旧API/Replay/快照断言保持。

## T164：一个物理布局，独立实际资格游标

新增DogmaProgramCompiler.CompileConditionalPrefix(graph, qualificationCandidates, userCandidates)
及封闭只读结果/descriptor/cursor。一次GraphValidation，沿原Build只构造一个program。
仅在新Conditional目录声明同namespace partial调用原private Build；旧文件/RootClosure不改。
必要接点缺口先交T900，不自行改Kernel/API。结构/非法root仍冷拒绝。

descriptor保完整候选原序与冻结有序依赖表：modifier按operation/id，formula引用按原
arguments序且与modifier source同一深度增量，最后lower/upper；重复依赖保序，不持可变DTO。
物理收集对全部候选取完整无环闭包，不被128深度或首cycle截断；用图节点有界显式栈，
cycle候选回滚新增物理keys，仍保完整cycle遍历描述并继续后候选。union只含完整无环闭包。
129+无环可编入，但物理slot/冷收集不能授予资格；复用原Build稳定key/slot/modifier/formula。
不冒充旧accepted-prefix，可用空public roots构造program，候选slot单独映射。

结果提供CreateQualificationCursor/CreateUserCursor，每session两cursor各有全新事务cache。
TryRoot(candidateOrdinal)返回真实Error/Location、成功root slot及本次新增闭包postorder slots。
先successful，再depth>=128，再visiting；原RootClosure错误location保持。失败回滚本次
新增logical keys、保旧成功，无可消费slots；每次TryRoot清前次error，业务仍遇首失败停。
未选candidate不调用TryRoot，物理已编入或其它segment初始化都不能预热logical缓存。

新测试保持真实129链：跳过leaf后cold129 unsupported，实际先读leaf才warm129成功；
q暖不使user暖，user先leaf再129才成功，冻结DogmaEvaluator独立复核同路径。
另核cycle/depth/sibling回滚、cycle后正常root、formula/bounds序、重复/重叠、单次输入/
唯一program/稳定slot/DTO所有权；原Prefix/Segmented和全部128/129断言保持。

## Admission后继与产品边界

后继只允许原显式38/161及group静态资格通过后读最终56/unit=null；56==1才选紧随
三根38/unit9、161/unit9、1795/unit101并除1000，否则尾部无Read/Attempt/独占事件。
只准入这种不重叠连续span；旧无span SHA v1保持，新span独立version/身份，无任意Skip。
计划ordinal与实际ReadIndex分离，完整失败/unsupported attempt/来源及已完成pair保序。
每pair final→flight→reload→原DPS点再下一pair，三reload读完才Project，1795unit先于容量。
两独立cursor、同一state/实际trace、Host一次用户发布。该接线尚未施工。

本合同不发布新Scope或切换Host。完整接线须消费T159/T160正式参考并先实测混合pair；
库存不是读取trace，局部模块不承诺完整lazy fault隐藏cycle/depth或普通配装产品通过。
原64位/字段/null/来源序/冻结/断言/兼容、T201–T205/T110/注册/产品门控保持。
直接依据为当前RootClosure/GraphValidation/编译器、AttributeState/ReplayRecorder/Kernel友元、
qualified-root-consumption与ordinary-weapon-tail-sequencing；T900已亲读当前文件。
