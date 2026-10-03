# T900：原生身份与有序查询解释的有界接法

状态：T119精确集成aa62c04已正常accept，共享Replay已完整主线验证。
T120 epoch1正规submitted e51fd18，十文件完整单包/独立语义评审通过，精确集成2373b409。
worker923/923但185.764>180秒失败；mainbuild8061294通过，数字e197696在184.171秒超时。
原T020阅读包缺口已按foundation-reading-scope收敛；T120未accept，后继T121等待实际验收。
基线516e9e7、原worktree T120-1与所有失败/封存完整保留；数字工具问题见fixed-suite-runtime。
授权来自static-workflow-scope、native-static-explanation；Kernel共享入口见native-static-replay。

## 目标与实际缺口

AdmittedEveNativeQuery保存真正compiled与rootIndices，外部没有其访问权。
Host不能重新从Plan/Expansions构图或复制查询故障规则来解释；解释从原准入对象进入。
普通Evaluate每次新建状态，完成全部拓扑预计算后按rootIndices读取，故障时停止查询。
未知/默认未授权/缺值等预筛状态不参与读取，Unsupported后的合法根未编译。
较早故障可遮蔽更晚Unsupported的查询状态，但UnsupportedQueryIndex仍保留。

后继卡仅新增原生Admission冷解释和Host按需组合；传输、JSON、CLI/MCP另卡。
普通求值不默认记录。解释只调用已验收Kernel ReplayInitialEvaluation，不能复制算术。
不得修改Kernel/Dogma/API快照、冻结、T118输出或T119文件协议。

## 核定候选接口与所有权

AdmittedEveNativeQuery新增ExplainInitialEvaluation()，返回不可外构封闭EveNativeQueryExplanation。
结果保留原Query引用、EveNativeQueryEvaluation、只读计算事件/槽与有序查询读取。
事件保存原AttributeReplayEvent，以及映射后的目标AttributeKey、RelatedSlot的可空Key、
实际ModifierId对应的可空EveNativeEdgeSource；原事件序和所有原值/fault不变。
槽保存原AttributeReplaySlot、Key、原实例及属性定义、显式值来源或声明默认Origin，
保持原准入对象引用及完整Sources，不重写身份/单位/原记录，不补未知数字。
槽还保留可空原EveUnitMetadata、EveFitInstanceValue及BaseSource；单位从同一Plan.Data.Units
按UnitId读取（包括0），显式值取原Origin/Source，声明默认取Definition.Record与
declared_dogma_default，缺值Origin/BaseSource均为空。
读取只包含真正到达的compiled roots：原RequestIndex、RootOrdinal、Slot/Key、实际Status/Value/fault。
后缀NotEvaluated即使其槽已经计算，也不能被记为查询读取；预筛结果仍留在Evaluation。
没有compiled roots的成功计划返回空计算/读取集合，预筛结果和Unsupported信息仍保留。

将原Evaluate中的有序读取/结果初始化/故障后缀处理提取为一个私有冷helper，
普通Evaluate传原state读取方法，Explain传Replay.Slots的结果读取方法；复用原逻辑，
不二次计算、不复制分类规则，不更改读取次序、Location、CompletedRootIndices或故障优先。
现有public Evaluate签名和返回语义不变；允许该局部提取、sealed class的partial声明，
以及新增private readonly完整边列表，在构造时保存原edges的只读包装。
目前edges仅用于哈希而未保存，preparations只含直接查询目标边；不能用它冒充完整依赖来源。
Explain按需建ModifierId索引指向原EveNativeEdgeSource，不从Expansion重建wrapper或图。
新解释代码在Graph/Explanation/，模型不可外构，不返回可写状态或编译程序。
Replay本身保留原只读值类型；外层列表封闭只读，调用间独立，无可变static/cache。

Host新增EveNativeStaticExplanation.ExplainInitialEvaluation(EveNativeStaticService service,
ReadOnlyMemory<byte> requestJson, IReadOnlyList<EveNativeEffectSelection> orderedSelections,
IReadOnlyList<StaticAttributeQuery> orderedQueries)；代码仅在Host/Static/Explanation/。
顺序仍T114实例准入→T116图准入→已准入计划解释。
沿用既有服务Data及输入优先级，结果独立封闭保存InstanceAdmission/GraphAdmission/Explanation；
拒绝时Explanation=null，Evaluated不提升五Pending或完整配装资格。
复用service.Data，不修改既有Host服务文件、普通Evaluate或T118结果。

## 固定验收与局部范围

只读实际EveNativeQuery/GraphModels/GraphAdmission、DogmaModel、Kernel公开Replay模型，
原生plan/data模型、Host服务与对应规格；冻结只读DogmaGraph的求值/trace模型窗口。
复用原NativeGraphOracle/Fixture、ServiceAssertions，不修改现成helper。
原Query.Evaluate与解释Evaluation同图逐字段/64位一致，全部ordered roots与故障前缀对照冻结。
事件slot/modifier/relatedSlot身份与原图/边/完整来源严格对照；不能把静态声明边当成实际Apply。
真实Rifter/Caracal及重排按原选择和根取得实际成功Apply的冻结before/source/penalty/after原位。
跨惩罚组全局trace顺序不宣称冻结相同；按实际modifier身份逐字段比较。
控制覆盖±0、默认/缺值/未知、source与assignment/排名fault、bound、空编译集合、
Unsupported循环/深度、故障遮蔽Unsupported、已预计算但未查询的后缀、只读与交错调用。
包含未直接查询的依赖槽modifier原边/单位/来源引用身份；原生声明不产生公式，
不为观测覆盖擅自扩展声明规则，公式观测由Kernel固定用例负责。
普通Evaluate所有既有断言保留；不能放宽容差、预算或重捕获冻结。
固定build→dotnet→handoff，180/180/60秒，零警告/失败/跳过；真实原文件完整预封存。
T119返回后优先完整单包评审；不同时深入该任务产物和下一解释实现。

本卡若局部提取T116文件，后续以新的解释卡提交/精确映射覆盖该文件的验收，
旧T116原提交和回执保留，不伪造旧产物与新blob相等、不将旧卡重新派发。
API/读取规则须在新卡完整审查并在当前main重验；旧任务源码指纹过期事实如实保留。
T201～T205/T110、大规模迁移、正式注册及产品兼容/保存/部署门控不变。

局部独立预核确认上述私有edges缺口、单一冷读取helper及Host静态入口可行，
无需客户产品决定；定位生产/规格/helper为77106B，正式packet仍需实际计量。
