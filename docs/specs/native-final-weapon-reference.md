# 常规最终武器资格公开参考

范围是原Rifter484/178、Caracal501/209和三个单字段控制。消费T155已接受的完整来源辅助及
稳定T113/T114 API；不依赖T156生产产物。只准备参考，不迁移生产、Host或图资格规则。

| 固定输入 | 原唯一控制 | 两入口结果 |
|---|---|---|
| rifter-original | 无 | 完整Analyze及独立Compile成功 |
| caracal-original | 无 | 完整Analyze及独立Compile成功 |
| caracal-skill-damage-negative | type3324/292：5→-100 | EVE_WEAPON_VALUE，launcher1 |
| rifter-tracking-zero | type484/160：417→0 | TURRET_PARAMETERS，原Message |
| caracal-explosion-radius-zero | charge209/654：140→0 | MISSILE_APPLICATION_PARAMETERS，原Message |

入口来自冻结提交d45e7547f6daba2a9d94707ac30d85b2e60b59c8。Analyze与Compile各用新EveFitting、
useAnalysisCache:false，分别Wire.Parse同一原UTF8请求；Compile不从Analyze派生。成功完整保留
Analysis；独立Compile保Analysis、Source、FitHash、GraphHash、ExportGraph、EvaluateBase。
投影异常与Compile成功事实分开保留。拒绝返回为null，仅保真实Code/Message/Details/Issues；
三个固定异常的Details/Issues均null，不补Errors、Warnings、图或数值。

所有double由CalibrationCapture.Options/DoubleBitsConverter编码十六进制64位；原Raw/RawLine
数值保原位，HullJson比较完整字段、null、原数值位、编码64位、数组与来源顺序。
原请求技能等级、舰体、Online、Items及属性顺序保持。全部同ID occurrence核原新RawLine及
完整记录，恢复目标value后严格等原记录，其余行逐字节等原；provenance仅更新受影响sibling
哈希，其他字段不变。两正例31文件及manifest不重写。

正式捕获保完整T113 Data、T114 Plan、全实例/定义/来源、三种manifest/subset/sourceManifest
身份和input字节，准入无Plan时停止该例旧入口。WeaponFixture按原manifest首次记录合并，
重复记录核JSON，表/ID排序生成测试ZIP；WeaponStore逐entry及原Import显式LF输出核字节，
实际ZIP/store、首记录/重复合并顺序留捕获目录，不称官方archive。

来源库存保现有原配对及最终51/64/四伤害、54/160/620/158、654/653/1353，保SdeValue、实例
Value/Origin/Source与定义。Caracal另保技能3324的292/280、typeDogma、非default effect668、
完整effect定义、要求技能目标/等级及OwnerRequiredSkill operation6绑定。库存不是运行trace；
不写第二份伤害/周期公式或手算数值期望。

新Capture/Probe源及程序集/PDB、raw/loaded Core/PDB、冻结直接源码SHA、固定SDK/global.json
及原/新锁保存。identity记录可跨工作树核查的输入/源码/原Core身份，runtime-identity另保本次
真正执行的Capture/Probe程序集身份与副本；运行程序集哈希不能当跨工作树源码等价条件。
原1081资产在数值前后只Check，不重封存或重建。

五份observed与identity只有主控审查正式捕获后明确批准才机械复制原字节，freeze拒绝覆盖。
测试只读冻结文件；覆盖两个成功及三个拒绝的双入口、完整独立编译投影、唯一变化和来源身份。
比较器破坏反例覆盖漏字段、null、64位、数组序、来源序/字段、异常Message和原数值±0。
旧十二合法完整图/全部根、旧参考及全部原断言保持。

当前固定build/dotnet/handoff为180/900/60秒，开发prepare/probe不等于参考接受或产品验收。
不扩flight/reload/beam/晶体/Vorton/entropic/combat、不授予无弹药资格或全局首错等价。
五Pending、兼容/跨平台/性能、战斗纵切、正式注册及产品门控保持。
