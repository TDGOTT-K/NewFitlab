# 命令式导弹技能静态伤害边

范围：冻结普通dispatch中的660/661/662/668空声明技能分支，解决T127/T128已证的Caracal八条能力拒绝。
不包含1851专精、1730无人机、propulsion、cloaking、战斗、完整技能或配装资格。
依据：T127消息516/517、T128完整coverage及RealApplicationTests，冻结d45e7547
EveFitting.cs:660–669及既有native-application-sources载体，SHA256
e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16；
DogmaGraph.cs:232–260的DogmaScope，SHA256
4e46675756f66e809feb691443eacdb69d9492d9fa32fc6154fa0c142bed07c9。

## 真实合同

普通状态/category gate与空modifierInfo判定之后，source.CategoryId=16、
source.TypeId为3320/3321/3322/3324/3325/3326/25719之一且effect为上述四种，才进入此分支。
这些特殊ID条件来自冻结本身，不从两个测试配装抄白名单。不得额外发明effect name/category/GUID签名。
非空声明仍走现有声明路径；其他命令式效果继续明确拒绝，不把本分支推广成任意技能能力。

目标是charID/OwnerRequiredSkillModifier，skillId为source.TypeId：
匹配target.OwnerId=source.OwnerId且RequiredSkills含此skill，按Id ordinal排序。
这是直接owner范围，不能替换成安装弹药、仅模块或仅弹药过滤，也不伪造semantic payload绑定。
匹配上下文与空目标规则保留；复用现有选择器的共同范围逻辑，必要时只抽一个internal helper。

每个目标追加Id=`<source>.<effect>.<target>`、sourceAttribute=292、operation=6、
PenaltyEligible=false、PenaltyGroup=default、Formula=null的边。
660→114、661→116、662→118、668→117；目标属性映射不能按数字顺序重排。
边在此效果原dispatch位置出现，保实例/效果/目标原序。无目标为ResolvedNoTargets。
读取已经经其他效果修改的292，不再乘一次训练等级、不提前算数、不复制原始SDE数值。

## 共享接法与验收

沿T130已验收的当前应用和同一CompileExpanded。基于实际共享模型增加internal专用技能展开入口，
普通T115空声明仍RequiresAdapter、跨计划拒绝与数据来源绑定不变，不授予外部调用者状态覆盖权。
分类与应用用同一次能力决定，保原coverage/state/target count/semantic；拒绝不发布部分Plan。
五Pending、安装/容量/弹药/动作资格和所有产品门控保持。

T131验证所有Caracal合法变体的完整共同图、全部观察根与解释原边，逐字段/顺序及64位，不裁边。
资源边消费T130产物；Rifter原成功与参考拒绝分别核查，应用成功不得推断其完整输入资格已通过。
控制以真实准入证明可达，核四属性映射、多个技能源/目标、空目标、不匹配owner/requiredSkill、
冻结特殊条件内外、非空声明、其他声明改变292与不重复等级缩放、同Plan对象及普通显式空声明拒绝。
当前EveFitInstance.OwnerId恒为pilot，实例准入总创建pilot；普通公开输入不能产生异owner或缺owner。
保共同范围helper中的owner相等条件；公开控制核同owner跨ship/module/charge/skill范围、
不同requiredSkill与空目标，并记录异owner/缺owner的不可达来源。不得手造Admitted对象或扩大API
来伪造输入覆盖，也不得宣称已验证多owner输入；后续实际支持多owner时另验相应负例。
旧Caracal八adapter拒绝测试是已实现能力的历史边界断言，可据本次新增实现改为实际成功/原来源核验；
保旧失败及T127显式入口RequiresAdapter断言，不修改任何冻结图/根数值期望。
T130实际产物OnlineResources/OnlineResourceEdgeTests.cs中Caracal旧adapter负例同样按新增能力演进，
精确授予该文件，保其资源边及所有Rifter/逐位断言；不扩其他资源测试文件权限。

T131消费T130并验收演进后的应用；T129直接消费T127参考与T131当前应用。
原T128/T130提交与验收保留，发生实际blob演进后由新任务覆盖，不伪造旧blob刷新accept。
固定build/dotnet/handoff，完整重测试错峰；新API名称在读取T130真实产物后核定，不制造平行服务族。
