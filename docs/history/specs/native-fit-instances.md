# 普通配装输入与实例准入

`NEngine.Admission.NativeFitting.EveFitInstanceAdmission.Compile(requestJson, admittedData)`
接收 UTF-8 原字节或字符串，以及 T113 公开准入取得的 `AdmittedEveStaticData`。
成功返回不可由外部构造的只读 `EveFitInstancePlan`；失败返回枚举类别、实际字段路径与原因，
数据错误可携带原记录及完整来源。生产入口不使用旧引擎、Git、旧数据加载器或测试程序集。

## 身份与输入

计划记录实际输入字节 SHA-256，并保留数据 Binding、manifest/subset/sourceManifest 三种独立身份。
字符串入口对字符串编码为 UTF-8；输入哈希不是冻结引擎规范化后的 FitHash。
计划持有完整已准入数据和完整属性定义，保留 Name/Unit/default/stackable/min/max 属性 ID。
对外没有可写实例、字典、列表或公开计划构造器；输入边界取得所有权。

schemaVersion 省略使用冻结默认 1；显式版本必须是 1，buildNumber 必须匹配数据。
omittedSkills 必须明确为 untrained。集合省略为空，显式 null 为结构错误。
Items 至多 128，Skills 至多 1000，实例身份不排序、不改写、不规范化。
身份为 1～80 ASCII 字符，首字符是字母或数字，其余仅字母、数字、下划线、点、减号。
Name 可省略/null；给定时非空白且至多 120 UTF-16 单位。Tags 至多 32，唯一、非空白且每条至多 80。
Notes 至多 8192 UTF-16 单位且无 NUL；FolderId 至多 120，无控制字符或首尾空白。

仅普通 category6 舰、category7 模块、category8 弹药身份、category16 技能在本入口范围内。
slotIndex 为 0～31，省略为 0；Online 省略 true，Active/Overheated 省略 false。
Active 或 Overheated 要求 Online=true。Active 保存在独立 DeclaredStates 中，不增加旧图 item 字段。
特殊舰 group963/1305、非空 Subsystems/Drones/Fighters/Implants/Boosters、非 null TacticalModeTypeId、
mutation、Inventory/context/metricContext、isDynamicType=true 返回明确能力限制。
未支持字段返回能力限制；错误种类、重复字段、非有限数值及非法结构不能静默忽略。
isDynamicType 的未结构化字段在此验证，检查原记录的全部来源。

## 冻结实例语义

pilot 首个，Type/Group/Category=0，owner=pilot、ship=ship、location=null、online=true。
四个基值按 192/1267/1277/458 次序取 1373/group1 的显式属性，不使用默认值。
192 要求无单位、0～100000 整数，经 Int32 再转 double；1267/1277 无单位且为正值，458 单位 1 且为正值。
Origin 为 sde_character_type_1373/&lt;attribute&gt;，原数据记录与全部来源同时保留。

ship 第二个，location=pilot。Items 原序追加 module.&lt;id&gt;，紧随 charge.&lt;id&gt;；
location 分别为 ship/module，OtherId 双向，所有实例 owner/ship 固定。
模块和弹药继承请求 Online/Overheated，ship Online=true/Overheated=false。
每份同型实例独立拥有属性与必需技能字典。

typeDogma 显式值保留原顺序、64 位与 typeDogma:&lt;type&gt;:&lt;attribute&gt; Origin。
缺 typeDogma 是冻结空默认，不等于缺类型。types capacity/volume/mass 分别映射 38/161/4，必须非负。
冲突使用冻结 IEEE 数值相等；已有显式值不移动、不覆盖，因此 -0 不被相等的 +0 改写。
新增值沿 capacity/volume/mass 次序追加，Origin 为 types:&lt;type&gt;:&lt;field&gt;。
所有必要类型/定义必须真实存在；不补缺失定义或源值。

RequiredSkills 按 (182,277)/(183,278)/(184,279)/(1285,1286)/(1289,1287)/(1290,1288) 次序读取。
skill 值为 ±0 时无要求且不强求 level；非零 skill 是正 Int32 整数，level 为 0～5 整数，不能重复。
队列先给定 Skills 原序，再各实例必需技能首见序，并逐项补先决技能；seen 去重，循环有限结束。
第 1001 个不同可达技能明确预算失败，不新增全局循环拒绝。
skill.&lt;type&gt; 为 category16/location=pilot，280 为给定等级或 0，Origin 分别是
pilot_skill_level / omitted_skill_policy_untrained。等级不足产生 SkillRequired 诊断。
沿冻结规则，未训练技能实例自身不产生先决等级诊断；其先决实例仍进入队列。

## 验证与后续责任

四份原请求的 16/520/19/523 个实例逐字段、顺序、原位与 Origin 对照冻结 snapshot。
完整定义逐字段对照已准入数据，snapshot 裁剪定义不能替代完整集合。
合法模块重排测试只从 T113 封存原文件合并独立 SdeStore，再由冻结 EveFitting 重新生成期望图。
合成控制数据经 T113 真实公开入口、同 31 路径布局和独立哈希取得准入，不绕过生产门槛。
固定控制包括 null/字段/身份/状态/来源、±0、六对技能、循环/共享依赖、1000/1001 边界和所有权。

Effects、ChargeCompatibility、ActivationApplicability、Installation、Resources 都是 Pending 枚举。
该计划不计算效果、根、指标，也不保证武器/弹药 family、匹配、安装、CPU/PG 或运行资格。
缺少训练等级的诊断不等于完整配装无效判定；后续准入需完成剩余责任。
