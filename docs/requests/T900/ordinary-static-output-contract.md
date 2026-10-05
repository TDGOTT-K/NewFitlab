# 普通计算与解释的完整只读输出

现有T121输出以三参重建Host结果，丢普通阶段：charge/application/冷规划拒绝可能空引用，
消费资格拒绝可能被误写Evaluated。T170在既有只读范围修复，同时使外部取得真实普通诊断。
不是保存格式、完整配装valid协议、机制迁移或正式注册；不改变原数值与资格规则。

## 入口与兼容

同namespace NEngine.Host.Static.Output新增EveOrdinaryStaticOutput.Serialize(EveNativeStaticResult)
及EveOrdinaryStaticExplanationOutput.Serialize(EveNativeStaticExplanationResult)。
数值顶层固定顺序format/result/chargeValidation/application/qualificationPlanning/qualification，
format为native-ordinary-static-output-v1；result原样嵌已有T118 Serialize(realResult)的完整字节。
解释顶层format/result/explanation，format为native-ordinary-static-explanation-output-v1；
result为同一普通数值输出，evaluation取原Explanation?.Evaluation；explanation精确复用T121
events/slots/reads正文或null。不得求值、构图、准入、读文件、重算身份/业务或调用NominalPath。

T121旧Serialize最小改七参构造保InstanceAdmission/GraphAdmission/Explanation?.Evaluation/
Application/QualificationPlanning/Qualification/ChargeValidation全部原引用。显式后三阶段null，
原显式v1完整字节不变；旧v1不会因此自动承载普通诊断。抽internal WriteExplanation复用原
writer顺序；T118已有private投影helpers可最窄改internal，不改DTO/顺序/转义/值/字段。
不新建Domain结果模型或复制另一套来源格式；输出只拥有每次独立UTF8 byte[]。

## 通用字段与引用

以下列表即固定camelCase顺序。nullable显式null，空列表[]，列表/来源/重复保原序；枚举原名，
整数保持整数。每个新double x紧跟xBits/xClass：有限原number/16位小写原64位/finite；
±Infinity/NaN为null number/原Bits/positiveInfinity或negativeInfinity或nan；缺失三者null。
新double数组元素为value/valueBits/valueClass。原result/T121正文不偷偷追加Class。

为避免运行对象循环：InstanceRef为原Id字符串；PlanRef为inputSha256/binding/subsetSha256/
sourceManifestSha256；PairRef为pairIndex/moduleIndex/moduleInstanceIndex/chargeInstanceIndex/
module/charge（后两为原id）。FinalRef/FlightRef/TailRef用PairRef，行本体完整保存在completed
集合；PairPlanRef再含rootOffset/rootCount。引用化不伪造新实例，不重复Data。

Binding/Record/Definition/Unit/Modifier/Expansion/SemanticBinding沿T118/T121完整字段；Record
保table/id/status及全部sources的file(path/bytes/sha256/gitBlob)/line，不去重或排序。
明确不输出Raw/RawLine/完整Data及Modifier.Raw，与原输出约定一致。
FitInstanceValue=value三项/origin/source；AttributeValue=status/value三项/unitId/origin/source；
DeclaredState=instanceId/active/slotIndex；InstanceDiagnostic=kind/path/instanceId/skillTypeId/
actualLevel/requiredLevel。所有details按fieldPath/typeId/instanceId/resourceId/used三项/limit
三项/skillTypeId/dependencies，原固定null仍显式输出；StateDiagnostic.Details实际string照原值。
TypeDogma=record/attributes(attributeId/value三项)/effects(effectId/isDefault)。
EffectMetadata=record/name/categoryId/dischargeAttributeId/durationAttributeId/rangeAttributeId/
falloffAttributeId/trackingSpeedAttributeId/modifiers/status；modifier=function/domain/operation/
modifiedAttributeId/modifyingAttributeId/skillTypeId/groupId/effectId，不输出Raw。

## 全部普通阶段

ChargeResult：plan(PlanRef)/scope/status/completedPairs/attempts/validatedInputs/failure。
ChargePair：PairRef六字段后moduleDogma/chargeDogma/moduleTypeSource/chargeTypeSource。
CompletedPair：pair(完整ChargePair)/family。Attempt：pair/instance(InstanceRef)/instanceIndex/
attributeId/expectedUnit/raw(AttributeValue)/definition。Failure：category/code/message/details/
issues(code/message)/pair/attempt/barrier。保LimitedComplete有限语义，不升级完整兼容。

EffectResult：plan/error/succeeded/coverage/semanticBindings/stateDiagnostics/installationValidation/
skillDiagnostics/hullValidation。EffectPlan：instancePlan(PlanRef)/inputSha256/binding/subsetSha256/
sourceManifestSha256/expansions/coverage/semanticBindings；失败不由coverage造成功Plan。
EffectError：category/code/path/coverageIndex/declaration(原完整EffectError)。
Coverage：instanceOrdinal/effectOrdinal/sourceId/typeId/groupId/categoryId/effectId/name/
effectCategoryId/isDefault/online/overheated/declaredState/typeDogmaSource/effectSource/state/targetCount/error。
StateDiagnostic：kind/reason/code/message/instanceId/details/module/declaredState/moduleIndex/
instanceIndex/dogmaSource/typeSource。SkillDiagnostic：diagnostic/code/message/instanceId/details/origin；
SkillOrigin：target/skill/attributeId/levelAttributeId/requiredSkill/requiredLevel/skillDefinition/
levelDefinition/skillLevel/skillLevelDefinition，values与所有来源原样，诊断等级整数不转double。

InstallationResult：instances(PlanRef)/slots/diagnostics/succeeded。Module：module/declaredState/
moduleIndex/instanceIndex/instanceId/typeDogma/typeSource/dogmaSource。Slot：origin(Module)/slot/
slotIndex/capacityAttributeId/markerReference/markerSource(完整EffectMetadata)。
InstallationDiagnostic：kind/code/message/instanceId/details/origin。
HullResult：plan(PlanRef)/scope/status/checkedModules/diagnostics/sourceFault。
HullModule：module/moduleIndex/instanceIndex/instanceId/typeDogma/rules。
HullRule：attributeId/kind/identifier/value/definition。HullDiagnostic：code/message/instanceId/details/origin。
HullSourceFault：code/message/details/issues/module/moduleIndex/instanceIndex/instanceId/attributeId/
value/definition。全部诊断不论主错误均按原实际列表保留，不重排序成全局首错。

PlanningResult：plan/error/succeeded；error=category/path/rootError(category/path)。
QualificationPlan：application(原阶段引用inputSha256/succeeded)/instancePlan(PlanRef)/
installationValidation(PlanRef)/slots/rootPlan/rigSize/groupPlan/weaponPlan/flightPlan/tailPlan；
internal RigCount不输出。RootPlan：instancePlan(PlanRef)/roots(itemId/attributeId)/
reloadSpans(selectorOrdinal/moduleId/chargeId)/rootPlanSha256，不重复计算Key。
GroupPlan：hardpoints(label/attributeId/members)/groups(groupId/ranges(attributeId/code/members))；
HardpointMember=origin/markerReference/markerSource，保候选库存而不计算值。
WeaponPlan：chargeValidation(PlanRef/scope)/pairs。WeaponPairPlan：completedPair/pair(PairRef)/
installation/rootOffset/rootCount/roots(root(itemId/attributeId)/expectedUnit)。
FlightPlan：pairs；FlightPair=finalPairPlan(PairPlanRef)/completedPair/pair/installation/rootOffset/
rootCount/roots。TailPlan：pairs；TailPair=precondition/pairPlan(PairPlanRef)/flightPlan?/rootOffset/
rootCount/roots。Precondition：pairPlan/pair/completedPair/installation/kind/reason。
不重新Classify，不解析span，不把这些候选根库存当实际历史。

QualificationResult：plan(rootPlanSha256与PlanRef)/scope/isComplete/permitsUserReads/failure/
diagnostics/warnings/resources/reads/completedWeaponChecks/completedMissileFlights/completedWeaponTails/
evaluationQualification。末项来自原Evaluation.Qualification的status/reads/capability，不能推导。
Failure：kind/code/message/readIndex/attempt/capability/details/issues/weaponContext/reloadContext；
ReloadContext=null显式保留，不沿模型JsonIgnore丢字段。
QualificationDiagnostic：code/message/instanceId/details/origin(Slot?)/sources。
Resource：id/unit/used三项/capacity三项/sources/remaining三项/withinCapacity，只读原getter。
Read：readIndex/key(itemId/attributeId)/slot/status/value三项/fault/location/source/planOrdinal；
ValueBits用上述hex，不另输出signed long。Source：item/definition/unit/explicitValue?/origin/
baseSource/modifiers。Capability：readIndex/error/location/planOrdinal。计划ordinal与实际index
分别输出；跳过根不补read，unsupported无伪slot/value，source列表完整保原顺序。
WeaponContext：pairPlan/pair/operation/operandReads/operands三项数组/attemptedValue三项/arithmeticFault。
CompletedWeaponCheck：pairPlan/completedPair/pair/installation/components三项数组(114/116/117/118)/
cycleSeconds三项/volleyDamage三项/turret/missile/reads。
Turret：optimalRange/tracking/signatureResolution/falloff各三项；
Missile：explosionRadius/explosionVelocity/damageReductionFactor各三项。
CompletedFlight：pairPlan(FlightPair引用)/finalWeapon(FinalRef)/completedPair/pair/installation/
speedMetersPerSecond/lifetimeSeconds/hitPoints/signatureRadiusMeters各三项/reads。
NominalPath是新增运算getter，未在业务消费中取得，明确不触发或输出，不冒充完整旧Weapons投影。
CompletedTail：tailPlan(TailPair引用)/pairPlan/completedPair/pair/installation/final/flight?/
reload/reason/nominalDps三项/reads。Tail.Reads仅selector/reload，本阶段之外reads仍在原final/flight。
ReloadResult：inputs/projection/failure/pairPlan/pair/installation/reads/final/succeeded。
Inputs：final/pairPlan/pair/installation/capacityRead/chargeVolumeRead/reloadRead/reads。
Projection：magazineCubicMeters三项/chargeCubicMeters三项/magazineCharges(integer)/reloadSeconds
三项/coldSustainedDps三项/attributeKeys/scope/ruleVersion。
ReloadFailure：kind/code/message/attemptedValue三项/arithmeticFault/details/issues。

除上述明确Raw/Data/internal/NominalPath和引用化关系外，原公开阶段成员全部覆盖；
不裁部分成功行、首错上下文、位值/null/来源或后继，不重算DPS/reload/求和。

## 独立施工与验收

T170不消费T169在途树。Scope4新测试沿真实T113→T114→原charge→application→新planner→
CompileExpandedQualified→原Begin/Consume/一次Complete，再仅反射精确七参Host容器封装原对象；
不手造Admitted/Query/state/业务行。数值/解释各一pipeline，拒绝按原阶段停止。
先用真实普通前置拒绝及消费拒绝复现旧Serialize故障并保存失败；修复后原状态完整保持。
正式T168六输入和完整获批SHA原件可复用，不新捕获；测试比较已取得对象的完整字段及共同
冻结语义，不要求新JSON外壳等价旧Analysis/全graph布局。
核七态分支（冷/消费QualificationRejected分开）、所有诊断、六例选/跳/前pair首错与partial、
实际非有限consumer Attempt原Bits/Class、±0/单位0/重复来源/planOrdinal、两模式共同字段、
稀疏events/slots/reads、文化与交错/独立字节；原显式v1断言及全部冻结消费者不减。
新生产和测试目录与T169接线分域并行，主控完整build/dotnet/handoff。完整产品门控不变。
