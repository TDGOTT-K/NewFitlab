# 普通自动配装复用 Host 结果的接法

范围：T129 的普通只读 Host 闭环及现有两个结果容器；不新增 JSON/CLI 协议或另一套结果模型。
依据：当前 EveNativeStaticService.cs、Explanation/EveNativeStaticExplanation.cs、CompileExpanded，
以及 T129 实际 API 预核。T128 应用类型以主线验收产物为准，不以开发中草稿冻结名称。

## 接口和行为

- 复用 EveNativeStaticResult 与 EveNativeStaticExplanationResult，增加可空的原 T128 应用结果引用。
  显式选择入口不执行普通应用，引用为 null；保留现有 internal 构造行为及公开成员。
- EveNativeStaticState 追加 ApplicationRejected，保留 InstanceRejected=0、GraphRejected=1、Evaluated=2。
  状态优先为实例拒绝、实际应用拒绝、实际图拒绝、取得求值/解释。
- 应用拒绝保留原错误、coverage、semantic；GraphAdmission 和 Evaluation/Explanation 为 null。
  不捏造图错误、部分成功应用计划或默认数值。成功时保留同一实例计划及同一应用结果对象。
- 普通入口实例准入一次、应用一次、CompileExpanded 一次。传递同计划可信 Expansion，
  不通过 SourceId/EffectId 回到会再次展开的 Compile 或现有字节入口。
- 解释直接调用已准入 Query.ExplainInitialEvaluation，使用其原 Evaluation；不得先 Evaluate 再解释。
  请求间没有共享可变状态；原来源、边次序、查询原序、故障前缀和五项 Pending 保留。
- T132状态诊断按declared-state-diagnostics-contract在T129绑定到当前应用；Host保原应用引用及全部
  StateDiagnostics。状态拒绝沿ApplicationRejected，不新增平行Host结果或伪造GraphRejected。

## 写路径与验证

T129 在既有 Ordinary 目录外，仅增加以下共享文件权限：
src/NEngine.Host/Static/EveNativeStaticService.cs、
src/NEngine.Host/Static/Explanation/EveNativeStaticExplanation.cs、
docs/specs/native-static-service.md、docs/specs/native-static-explanation.md。
当前应用绑定另精确允许Application/EveOrdinaryEffectApplication.cs与EveOrdinaryEffectModels.cs，
仅限已核状态诊断接入；卡和tasks.json同步，不扩展到其他应用文件。
卡与 tasks.json 同步；不扩大到整个 Host 或既有输出/文件协议目录。

保留所有显式入口回归，增加普通入口实例/应用/图拒绝、成功/数值 fault、
引用同一性、求值/解释逐位一致和交错请求测试，消费 T127 已实测参考。
旧输出的显式入口序列化行为保持；自动应用结果的完整对外诊断投影留待独立消费卡，
本卡不把现有输出格式当作已经承载新应用诊断的产品协议。
生产提交在当前主线运行 build/dotnet/handoff，逐位/来源/顺序标准不变。
