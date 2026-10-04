# 普通应用的安装前置诊断

`EveOrdinaryEffectApplication.CompileWithInstallation(instances, data)`在同一应用核心中绑定独立安装检查。
普通Host的Prepare直接消费这一入口，求值与直接解释沿既有结果容器返回Application。
原二参Compile保持原声明、状态及效果合同，不执行安装检查，SkillDiagnostics为空、HullValidation=null；
显式Host不执行普通应用。

## 顺序与返回

1. 数据绑定先行；失败时StateDiagnostics/SkillDiagnostics为空、InstallationValidation/HullValidation为null。
2. 绑定通过，一次Validate原Plan舰体来源；SourceFault保存原前缀/fault并停止后续层，
   StateDiagnostics/SkillDiagnostics/Coverage/SemanticBindings为空、InstallationValidation=null。
   普通Rejected仍继续状态验证一次、原Plan.Diagnostics原序投影技能、安装验证一次，
   完整原检查对象保留为InstallationValidation，不重算技能或重复准入。
3. 收集全部效果Coverage、SemanticBindings及后置资源/角色错误，首错误优先级为舰体、状态、技能、安装、效果、
   后置资源/角色。任何错误均不发布应用Plan。

InstallationValidation保原Instances、全部Slots和原序Diagnostics，以及模块、声明、typeDogma、
marker来源对象。合法槽描述在拒绝时仍保留，仅供检查，不是部分可执行计划。
typed DataMissing / SDE_RECORD_MISSING保持独立种类，不伪装冻结Analyze返回的FitIssue。

EveOrdinaryEffectFailure的旧值DataBinding=0、Capability=1、Declaration=2、State=3保持；
Installation=4、Skill=5保持，追加Hull=6。安装首错误Code取首诊断，
Path为`instances[Origin.InstanceIndex]/installation`，CoverageIndex=null。
舰体/状态/技能首错误优先；在线后置SLOT_UNSUPPORTED不覆盖安装完整诊断。

Host返回原ApplicationRejected，Application为同一失败应用；GraphAdmission、Evaluation或Explanation
均null，不构图、不求值、不重复安装检查。成功仍经一次CompileExpanded构造同一张图；解释直接
消费Query.ExplainInitialEvaluation的结果，不先Evaluate。不增加服务、结果族或输出协议。

应用结果原internal四/五/六/七参真实签名保持，统一委托末尾HullValidation的八参构造，无optional参数。
四/五/六参技能列表空；七参保原技能列表；旧构造HullValidation=null，八参直存舰体原结果。
状态列表、安装结果及只读技能列表引用保持。
技能首错SKILL_REQUIRED/原Path/null索引仍保全部Slots与安装诊断。Host原构造与输出合同保持。
舰体普通拒绝HULL_RESTRICTION/首Details.FieldPath/null索引同样保留全部后续层诊断；
来源故障使用原Code及instances/attributes路径，不制造安装或效果中间诊断。

## 验证范围

实际Host求值/解释对冻结公开Wire.Parse→Analyze逐字段比较占位、槽marker、rig离线及状态诊断；
覆盖在线/离线占位、输入重排、省略index=0、跨槽相同index、重复rig的占位/离线顺序、
零/多marker全拒绝、缺typeDogma typed诊断、状态/安装/effect同时出错及DataBinding优先。
来源按原对象身份核查，只读集合实际拒绝修改；构造签名、原Compile行为及请求交错均有回归。

原T129十二合法变体全部图/观察根逐位比较、两状态拒绝和T133独立检查保持。
FullGraphFault合成四模块仅声明不同slotIndex以通过安装前置，原图缺陷与GraphRejected断言保持。
角色公式故障控制的原两模块声明slotIndex=0/1，保原FormulaDomain、前缀/后缀及101来源断言。
真实34268安装到Rifter的冻结RIG_SIZE错误独立保留；安装前置成功不表示完整资格成功。

不涵盖槽容量、rigSize、hardpoint、数量、CPU/PG/calibration或完整弹药兼容。
Effects、ChargeCompatibility、ActivationApplicability、Installation、Resources五Pending保持，
不解除战斗、正式注册与产品验收门控。
