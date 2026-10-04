# 普通配装静态只读入口

`EveOrdinaryStaticService` 是既有 `EveNativeStaticService` 的无状态扩展，namespace仍为
`NEngine.Host.Static`。调用者提供普通请求原字节和明确有序的 `StaticAttributeQuery`，无需手工 effects。

```csharp
var service = new EveNativeStaticService(data);
var result = service.EvaluateOrdinary(requestJson, queries);
var explanation = service.ExplainOrdinaryInitialEvaluation(requestJson, queries);
```

每次调用只做一次实例准入、一次原Plan的 `EveOrdinaryChargeValidation.Validate`，
LimitedComplete才继续一次 `CompileWithInstallation`、一次 `CreateWithGroups`，
成功后由一次 `CompileExpandedQualified` 消费原Expansions和资格RootPlan，前置拒绝不进入后续阶段。
应用的可信展开原对象直接交给图消费者，不映射回显式选择重新展开。数值仍由已有Dogma/Kernel执行。
图成功才创建单state或初始Replay，沿原session Consume一次，按原PermitsUserReads
调用CompleteUserEvaluation或CompleteUserExplanation。解释直接BeginQualifiedExplanation，
不先调用Evaluate。资格与用户根共图及状态，用户预算、索引和独立深度缓存不变。
服务只持有Data，无共享可变请求状态；两个独立请求各有自己的实例计划、应用、查询和结果集合。

## 结果与拒绝

复用 `EveNativeStaticResult` / `EveNativeStaticExplanationResult`，Application保留原普通应用对象，
其Plan.InstancePlan与InstanceAdmission.Plan、Query.InstancePlan为同一对象。
ChargeValidation保存原弹药检查对象，其Plan与InstanceAdmission.Plan同引用；实例拒绝时为null。
Rejected或Unsupported都返回ChargeRejected，停止应用、规划、图和数值；成功检查在后续拒绝时仍保留。
Query.Expansions逐项与应用Plan中的展开同引用；边、公式、数据记录和semantic诊断不重建。

| 状态 | Application | GraphAdmission | Evaluation / Explanation |
|---|---|---|---|
| InstanceRejected = 0 | null | null | null |
| ChargeRejected = 5 | null | null | null |
| ApplicationRejected = 3 | 原失败应用，Plan=null | null | null |
| QualificationRejected = 4（规划拒绝） | 原成功应用 | null | null |
| GraphRejected = 1 | 原成功应用 | 原图错误与诊断 | null |
| QualificationRejected = 4（消费拒绝） | 原成功应用 | 原查询 | 原Complete(false)结果，不发布用户读取 |
| Evaluated = 2 | 原成功应用 | 原查询 | 原求值或解释 |

QualificationPlanning保真实规划对象（图拒绝时亦保留），Qualification保原Consume返回对象；
两者在实例/弹药/应用拒绝时均null，图失败时不Begin/Consume。原internal三/四/六参构造保持，
新增末尾ChargeValidation的七参构造，无optional参数；旧构造的ChargeValidation为null。
Scope=1及原GroupPlan公开有限槽/rig、硬点、group与CPU/PG/calibration规则。
规则错误仍读取资源及warnings；fault/unsupported保真实前缀，无部分资源或warning。
实例错误先于弹药，弹药先于应用，应用先于规划，规划先于非法查询。
这只遵守T114整包结构准入和已验配对边界，不承诺旧逐module完整首故障。
Evaluated仅表示允许发布用户结果，仍可能包含不可读根、
Unsupported、数值故障和未计算后缀。根原序、成功前缀、故障位置、原始64位值与null均保持。
既有显式入口保持原行为，Application、ChargeValidation、QualificationPlanning和Qualification均null；
旧枚举0–4不变，仅追加ChargeRejected=5。原始常规配对范围见native-ordinary-charge-host。

## 状态诊断接入

应用先核DataBinding，失败时HullValidation=null，不做状态发现、效果展开或诊断收集；
之后一次Validate原Plan舰体来源，结果直接保存为Application.HullValidation。
SourceFault保原前缀/已收集Hull诊断及fault引用，立即返回ApplicationRejected；
未执行的状态/技能/coverage/semantic列表为空、InstallationValidation=null。
普通Hull Rejected仍继续调用一次
`EveOrdinaryStateValidation.Validate(instances)`，完整只读列表原引用保留为StateDiagnostics。
任何状态诊断使应用不发布Plan；没有舰体拒绝时Error.Category=State，Code取首诊断，
Path=`instances[InstanceIndex]/state`，CoverageIndex=null。全部状态诊断保原顺序、消息、输入id及来源。
仍收集所有效果coverage和semantic；状态错误优先于效果/资源/角色绑定错误，各coverage行自己的错误保留。
缺typeDogma的请求状态仍为SDE_RECORD_MISSING，不伪造无效果成功。

CompileWithInstallation直接把原Plan.Diagnostics投影为SkillDiagnostics，保Diagnostic、目标/skill实例、
实际六对属性中的Value/定义/Source以及skill280引用。字段、来源和顺序见native-ordinary-effect-application。
应用首错有界顺序为DataBinding、舰体、状态、技能、安装、原序效果及后置资源/角色。
舰体普通拒绝Category=Hull(6)、Code=HULL_RESTRICTION、Path=首原Details.FieldPath；
来源故障Code取原fault.Code、Path=`instances[InstanceIndex]/attributes[AttributeId]`；两者索引null。
技能错误Category=Skill(5)、Code=SKILL_REQUIRED、Path=原diagnostic.Path、CoverageIndex=null；
仍收集所有状态、安装/Slots、coverage及semantic诊断，不发布Plan。
两个Host入口沿原ApplicationRejected停止，无规划、图/session、用户数值或解释。
结构/charge前置不变，原二参Compile和显式Host不增加技能或舰体资格拒绝。
T148六与T149十控制逐项消费，旧完整参考仍独立运行；unsupported-pair保持明确Unsupported，
不将新Code冒充旧EVE_WEAPON_UNSUPPORTED，六旧Analysis的Compile首错仍为EVE_COMPILE_COVERAGE。
舰体接入消费十八原控制、三types映射和九组合的完整公开参考及独立来源核查；
source-pair-before保原Host charge优先，末两结构拒绝不借StoreCarrier绕过T114。
旧三Analysis及六四字段异常/null/原64位/顺序完整回归，不能承诺旧全局首故障。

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
- Installation：已接有限槽/rig、硬点和group检查，完整安装资格仍未验证。
- Resources：已接CPU/PG/calibration及两硬点有限投影，完整资源资格仍未验证。

不新增JSON/CLI协议，不提供保存、部署、战斗、完整工作台或正式注册资格。
既有显式输出协议不能视为已经投影Application与StateDiagnostics；后续消费需独立接入。
