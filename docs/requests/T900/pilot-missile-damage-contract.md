# 已核导弹角色标量的可信后置绑定

T131真实定向41项中11失败，冻结Original111边而原生91边；缺20条角色伤害绑定。
原失败留.tools/T131-targeted-recovery.log及TRX，不删边、挑根或改冻结期望。
主控亲读冻结EveFitting.cs339–356、740–749及当前可信模型、图消费者、身份和解释。
冻结d45e7547，EveFitting SHA256 e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16。
这是T131同一施工树的有界追加机制，解决已证完整Caracal合同缺口，不展开其他导弹/战斗规则。

## 规则与共享接法

普通dispatch及在线资源边之后，按输入模块原序，Online、有OtherId、group非481/589/4807、
typeDogma全部效果引用包含101（不额外要求它为default）的模块，按114/116/117/118追加四边：
Id=<module>.pilot-missile-damage.<attribute>；SourceId与TargetId均为原OtherId，SourceAttribute=212；
TargetAttribute为该属性，operation4，PenaltyEligible=false，EffectId763，PenaltyGroup=default。
Formula是reference(pilot,212,RequirePositive=true)，无constant及子参数。
不能把SourceId换成pilot或提前读取/乘上原SDE值；212消费整个普通dispatch后的最终角色值。
没有升级模块也保留角色标量绑定，offlining仅移除其自身角色212贡献，不移除其他在线发射器绑定。

增加Effects/PilotMissileDamage/可信后置producer和同Plan内部固定展开factory。
EffectSource绑定触发此规则的原101记录，保模块/弹药/公式引用及来源，不伪造763数据记录。
冻结这里只硬编码边标识763、不读取其SDE记录；T113真实数据有101而无763，公开参考仍成功。
Plan/边EffectId固定763，EffectSource.Record.Id为101的区别须明确说明；原数据绑定和触发来源原对象保留。
101引用及记录由准入保证，不另造缺763拒绝。必需定义/无值来源缺失明确Capability拒绝，
不发布部分Plan；原coverage/semantic保留。不修改原manifest/冻结夹具来迎合实现。
必需定义为212与四个目标属性；实际公式值来源检查pilot212显式值或声明默认值，
不能因charge212没有显式值就拒绝：该保留source字段不是公式实际输入，不增加它的求值依赖。
只消费已准入OtherId关系，不重复准入，不增加样本TypeId/额外元数据签名。

固定后置Plan.SourceId为原模块Id，EffectId=763；普通763与后置763可在同模块同时存在。
仅固定private后置构造设置internal IsPilotMissileDamage，普通展开不可外写此标志。
可信CompileExpanded按(selection,内部阶段bool)去重；显式Compile恒false，原pair重复拒绝不变。
同阶段重复普通/后置展开仍按原Selections及selections[index]拒绝，跨Plan仍优先拒绝。
不伪造SourceId，也不取消provided分支检查；核同源两阶段、重复两种阶段及多模块原序。
SelectionSha256继续只绑定原序SourceId/EffectId，不宣称表达阶段；GraphSha256绑定实际边与公式。

EveDeclarativeEdge公开Formula成员仍为object?且公开原构造不变；新增internal有类型
AttributeFormula载体供固定factory使用，公共调用者不能写它。普通声明、在线资源、四技能边仍null。
CompileExpanded把该载体传给既有Dogma AttributeModifier.Formula；复用原算术/正值故障，不另算数。
GraphIdentity保原null公式编码，新增公式必须编码实际operation/reference/RequirePositive及所有字段，
同形公式变异不能共享图身份。按当前固定叶公式实现即可，不增加任意外部公式输入入口。
解释沿同一Query.ExplainInitialEvaluation，保原边SourceId/属性及真正pilot212公式依赖与事件，
不先Evaluate再Explain，不把公式来源伪装成普通source读取。

## 精确权限与验收

在当前T131既有权限外，增加上述producer目录及独立NativeFitting/PilotMissileDamage/测试、
Graph/EveNativeGraphAdmission.cs、Graph/EveNativeGraphIdentity.cs、
Reference/ReferenceProjection.cs和native-pilot-missile-damage规格。
ReferenceProjection.Edges升级为逐字段公式比较，保全部已有实例/边/根/顺序断言；不能忽略公式，
普通null边与所有现有严格比较器反例保留。不改FrozenFitReference或冻结图/根期望。
现有Explain消费者先核实际能力；若有真实缺口写最小请求，不预授予整个Graph或Host路径。

T131卡、机器图及本合同同步；原launch/task_spec与回执保原身份，不追认旧权限已包含新增文件。
旧执行树scope遇新增范围的stale失败如实留存；主控用当前授权scope及逐提交路径另核。
四技能原控制、七Caracal合法变体完整111/105等图及全部根64位、来源/解释原边都继续验收。
新增真实准入控制核Online/OtherId/101/group排除、原序、无升级仍绑定、多个升级最终212只绑定一次、
公式正值故障和数据缺失；无法公开到达的关系负例记录类型保证，不手造Admitted。
公式字段/正值要求/引用变异须使严格比较器或身份检查失败，不增加随机穷举。
真实Caracal无763记录仍须全图通过；普通763存在/不存在不改变后置规则的触发来源，
同源两阶段控制仍同时核原763声明来源与合成101触发来源。原12项错误合同失败保留，不追认。
五Pending、安装/容量/状态资格及产品门控不提升。固定build/dotnet/handoff不变，重测试错峰。

T131必需产物追加固定producer、PilotDamageTests及对应规格，按当前机器图核查，原launch身份不改。
T131演进T127的ReferenceProjection，原FrozenFitReference、固定输入/来源及期望保持；完整原参考回归
与新严格公式比较由T131当前源码验收覆盖。因此T129机器依赖为T131/T132，T127仍是其必读参考，
不因旧比较器blob变化阻塞新消费，也不伪造T127旧stamp刷新。后继必须保原比较器反例和全部根。
