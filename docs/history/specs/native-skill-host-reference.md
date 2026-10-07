# 技能不足与普通资格公开组合参考

SkillHostReference消费已接受的T148技能来源工具及T145组合参考通路。
十个候选各自重新解析原Rifter请求并省略3318，其余变化限定于ordinary-skill-host-reference合同。
只交付公开参考，不接普通Host、不实现技能adapter、不改变首故障产品政策。

## 首轮实际返回

十项T113均成功；前八项T114成功，末两项State拒绝且无Plan。

| 候选 | 公开Analyze | 独立Compile |
|---|---|---|
| skill-bad-pair | EVE_CHARGE_INCOMPATIBLE异常 | 同异常 |
| skill-unsupported-pair | EVE_WEAPON_UNSUPPORTED异常 | 同异常 |
| skill-state-after / before | 完整Analysis；MODULE_ACTIVE_NOT_APPLICABLE、MODULE_OVERHEAT_NOT_APPLICABLE、SKILL_REQUIRED原序 | EVE_COMPILE_COVERAGE |
| skill-occupied | 完整Analysis；SKILL_REQUIRED、SLOT_OCCUPIED原序 | EVE_COMPILE_COVERAGE |
| skill-offline-rig | 完整Analysis；SKILL_REQUIRED、RIG_OFFLINE原序 | EVE_COMPILE_COVERAGE |
| skill-declaration | 完整Analysis；SKILL_REQUIRED，coverage不完整 | EVE_COMPILE_COVERAGE |
| skill-adapter | 完整Analysis；SKILL_REQUIRED，coverage完整 | EVE_COMPILE_COVERAGE |
| skill-structure-after | 独立旧入口EVE_CHARGE_INCOMPATIBLE异常 | 同异常 |
| skill-structure-before | 独立旧入口EVE_ITEM_STATE异常，Message=gyro1 | 同异常 |

六项Analysis的Warnings为空，五项StaticCoverageComplete=true；declaration为false，effect89的
coverage记录为unsupported_static/Reason=DOGMA_OPERATION/MatchedTargets=null，不补造公开异常。
adapter的skill.25718/effect1851为resolved_no_targets、MatchedTargets=0；原零技能及来源保持。
十项Compile均失败、SnapshotPresent=false，异常Details/Issues均null。
四份Analyze异常Analysis/Details/Issues均null，不重建中间累加诊断。

bad-pair成功计划保三条原技能诊断（209还有自身技能要求），其余成功计划各一条。
两个状态重排候选的Errors原序相同，但完整对象各自独立保存，不声称整体或数值相等。
末两T114错误Path分别/items/3/active、/items/0/active，Detail为
`Active/overheated requires Online.`，Source=null；来源与PairSources均null，不伪造Plan。

## 输入与准入

两种数据控制分别将typeDogma484的effect34引用isDefault置false、dogmaEffects89首modifier的
operation置257。所有重复来源的同一记录同时修改，保全部引用、原新JSON对象及精确原新行。
其余八个候选保持31原文件和原manifest。派生文件的长度/SHA/blob及subset重新核验，标ALTERED CONTROL。
EffectFixture的store另行封存provenance；原数据身份与store-manifest分开记录。

各项先执行真实T113/T114并保存完整错误及PlanPresent。一般准入拒绝不调用旧入口。
仅skill-structure-after/before允许在原31文件独立store上分别调用公开Analyze/Compile，
明确标IndependentPublicObservation、准入拒绝与无Plan，不授予生产绕过。

## 捕获与比较

公开Analyze保存全部Analysis或异常Code/Message/Details/Issues/null；Compile由另一EveFitting
独立调用，保存Succeeded、SnapshotPresent及全部异常字段。double统一为原始IEEE64十六进制位。
SkillCapture/ChargeCapture及SkillJson比较工具复用原实现；比较字段集合、null、数组位置和值位。
测试不能更新期望；每轮捕获只写新目录，已有目录即拒绝。

成功计划独立保原diagnostic、RequiredSkills、技能280值与Origin、声明状态、完整实例属性及
effect引用和modifier声明来源，另外保pair原始来源；这些是输入/声明来源，不是执行trace。
来源核查局部缓存文件哈希/解码，但逐引用核File全部身份、Line、RawLine、Raw、记录id和值位。
完整重复Raw/RawLine、store及31副本只留原捕获目录，不纳入源码提交。

原请求/manifest/subset/sourceManifest/31文件及实际raw-loaded Core独立核查；十个直接源完整SHA
与有界阅读窗口固定在identity.json。数字前首次1081Seal，后续仅Check，参考资产不重建或重封存。

本参考不授予完整首故障、技能adapter、安装、动作、资源或产品资格。
Effects/ChargeCompatibility/ActivationApplicability/Installation/Resources五Pending、兼容、战斗、
正式注册、性能和跨平台门控保持。复现入口见docs/requests/T149/reproduction.md。
