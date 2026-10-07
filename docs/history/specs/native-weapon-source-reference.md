# 常规武器周期与伤害原始来源参考

范围仅原Rifter484/178及Caracal501/209和六个唯一字段控制。请求原字节不变；
原技能、Hull、Online、Items与属性顺序保持。原31文件身份与派生manifest独立保存。
不迁移生产规则，不增加图资格根，不授予无弹药或特殊武器族资格。

公开参考入口是冻结提交`d45e7547f6daba2a9d94707ac30d85b2e60b59c8`的
`Wire.Parse → EveFitting.Analyze(useAnalysisCache:false)`，另真实独立调用
`EveWeaponBaseline.Analyze`，目标取原第一带charge的module/charge。
配对后原始来源检查早于效果应用，不以Online为条件；最终配装图值不替代原值。

## 固定通路

| 输入 | 原字段控制 | 已实测参考通路 |
|---|---|---|
| rifter-original | 无 | 完整Analysis与独立Baseline成功 |
| caracal-original | 无 | 完整Analysis与独立Baseline成功 |
| rifter-cycle-zero | type484/51=0 | EVE_CYCLE |
| rifter-cycle-negative | type484/51=-1 | EVE_VALUE，attribute51 |
| rifter-cycle-unit | 定义51/unitID=107 | EVE_UNIT，期待101 |
| rifter-multiplier-negative | type484/64=-1 | EVE_VALUE，attribute64 |
| rifter-charge-em-negative | charge178/114=-1 | EVE_VALUE，attribute114 |
| caracal-cycle-zero | 原第一launcher type501/51=0 | EVE_CYCLE |

源码Read先核单位再核非负，51换算毫秒后必须严格为正；炮64及四伤害按原顺序读取。
固定样本不证明所有组合的全局首错；Source库存不是运行trace。

## 捕获与比较

正式捕获保完整未裁Analysis、Baseline全部字段及Code/Message/Details/Issues异常，
失败Analysis/Baseline保持null，不补Errors/Warnings/资源或图。所有类型为double的返回
使用既有CalibrationCapture.Options的DoubleBitsConverter转十六进制64位，包含正负零。
原Raw/RawLine按源字节与JSON保留，原始JSON数值与编码double字段分别逐位核对。

每项保存T113/T114真实状态、无Plan早停、原请求字节、manifest/subset/input/sourceManifest，
改动的全部同ID occurrence及原新RawLine/完整记录。派生仅改指定唯一字段，provenance只更新
受影响文件哈希，其余原字段保留。两个正例的31文件与原manifest不重写。

成功Data与Plan整对象、所有实例和定义及完整来源留在捕获目录。实例/定义/数据每个来源
核文件长度/SHA/Git blob、记录ID、行号、RawLine及Raw。武器与charge库存保类型/组/类别、
default effect、组/尺寸/51/64/四伤害、定义Name/Unit、SdeValue与实例Value/Origin/Source。

独立WeaponFixture按既有EffectFixture的manifest顺序首次记录合并，重复逐JSON核对；
表名与ID排序生成实际ZIP，再由冻结SdeCompiler.Import生成SdeStore。所有ZIP entry内容
与首记录合并结果按平台换行逐字节核对；loaded store按原Import显式LF逐字节核对。
全部记录内容与顺序不变。ZIP来源声明为测试派生输入，不冒充官方archive。
实际ZIP/store每文件身份、原31身份、raw/loaded Core与PDB、直接冻结源码SHA和原锁均保存。

`WeaponSourceReferenceTests`只读取主控核验批准后的八份完整observed与identity原字节。
比较器复用HullJson，核完整字段集合、null、原数值位、编码64位及数组/来源顺序。
破坏反例覆盖漏字段、null、64位、数组序、来源序/字段、异常Message与原数值正负零。
测试不调用freeze脚本，不更新期望或旧参考，不自写伤害/周期公式。

## 资格边界

T113/T114成功仅证明数据与实例准入；本参考不实现新武器来源消费者或完整Analyze资格。
原十二合法完整图/全根及旧参考回归保留。五Pending、完整产品、兼容/跨平台/性能、
战斗纵切与正式注册门控保持。预检及开发Probe回执不等于产品验收。
