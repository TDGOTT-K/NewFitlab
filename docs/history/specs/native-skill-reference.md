# 已有技能不足诊断公开参考

SkillReference只核对原Rifter输入的已有技能不足诊断及公开Analyze/Compile返回。
不修改RequiredSkills、先决队列、普通Host或技能adapter，不决定跨机制首拒绝政策。

## 固定控制与实际返回

六项每次从原请求独立解析，只改变3318/3300；原31文件、其余技能、装备、状态、槽和弹药保持。
所有控制均由真实T113/T114取得Plan，再调用冻结原始Core公开入口，不绕过准入。

| 控制 | 技能变化 | Analyze Errors原序 | 独立Compile |
|---|---|---|---|
| original | 原样，3318/3300均5 | 空 | 成功，有Snapshot |
| omitted | 省略3318 | module.gyro1要求3318等级1 | EVE_COMPILE_COVERAGE |
| zero | 3318=0 | module.gyro1要求3318等级1 | EVE_COMPILE_COVERAGE |
| trained-low | 3318=1，3300=1 | skill.3310/3315/3318要求3300等级2/4/2 | EVE_COMPILE_COVERAGE |
| zero-low | 3318=0，3300=1 | module.gyro1；skill.3310/3315 | EVE_COMPILE_COVERAGE |
| trained-first | trained-low仅把3318移至Skills首项 | skill.3318/3310/3315 | EVE_COMPILE_COVERAGE |

六项Analysis均StaticCoverageComplete=true、Warnings为空、AnalyzeFailure=null。
Compile失败的Message为`Only admitted, resource-valid fixed fitting graphs can be compiled.`，
Details/Issues均null且没有Snapshot。Analyze返回诊断不授予Compile资格。

## 完整字段与独立来源

完整Analysis包括coverage、资源、属性、指标及可见解释；所有double保存为16位IEEE64十六进制。
比较器核全部字段集合、null、数组位置与值位，不只比较Errors或六字段diagnostic。
固定破坏反例覆盖Details缺字段/多字段、Dependencies/Errors/Diagnostics重排、null改数组、
Used及资源数值位改变、Warnings缺字段；已有捕获目录必须拒绝且不触碰旧证据。

计划diagnostic的Kind/Path/InstanceId/SkillTypeId/ActualLevel/RequiredLevel独立保存，
再与公开SKILL_REQUIRED一一核对。Message为`{InstanceId} requires {SkillTypeId} level {RequiredLevel}.`。
Details完整字段是FieldPath、目标TypeId、InstanceId、ResourceId、Used、Limit、SkillTypeId、
Dependencies；ResourceId为skill_level，Dependencies原序为目标实例及skill实例，无AttributeId。
gyro目标TypeId=520，要求技能TypeId=3318，两个身份不可混用。

来源投影保目标类型、技能类型、必需技能/等级声明、技能280原值/Origin及280定义的完整File/Line身份。
独立断言核原文件长度/SHA256/gitBlob、原行文本/JSON、原记录id、声明值的64位及诊断对应关系。
文件哈希和行解码仅在一次验证内缓存，仍逐来源核字段，不把Dependencies称为文件来源或执行trace。
完整Raw/RawLine留在原捕获sources-full.json，不递归提交其重复记录。

省略3318与显式零均为零等级，Origin分别是omitted_skill_policy_untrained和pilot_skill_level。
未训练skill.3318自身不报告先决不足，先决skill.3300仍进入队列；移首改变实例/诊断顺序。
等级改变也影响声明效果、CPU及周期。六项独立冻结，不预设省略/零/重排全字段或数值等价。

## 身份和边界

原请求字节、原manifest/subset/sourceManifest、原31文件及实际加载raw Core独立核验。
identity.json固定直接源SHA和窗口；EffectFixture独立store的provenance规范化与原manifest分开，
原JSONL字节保持，两个manifest不称同一身份。测试不更新期望，Probe每轮新目录拒绝覆盖。
冻结数据是获批首轮真实actual/admission/control/sources/compile的机械组装，未自算旧数值。

本参考未消费诊断到普通Host，不证明完整首故障、安装、资源、动作、技能adapter或产品资格。
Effects/ChargeCompatibility/ActivationApplicability/Installation/Resources五Pending及战斗、注册、
兼容、性能和跨平台门控保持。
