# 单 effect 声明展开

`EveDeclarativeEffectExpansion.Compile(instances, data, sourceId, effectId)` 消费真正已准入的
T114 实例计划和同一身份的 T113 数据，检查明确选取的一个 effect。
先比较 Binding 的全部字段、SubsetSha256 和 SourceManifestSha256，再检查 source/effect 存在。
不同对象的相同数据身份可用；source 不必声明安装该 effect，应用选择属于后续装配。

成功返回不可外构的 EveDeclarativeEffectPlan，保留 InputSha256、Binding、SubsetSha256、
SourceManifestSha256、SourceId、EffectId 和完整 EffectSource。边列表、semantic binding 列表与
每份 TargetIds 均只读，输入实例、数据、属性和资格不被改写。

State 分为 RequiresAdapter、ResolvedNoTargets、ResolvedTargets。
空 modifierInfo 为 RequiresAdapter；合法声明解析为空集才是 ResolvedNoTargets。
T113 effect 仍为 Unverified；实例的 Effects、ChargeCompatibility、ActivationApplicability、
Installation、Resources 仍为 Pending。展开成功不证明可应用、运行资格或完整配装支持。

## 原序与错误

每个 modifier 保留原 0-based ordinal，按 Operation → Resolve → Bind 展开。
operation 缺失或不在 -1…7 返回 DOGMA_OPERATION；Int32 保持原范围，不窄化 257。
其余必需属性成员缺失为 DOGMA_DECLARATION，错误保留数据原文件、原行、modifier ordinal、字段
和完整记录来源；func/domain 与已声明整数的类型、Int32 越界和引用已由 T113 位置化拒绝。

domain 先于 function，必需 group/skill 检查先于空 context。
五个 function 为 ItemModifier、LocationModifier、LocationGroupModifier、
LocationRequiredSkillModifier、OwnerRequiredSkillModifier。
未知 domain/function、缺过滤器、非空 context 不存在分别保留 DOGMA_DOMAIN、DOGMA_FUNCTION、
DOGMA_SELECTOR、DOGMA_CONTEXT。structureID 只在冻结的 ship-only 上下文返回空集，
其他上下文是 DOGMA_STRUCTURE_CONTEXT。T114 已保证关系引用与 ship category 6，不重复准入校验。
目标按 ID ordinal 排序；不以 Online 或训练等级过滤。

边保存 Id、SourceId、SourceAttribute、TargetId、TargetAttribute、Int32 Operation、
PenaltyEligible、EffectId、PenaltyGroup 与恒为空的 Formula。
Id 为 source.effect.ordinal.target；category7 且 source 不是 mode、effectCategory 不是5
才可参与惩罚。effect2302 的 PenaltyGroup 是 damage_control，其余是 default。

单 effect 全部成功才发布完整 Expansion；后项失败时不暴露部分边。
失败保留枚举 Category、冻结 Code、Path、ModifierIndex、Detail、Source。
已产生的 semantic binding 按冻结顺序保留，错误与诊断不排序为集合。

## Mounted missile 语义

重定向依据冻结 d45e7547f6daba2a9d94707ac30d85b2e60b59c8 的精确
(effect, from, target, skill, operation) 白名单。未知 location missile signature 产生
UnverifiedSignature/Unknown/NotEvaluated binding 后返回 DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED。
普通声明及非白名单 owner signature 按冻结规则保留直接 selector。

mounted payload 必须为 category8、同 ship/owner、有 ship、RequiredSkills 包含3319及指定 skill、
显式281/37属性，有 category7 父模块、父模块 location 为 ship、位置匹配且 OtherId 双向。
owner selector 与直接目标取交集；目标顺序仍为 ID ordinal。
每份 matched launcher 必须有唯一 default effect101；否则产生
BoundPayload/UnsupportedLauncherConsumer/NotEvaluated binding 后返回
DOGMA_PAYLOAD_CONSUMER_UNSUPPORTED。完整目标 IDs 保留，故障按第一个目标的冻结顺序决定。

合法空 mounted 集合是 ResolvedNoMountedPayload，非空是 BoundPayload；二者 consumer 为
ConventionalMissileAttributeConsumer，execution 为 RequiresRuntimeAdmissionAndActionValidation。
semantic binding 保留 SourceId、EffectId、ModifierIndex、TargetAttribute、三个独立枚举状态、
有序 TargetIds 和 RuleVersion=semantic-mounted-missile-targets-v1。

## 验证边界

测试对象从 StaticDataFixture 和真实 EveStaticDataAdmission/EveFitInstanceAdmission 取得。
控制数据沿相同31路径及来源门槛封存，不手造 Admitted，不引入生产后门。
独立测试 Store 合并封存原字节；新生产代码不依赖旧 DLL、Git 或 SdeCompiler。
冻结 internal Operation/Bind 仅在测试反射调用，Resolve 直接公开调用；图转换仅复制真实 plan。
比较全部有序边字段、全部 semantic binding 字段和转换时的原64位属性值。
Rifter/Caracal 真正准入计划的已存在声明 effect 和白名单全部103个 tuple 执行对应冻结链。
另有 operation 范围/优先级、selector 空 context/顺序、gun2/gun10、2302、consumer、
显式属性/必需技能、后项失败、只读所有权与身份测试。不可由公开计划制造的坏关系不绕过准入。
本契约不包含整图、应用策略、roots、指标、trace、Host、安装与 activation 政策。
