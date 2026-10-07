# 普通应用直接消费已有技能诊断

T151消费已接受T149完整组合参考、继承T148六个单族参考及T146原charge Host。
直接在既有CompileWithInstallation核心接原InstancePlan.Diagnostics，不新增消费者服务、
资格Plan、包装协议或技能算法。与T150冷舰体消费者无API/写路径依赖，可以独立施工。

## 有界主路径

Host两入口保持一次实例准入、一次charge；只有LimitedComplete才进入原应用。
应用优先级为DataBinding、状态、技能、安装、原序效果及后置资源/角色。
数据绑定失败不收集技能，列表空；绑定通过后状态验证一次，技能仅投影原diagnostic，
安装仍验证一次并保全部诊断/Slots，全部Coverage、SemanticBindings及后置错误照常收集。
技能首错取原diagnostic[0]，不按类别/装备/技能重排；任何首错使Plan=null，
Host沿原ApplicationRejected停止规划/图/session/用户求值或解释。

新增EveOrdinaryEffectFailure.Skill=5，原0–4不变；Error.Code=SKILL_REQUIRED、
Path=原diagnostic.Path、CoverageIndex=null。状态仍优先于技能，技能优先于安装/效果，
每个coverage行的原错误保留。本次有界firstError不冒充旧完整Compile首错：
T149六个Analysis返回的独立Compile实际均为EVE_COMPILE_COVERAGE。
两个结构例仍InstanceRejected；坏pair仍ChargeRejected；unsupported-pair保持T143明确
Unsupported能力边界，不要求新Code等同旧EVE_WEAPON_UNSUPPORTED。

原二参Compile保持机制展开合同，不新增技能资格拒绝；其SkillDiagnostics为空。
显式Host不接普通应用，已有零技能展开控制保持，不能顺手改变技能队列或adapter。

## 最小公开投影与兼容

EveOrdinaryEffectResult增加只读SkillDiagnostics列表，直接保存投影原序列表；
每项保原EveFitInstanceDiagnostic引用、Code/Message/InstanceId/Details及Origin。
Message精确为`{InstanceId} requires {SkillTypeId} level {RequiredLevel}.`。
Details完整字段为FieldPath、目标TypeId、InstanceId、ResourceId、Used、Limit、
SkillTypeId、Dependencies；ResourceId=skill_level，Used/Limit沿原actual/required，
Dependencies原序为[目标实例id, skill实例id]，不排序、不加AttributeId。

Origin保原Target、Skill实例引用，六个既有必需技能/等级属性对中的实际AttributeId、
LevelAttributeId及原Value/Origin/Source和定义引用，技能280原值及定义引用。
原实例准入保证配对唯一与技能实例存在；不再准入、重算不足、重建RequiredSkills或队列，
不添runtime防御/默认值。来源是声明/输入材料，不称执行trace；完整64位与Source字段保持。
结果列表封闭只读，无共享可变静态状态，交错请求不改变原结果。

Application真实internal四/五/六参无optional签名保留，统一委托新增末尾skill列表的七参。
旧构造SkillDiagnostics为空，新增构造直接保存原只读列表引用；不以optional替代旧签名。
Host真实三/四/六/七参已经能够保存Application，不改Host Prepare、结果类或State。
Kernel/API快照、原charge/installation消费者、实例builder及JSON/CLI协议不改。

## 独立验收与最窄旧控制演进

新Host/Static/Ordinary/Skills测试消费T148六个固定控制及T149十个固定控制，
均沿真实T113/T114和两Host入口；旧完整公开参考/Compile/来源断言仍实际执行，不改期望。
逐项核完整技能字段/null/Dependencies及原序，与独立公开SKILL_REQUIRED投影比较；
核原diagnostic/实例/Value/定义/Source Same、IEEE64位、全部原来源、五Pending保持。
用null非法queries证明前置拒绝未到图；状态/技能/安装/声明/adapter同时存在时保全部各层诊断。
合法原请求沿既有原展开、同图/session及直接解释，十二合法图/全根逐位回归保持。

仅授权InstallationBoundaryTests.RealFourFiveAndSixArgumentConstructorsKeepOriginalObjects
演进枚举值集合为0–5、构造计数为4/5/6/7，保原四/五/六反射调用与全部对象断言，
加旧构造技能列表空。新七参Same及集合封闭性在新Skills测试验证。
按skill-synthetic-control-input决定另授权七个旧合成方法仅补本地三技能等级1输入。
原focused1留存，同356身份复验；全部旧断言/数据/根/来源及公共fixture不改，其余方法不开放。

生产写域仅Application两既有文件及新增EveOrdinarySkillDiagnostics.cs；测试仅新Skills目录
与上述精确旧方法及skill-synthetic-control-input列出的七方法；规格仅普通应用、安装绑定、
普通Host三文件，另requests/T151。
读包列初始材料，相关直接API/测试/冻结最短源可自主有界补读并记理由/SHA，不逐方法审批。
先核Sol真实身份/缓存/消息/packet；缺原资产由主控完整无覆盖复制，首次数字前1081Seal。
固定SDK/原锁/源/audit、数字后Check、定向及完整180/600/60须预约错峰，最多两轮有因修复。
五Pending、完整技能adapter/首故障/安装/资源/动作、兼容、战斗、注册、性能及产品门控保持。
旧基线handoff的T129包增长失败按historical-packet-governance处置，原失败保持；
主控当前main同一套件全部通过且current才接受，不调整套件、预算或断言。
