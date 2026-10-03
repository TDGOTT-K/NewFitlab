# 普通导弹角色伤害标量后置绑定

普通dispatch、技能边和online资源阶段之后，按输入模块原序选择Online、有OtherId、
group非481/589/4807且全部typeDogma效果引用含101的模块，不要求101为default。
每模块按114/116/117/118追加四边，Id=`<module>.pilot-missile-damage.<attribute>`，
SourceId与TargetId均为原OtherId，SourceAttribute=212，TargetAttribute为该伤害属性，
operation4、PenaltyEligible=false、EffectId763、PenaltyGroup=default。

固定公式是Slot/reference(pilot,212,RequirePositive=true)，没有常量和子参数。
边SourceId仍是原charge，不通过改source为pilot伪装无公式边。角色212消费所有普通效果后的最终值，
原charge212不成为计算依赖；没有升级模块也绑定，升级模块离线只移除其自身贡献。
不提前计算、不读取SDE原值代替图值，所有正值检查/数值故障由已有Dogma/Kernel公式算术执行。

Plan.SourceId为模块、Plan/边EffectId为763；EffectSource绑定真实触发101原记录，
其Record.Id为101。冻结本段硬编码763且不读取763元数据，固定T113真实Caracal数据没有763。
不得伪造763来源，也不能用缺少这个无依赖记录拒绝真实输入。101的存在由已准入typeDogma引用保证。
缺212/四伤害定义，或pilot212/目标伤害无显式值且无默认值，分别明确
PILOT_MISSILE_ATTRIBUTE_MISSING/PILOT_MISSILE_VALUE_MISSING，完整coverage保留、失败无Plan。

## 可信模型、消费和身份

EveDeclarativeEdge保公开原构造与object? Formula；internal有类型AttributeFormula承载固定只读叶公式。
外部调用者不能赋值该载体，普通声明/资源/四技能边仍无公式。只有private后置构造设置
internal IsPilotMissileDamage。同Plan全部展开交CompileExpanded，公式直接交AttributeModifier。

重复检查区分(selection,可信pilot阶段)：显式Compile恒为普通阶段，重复显式/普通/同pilot阶段
仍返回原Selections及selections[index]。同源普通763和后置763允许并存，各保来源记录。
跨Plan仍优先DataBinding拒绝，不新增公共phase或任意状态覆盖。

SelectionSha256保持原序(SourceId,EffectId)，不表达阶段；GraphSha256表达实际全边和公式。
原无公式编码仍单字节0，有公式为1，随后Int32 operation、可空64位constant、可空reference
（存在位、UTF8长度字符串item、Int32 attribute）、RequirePositive、Int32参数数及递归参数编码。
相同公式字段变异不能共享图身份。没有增加外部任意公式输入入口。

ExplainInitialEvaluation独立执行同一Query的原始回放；事件保原边SourceId/属性和触发记录，
Formula RelatedKey指向真实pilot212依赖，不伪装普通charge212读取，不靠提前Evaluate生成解释。

## 验证范围

七Caracal合法变体保完整111/105/111/112/111/111/116边及全部503/501/505/505/503/513/513根，
严格逐字段公式比较及数值逐64位；既有严格比较器反例和Rifter成功/状态拒绝不改。
真实准入控制覆盖条件内外、模块原序、nondefault101、无升级/多个升级/离线升级最终标量、
非正公式故障、缺定义/值、无763元数据、同源双阶段、各类重复拒绝与公式各字段比较/身份变异。
关系由T114准入保证，不绕过构造手造坏OtherId。五Pending及完整安装/容量/状态/产品门控保持。
