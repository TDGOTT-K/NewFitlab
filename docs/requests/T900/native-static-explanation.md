# T900：原生静态实际计算解释预核

状态：T119正在独立执行；本请求仅有界只读预核，不派发解释生产卡或修改公共API。
授权来自static-workflow-scope中的同快照解释、按需重放及R07结构化公式/单位/来源。
现有T118逐字段输出包括声明边和来源，不能把它们改名为实际执行trace。

## 目标与局部阅读

后继解释应绑定已准入原生输入、数据、选择、图及有序根，按需取得新引擎实际运算步骤。
保留真实求值/源解析/惩罚次序、before/source/factor/penalty/after原64位与数值故障停止位置；
不调用旧DLL生成产品解释，不由结果值反推公式，不在Host另写一套Dogma算术。
拒绝/部分/fault/Unsupported和五Pending不被解释入口提升成完整资格。

限定只读docs/specs/attribute-compiler.md、native-explicit-graph.md、native-static-service.md，
src/NEngine.Dogma/DogmaModel.cs、DogmaProgramCompiler.cs、RootClosure.cs，
src/NEngine.Kernel/Attributes/AttributeState.cs、AttributeState.Evaluate.cs、
AttributeState.Scratch.cs、AttributeProgram.cs、AttributeTypes.cs，
src/NEngine.Admission/NativeFitting/Graph/EveNativeQuery.cs及EveNativeGraphModels.cs，
src/NEngine.Host/Static/EveNativeStaticService.cs、Output/EveNativeStaticOutput.cs；
api/NEngine.Kernel.txt仅定向核相关成员。冻结参考只查DogmaGraph.cs现有trace模型/求值窗口，
不通读旧EngineSession、机制或T119未返回产物。

## 已核缺口及决定边界

CompiledAttributeGraph公开Program/Key/RootSlot与CreateState；实际AttributeState的Collect/
RankPenalties/Evaluate/Formula执行是私有实现，T116只公开最终结果及静态边。
先核有无可复用观测入口、是否必须新增最小Kernel契约及准确事件身份映射。
如需公共API，T900另列最小变更路径/签名/受影响任务/固定验证和API快照审查，
不能将预核解释为授予普通执行者修改Kernel或重写算术的权限。
普通求值不默认生成巨量步骤；追踪仅按需重放、独立拥有结果，不改变运行状态/快照。
步骤是本引擎真实已执行动作；依赖缓存、预先计算与查询未到达的差异须准确描述，
不能把拓扑求值顺序冒充冻结递归trace或为每根捏造一份已经执行过的轨迹。

预核产物为实际缺口、最小可行共享接法与可拆验收包；不是规则迁移或完整解释验收。
T201～T205/T110、大规模迁移、正式注册、保存兼容部署与原差分门控均不改变。
