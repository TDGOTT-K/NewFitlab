# 普通配装静态只读入口

`EveOrdinaryStaticService` 是既有 `EveNativeStaticService` 的无状态扩展，namespace仍为
`NEngine.Host.Static`。调用者提供普通请求原字节和明确有序的 `StaticAttributeQuery`，无需手工 effects。

```csharp
var service = new EveNativeStaticService(data);
var result = service.EvaluateOrdinary(requestJson, queries);
var explanation = service.ExplainOrdinaryInitialEvaluation(requestJson, queries);
```

每次调用只做一次实例准入、一次普通效果应用及一次 `CompileExpanded`，遇到拒绝即停止后续阶段。
应用的可信展开原对象直接交给图消费者，不映射回显式选择重新展开。数值仍由已有Dogma/Kernel执行。
解释只调用Query的 `ExplainInitialEvaluation`，直接返回其原Evaluation，不先调用Evaluate。
服务只持有Data，无共享可变请求状态；两个独立请求各有自己的实例计划、应用、查询和结果集合。

## 结果与拒绝

复用 `EveNativeStaticResult` / `EveNativeStaticExplanationResult`，Application保留原普通应用对象，
其Plan.InstancePlan与InstanceAdmission.Plan、Query.InstancePlan为同一对象。
Query.Expansions逐项与应用Plan中的展开同引用；边、公式、数据记录和semantic诊断不重建。

| 状态 | Application | GraphAdmission | Evaluation / Explanation |
|---|---|---|---|
| InstanceRejected = 0 | null | null | null |
| ApplicationRejected = 3 | 原失败应用，Plan=null | null | null |
| GraphRejected = 1 | 原成功应用 | 原图错误与诊断 | null |
| Evaluated = 2 | 原成功应用 | 原查询 | 原求值或解释 |

实例错误先于应用，应用错误先于非法查询。Evaluated仅表示取得数值结果，仍可能包含不可读根、
Unsupported、数值故障和未计算后缀。根原序、成功前缀、故障位置、原始64位值与null均保持。
既有显式入口保持原行为，Application=null；旧枚举值不变。

## 状态诊断接入

应用先核DataBinding，失败时不做状态发现、效果展开或诊断收集；之后调用一次
`EveOrdinaryStateValidation.Validate(instances)`，完整只读列表原引用保留为StateDiagnostics。
任何状态诊断使应用不发布Plan，Error.Category为追加的State，Code取首诊断，
Path=`instances[InstanceIndex]/state`，CoverageIndex=null。全部状态诊断保原顺序、消息、输入id及来源。
仍收集所有效果coverage和semantic；状态错误优先于效果/资源/角色绑定错误，各coverage行自己的错误保留。
缺typeDogma的请求状态仍为SDE_RECORD_MISSING，不伪造无效果成功。

## 有界验证与未决资格

使用T127未修改公开参考及固定输入：Rifter五合法变体、Caracal七合法变体，完整共同实例、
1126定义来源、全部原序边及公式、全部观察根（按256预算分批）比较。直接核Host返回数值的64位，
求值与解释逐字段一致；解释核原Query、读取结果、边和触发来源引用。原参考与严格比较器保持不变。
两个Rifter全模块状态拒绝逐项核冻结Code/Message/id/Details/次序，应用失败无图、无数值。
控制覆盖输入优先、数据绑定优先、状态优先但完整效果诊断、无adapter、查询及全图拒绝、
数值故障前缀、角色正值公式故障、交错请求、根重排、输入集合所有权及显式入口兼容。
角色763边仍保101触发记录及真实pilot/212公式依赖，不能用边EffectId伪造来源。

五项Pending逐项保留：

- Effects：当前支持能力不覆盖全部特殊效果/技能adapter。
- ChargeCompatibility：完整弹药兼容未验证。
- ActivationApplicability：声明状态诊断不等于完整动作资格。
- Installation：完整安装、槽冲突及rig等资格未验证。
- Resources：CPU/PG负载边不等于资源容量资格。

不新增JSON/CLI协议，不提供保存、部署、战斗、完整工作台或正式注册资格。
既有显式输出协议不能视为已经投影Application与StateDiagnostics；后续消费需独立接入。
