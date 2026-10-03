# 有界普通效果自动分类与选择

`EveOrdinaryEffectApplication.Compile(instances, data)` 消费真正 T114 实例计划与同身份 T113 数据，
在冷路径按原实例/effect ordinal 自动分类，调用现有 T115 声明链。
生产不读取旧 DLL、Git、snapshot、清单缓存或文件，不改变 Host/CLI 或现有图生产接口。
效果分类、声明展开、整图消费和完整配装资格是不同职责。
当前为未验收候选：冻结公开 Compile 有资格门控且 ExportGraph 已裁剪定义，
无法满足原五个固定样本的完整冻结图验收；失败及最小复现见本人 requests/verification.md。

## 输入身份、来源与所有权

先比较 Binding 全字段、SubsetSha256、SourceManifestSha256；不同对象的相同身份可用。
身份失败没有任何实例/effect coverage 或 semantic 前缀。
成功 Plan 不可外构，持有原 InstancePlan、Data、InputSha256 和完整数据身份。
所有实例 coverage、effect coverage、选择、Expansion 及 semantic 列表只读。

实例 coverage 区分 PilotSkipped、TypeDogmaMissing、EmptyEffects、HasEffects。
每项保留原实例 ordinal、原实例对象和原 DeclaredState；absent 为 null，不能改写为声明 false。
pilot 的 TypeSource 为空，但其属性的原来源仍由原实例保留。
非 pilot 保留原 typeDogma、group、category 记录；effect coverage 再保原 reference、effect metadata，
各记录的全部文件/行/raw 来源沿原对象保留，不合并相同 ID 的不同来源。

选择含 SourceId、EffectId、InstanceOrdinal、EffectOrdinal 与实际 T115 Expansion。
effect 循环保留原 ordinal，不另行去重。当前 T113 在 Plan 之前拒绝重复 reference，
因此不能宣称已取得重复 Plan/Expansion 的实测证据，也不手造 Admitted 来制造该样本。
现有 T116 消费者仍拒绝重复 `(SourceId, EffectId)`，本接口不替它改规则。
无目标声明保留成功选择及空 Expansion。

## 有源有限签名

具体20源/83对与60 effect 原结构见 [签名契约](../requests/T126/signature-proposal.md)。
它来自同31原文件的公开双 Compile、两份真实请求和已封存冻结 dispatch；
既不是效果 ID 白名单，也不开放整个 category0/4 空间。
源 TypeId/GroupId/CategoryId 与源/effect 对必须匹配；effect ID、Name、category 及关键 metadata
必须逐字段匹配。语义 metadata 的所有原成员都锁定存在和值，含 guid 的 absent/null/空字符串区别。
仅 description/displayName/iconID/published 不参与资格；不锁整个数据文件 hash 或属性数值。

modifier 保留原 count/order/domain/func/modified/modifying/skill/group/effect 字段和原有效 operation。
合法的新 tuple、额外成员、非空 cardinality 变化拒绝。
原必需属性/过滤器的成员缺失和 operation 的缺失/非法 Int32，交真正 T115 报告原故障。
分类器不复制 Operation→Resolve→Bind；不能把其失败掩成 Signature 拒绝。
原结构整体变 empty 时保留空 adapter 分支资格，不能提前以 count 不符拒绝。

数值、实例 ID、原序、default、Online/Active/Overheated 可以变化，但不能绕过结构签名。
签名表没有外部注入入口，准入对象不能被手造来绕开 T113/T114。

## 分类与失败优先级

在身份之后按原序处理，132 且 source category16 直接 ExternalSkillState，七 marker
12/13/11/2663/16/40/42 直接 InstallationMarker；均先于状态和声明 operation。
特殊识别按已审447–692及28 dispatch窗口保留。未审 Validate/生成 helper 明确能力拒绝，
尤其 Validate-before-state 不能被 inactive 吞掉。
JumpPortal、6753/context、Defender、DeployedProbe 与其他特殊 helper 不在成功签名空间。
这些拒绝不声称执行过旧验证，也不伪装成旧引擎继续式 unsupported coverage。

其余只有完整有限签名匹配后才解释普通 gate：

- category4 且离线为 InactiveState。
- category5 且不热为 InactiveState。
- category1/2 且非 Active 或非 default 为 InactiveState。
- category0 不被 Online/Active/Overheated 筛掉。

仅在该 gate 求值时将 absent Active 解释为 false；原 null 状态仍保留。
gate 后的 9/34/101 且 category1/2 为 OutsideStaticProjection；其余按 category、empty adapter、
声明的顺序处理。只有真正到达 empty 分支才报 IMPERATIVE_EFFECT_ADAPTER_MISSING。
未知 category 的合法 metadata 变化属于未审签名能力拒绝，不能默认为 inactive。
不复制 JumpPortal 的默认例外或声称其生成链已验收。

全部 effect 成功后才发布 ApplicationPlan。任何后项失败都没有部分 Plan/选择/边结果。
失败只保已取得的只读实例/effect coverage 与 semantic 前缀；失败 effect 不添加成功 coverage。
Error 区分 DataBinding、Capability、Declaration，保 Code、原路径、两个 ordinal、原实例/state、
reference、typeDogma/group/category/effect 来源及原 T115 DeclarationError。
失败前与失败 effect 内已取得的 semantic 按原序保留。

## 有界验证与未支持项

五个固定 Rifter 样本为原请求、仅模块逆序、全部模块离线、全部 Active、全部 Overheated。
后两者保持 Online=true；原请求保原 UTF8 字节，四变体只改固定字段。
期望由同31文件合并的真实 Store 和冻结 `Wire.Parse`/`EveFitting.Compile` 重新生成，
直接取得完整 ExportGraph.Graph 与 Analysis.Coverage/SemanticBindings。
逐字段比较全部 definitions/items/关系/边/coverage/semantic，保原64位属性值和顺序。
T116 仅在测试消费成功选择，比较原生身份及固定有序 ship/37 和三炮各51/54/64/158/160，
共16根/80结果，不补零或裁剪 fault/location。

Caracal 原请求保19实例/64效果/8真实 missile 技能空声明；首拒绝为原 instance17/effect2，
skill.3321/effect660，之前54 coverage 及 semantic 保留，不发布 Plan、不删除技能。
24个固定控制输入从真实签名定向变异，沿31文件布局双准入；没有假测试 ID 成功行。
重复 reference 控制准确断言 T113 DuplicateAssignment 的原位置；同原合法选择重复原样交
现有 T116，检查其第二位置拒绝。控制修正后尚需局部复验，原全量失败仍保留。

raw→patched 全1081项参考先封存；固定 build180/dotnet180/handoff60，数字后只核参考身份。
五 Pending（Effects/ChargeCompatibility/ActivationApplicability/Installation/Resources）保持。
本接口不证明完整配装、安装/资源/武器弹药匹配、运行资格、图/查询默认策略、Host/CLI自动接图、
战斗 adapter、正式注册、大规模迁移、跨平台或性能。相关门控维持原契约。
