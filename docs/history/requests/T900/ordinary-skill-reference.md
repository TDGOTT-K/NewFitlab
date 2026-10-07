# 已有技能不足诊断的公开参考

普通实例已完成六对RequiredSkills、1000技能预算、先决队列和原序SkillRequired诊断；
普通主路径尚未消费这些诊断。T148只建立公开参考和完整字段/来源证据，不写新adapter、
队列或Host政策。沿稳定数据/实例与已有公开捕获，独立于T144/T145/T147及其草稿。

## 当前字段与冻结来源

当前EveFitInstanceDiagnostic为Kind/Path/InstanceId/SkillTypeId/ActualLevel/RequiredLevel。
冻结EveFitting430–446按最终实例原序、各实例六对RequiredSkills原序追加FitIssue；
未训练技能自身不报告先决不足，先决实例仍进入队列，不排序或去重诊断。
Code/Message/Details及全体Errors位置仍须公开实跑，不能用源顺序猜完整Host首错。

直接最短链：EveFitting172–178、236–257、313–319、430–455、1033–1055；
EveRequiredSkills全文17行、Fitting/Contracts63–66、Attributes1–9、EveSourceTemplates。
完整SHA分别见封存manifest；主控已核EveFitting
`e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16`、
RequiredSkills `5a00c3c1d77126ec19ead8cf22946a12822a04faac86d507aca300ff7a299749`。
普通相关接口/测试及声明效果链可自主有界补读，记录窗口/身份/理由，不逐方法审批。

预期投影可由原计划补齐，但不能用投影生成旧期望：Kind对应SKILL_REQUIRED，
Message格式`{InstanceId} requires {SkillTypeId} level {RequiredLevel}.`；
Details为Path、目标实例TypeId/id、ResourceId=skill_level、Actual/Required转double、
SkillTypeId及原序Dependencies=[InstanceId,skill.SkillTypeId]。没有AttributeId字段。
gyro目标TypeId520与SkillTypeId3318不同；Dependencies不是文件来源或动态执行流。

## 六个固定候选

原Rifter请求/31文件完全只读，以每次新解析的原请求派生：原样基线；省略3318；
显式3318=0；3318=1且3300=1；3318=0且3300=1；前一3318=1/3300=1控制仅把3318
移至Skills首项。其余等级、装备、状态、槽/弹药和原数据均保持。
先报每项T113/T114与公开Analyze实际成功/拒绝/异常、完整Errors/Warnings及Details序，
再由主控确认可成立冻结范围。新增六个独立公开Compile观察，保实际异常/Issues/no Snapshot，
不得从Analyze推算可编译或要求技能诊断样本ExportGraph成功。

3318与3300改变已迁移声明效果及CPU/周期；公开实际可见coverage/资源/traces要完整保留。
省略与显式零的技能280来源不同，不预设全字段/hash/图等价；重排影响队列及边序，
不预设所有根逐位相等。原实例Diagnostics与技能280原值/Origin单独来源投影，
对每条issue保原诊断及目标实例/技能定义/先决声明来源，来源不称执行trace。
若T113/T114拒绝，保真实错误/no Plan且不执行旧入口；本卡不授权绕过准入。

六候选已真实T113/T114成功，主控亲读Cases/Capture/Sources及原来源断言，独立核原31
长度/SHA/blob/请求/manifest、原始Core与五源码、完整source-full的原记录/行/位/身份，
六公开Analysis均StaticCoverageComplete=true且Warnings空。Errors原样0、省略/零各1，
trained-low/zero-low/trained-first各3，完整Details与原diagnostic一一对应且序不同。
省略/零为module.gyro1；trained-low为skill.3310/3315/3318；zero-low为gyro/3310/3315；
trained-first为3318/3310/3315。原样Compile成功有Snapshot，其余真实EVE_COMPILE_COVERAGE，
完整Message/null Details/Issues/no Snapshot保持。可从原round1机械冻结完整actual/control/
admission/sources/identity及六Compile，完整原来源仍单独保留与精确核查，不自算数值或裁字段。
EffectFixture规范化provenance的store-manifest与原manifest分开，不追称两个身份相同。
这个批准不代表消费者、当前主线验收或完整Host首故障等价。

## 可审查产物

复用ChargeCapture.Control、独立EffectFixture与CalibrationCapture.Options，新增局部Capture/Probe。
每轮新目录拒绝覆盖，保存原新请求、input/manifest/原31文件身份、实际加载raw Core和直接
源SHA、真实T113/T114及完整Analysis/异常四字段/null、六Compile输出。测试不更新期望。
首次报告后再机械冻结完整旧返回，IEEE64位、字段集合、null、全部数组序不能裁或放宽。
固定比较器破坏反例核漏Details字段、Dependencies/诊断重排、null与数值位不能误过。
不以现有简化diagnostic相等替代全公开字段核查，不自算旧数值或把源码提示写成实测结果。

仅独立SkillReference新目录、native-skill-reference规格与requests/T148；不改公共捕获/夹具、
旧参考、实例/应用/Host/台账/门控，不递归提交store/31副本/生成evidence。
固定SDK/锁/源/audit与首次数字前Seal；完整180/600/60须唯一窗口明确授权。
真实技能问题的主路径消费另卡决定，不自动授予完整首故障/安装/动作/资源、五Pending、
兼容、战斗、注册、性能或产品资格；未知产品取舍仍保留给客户。
