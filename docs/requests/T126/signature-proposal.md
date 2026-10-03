# T126 有源有限签名与最小规则建议

SignatureInventory 以本树当前 T113/T114 公开双 Compile 得到 Rifter 16实例/68效果、Caracal19/64，
原实例及效果ordinal逐项机器保存在工作树 .tools/T126-signature-inventory.json，83个不同source/effect对。
数据 Binding/subset/sourceManifest 与 T125 有源契约一致；未用 snapshot 或旧清单作期望。
以下有限结构直接摘取已准入原记录；两个源不能因相同 effect ID 继承资格。

## 源与声明对

| Type | Group | Source category | 原数据可审 effect IDs（仍须以下完整结构匹配） |
|---:|---:|---:|---|
| 178 | 83 | 8 | 596,600,1173 |
| 209 | 385 | 8 | 9 |
| 484 | 55 | 7 | 12,16,34,42,253,254,263,3025 |
| 501 | 510 | 7 | 12,16,40,101,3001 |
| 520 | 59 | 7 | 11,16,89,92 |
| 587 | 25 | 6 | 5779,7248 |
| 621 | 26 | 6 | 1024,2809,5131 |
| 3300 | 255 | 16 | 132,413,414 |
| 3302 | 255 | 16 | 132,152,174 |
| 3310 | 255 | 16 | 132,163,582 |
| 3315 | 255 | 16 | 132,152,587,588,589,7097 |
| 3318 | 1216 | 16 | 132,211,581,672,675,677,3519 |
| 3319 | 256 | 16 | 132,163,1763 |
| 3321 | 256 | 16 | 132,152,660,661,662,668 |
| 3324 | 256 | 16 | 132,152,660,661,662,668 |
| 3327 | 257 | 16 | 132,232,395 |
| 3329 | 257 | 16 | 132,453,762,4601 |
| 3330 | 257 | 16 | 132,460,761,4599 |
| 3334 | 257 | 16 | 132,520,927,4357 |
| 33092 | 257 | 16 | 132,5278,5279,11447,12814 |

## 效果关键结构

每行锁定ID、Name、Category、guid（∅为字段absent，空字符串独立），五个metadata属性ID的存在和值、
七布尔字段存在和值，以及全部modifier原ordinal/count和domain/func/modified/modifying/skill/group/effect
成员的存在和值；额外modifier成员拒绝。按主控477增加三栏契约，
operation/必需属性/过滤器的限定缺失或非法形态委托真正T115 Operation→Resolve→Bind决定故障。
合法新tuple仍能力拒绝，不在分类器复制T115的故障返回或语义链。

| 字段 | 锁定原值/结构 | 限定交T115的形态 | 合法变化拒绝 |
|---|---|---|---|
| source/type/group/category、effect ID/Name/category、关键raw metadata | 表列原值与存在位 | 无 | 任何变化 |
| modifier count/原ordinal | 表列顺序与count | 整体empty只允许进入实际adapter分支 | 非empty长度变化 |
| domain/func及额外字段 | 原值与原成员集合 | T113不能准入的缺失/类型错误不手造 | 新合法值或额外字段 |
| modified/modifying属性ID | 原ID | 缺成员，经T113可达后让T115定位DOGMA_DECLARATION | 不同有效ID |
| skill/group过滤器 | 原ID与存在位 | 原本必需的成员缺失，让T115定位DOGMA_SELECTOR | 新合法过滤器ID |
| operation | 原有效Int32（132直接external，不送T115） | 缺成员或小于-1/大于7的Int32 | 不同有效operation |
| 数值/实例ID/两个ordinal/default/state | 不锁 | 普通原生输入/数据变化 | 不得绕其它签名字段 |

disallowAutoRepeat/electronicChance/isAssistance/isOffensive/isWarpSafe/propulsionChance/rangeChance
顺序为七标志。全部原记录额外非显示元数据（如distribution）也锁定存在和值；
仅description/displayName/iconID/published不参与资格，不锁原属性数值或整个数据文件hash。
下面M为discharge/duration/range/falloff/tracking五ID，modifier简写为
(domain,func,modified,modifying,skill?,group?,effect?)，operation由T115检查。

| Effect | Name | Category | guid | M | Flags | 全部 modifier 形状 |
|---:|---|---:|---|---|---|---|
| 9 | missileLaunching | 2 | effects.MissileDeployment | ∅,∅,∅,∅,∅ | FFFTFFF | empty |
| 11 | loPower | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | empty |
| 12 | hiPower | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | empty |
| 16 | online | 1 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | empty |
| 34 | projectileFired | 2 | effects.ProjectileFired | 6,51,54,158,160 | FFFTFFF | empty |
| 40 | launcherFitted | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | empty |
| 42 | turretFitted | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | empty |
| 89 | projectileWeaponSpeedMultiply | 4 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,LocationGroupModifier,51,204,∅,55,∅ |
| 92 | projectileWeaponDamageMultiply | 4 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,LocationGroupModifier,64,64,∅,55,∅ |
| 101 | useMissiles | 1 | "" | 6,51,∅,∅,∅ | FFFFFFF | empty |
| 132 | skillEffect | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | itemID,ItemModifier,280,276,∅,∅,∅; itemID,ItemModifier,280,275,∅,∅,∅ |
| 152 | skillBoostDamageMultiplierBonus | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | itemID,ItemModifier,292,280,∅,∅,∅ |
| 163 | rapidFiringSkillBoostRofBonus | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | itemID,ItemModifier,293,280,∅,∅,∅ |
| 174 | smallProjectileTurretDamageMultiplierBonusPostPercentDamageMultiplierLocationShipModulesRequiringSmallProjectileTurret | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,LocationRequiredSkillModifier,64,292,3302,∅,∅ |
| 211 | sensorUpgradesSkillBoostCpuNeedBonus | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | itemID,ItemModifier,310,280,∅,∅,∅ |
| 232 | evasiveManuveringSkillBoostAgilityBonus | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | itemID,ItemModifier,151,280,∅,∅,∅ |
| 253 | shadowBarrageDmgMultiplierWithDamageMultiplierPostPercentBarrageDmgMutator | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | itemID,ItemModifier,326,64,∅,∅,∅; itemID,ItemModifier,326,324,∅,∅,∅ |
| 254 | shadowBarrageFalloffWithFalloffPostPercentBarrageFalloffMutator | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | itemID,ItemModifier,328,158,∅,∅,∅; itemID,ItemModifier,328,325,∅,∅,∅ |
| 263 | barrage | 2 | effects.Barrage | 6,51,54,328,160 | FFFTFFF | empty |
| 395 | evasiveManeuveringAgilityBonusPostPercentAgilityShip | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,ItemModifier,70,151,∅,∅,∅ |
| 413 | gunnerySkillBoostTurretSpeeBonus | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | itemID,ItemModifier,441,280,∅,∅,∅ |
| 414 | gunneryTurretSpeeBonusPostPercentSpeedLocationShipModulesRequiringGunnery | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,LocationRequiredSkillModifier,51,441,3300,∅,∅ |
| 453 | minmatarFrigateSkillLevelPreMulShipBonusMFShip | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,ItemModifier,460,280,∅,∅,∅ |
| 460 | caldariFrigateSkillLevelPreMulShipBonusCFShip | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,ItemModifier,463,280,∅,∅,∅ |
| 520 | caldariCruiserSkillLevelPreMulShipBonusCCShip | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,ItemModifier,487,280,∅,∅,∅ |
| 581 | weaponUpgradesCpuNeedBonusPostPercentCpuLocationShipModulesRequiringGunnery | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,LocationRequiredSkillModifier,50,310,3300,∅,∅; shipID,LocationRequiredSkillModifier,50,310,55033,∅,∅ |
| 582 | rapidFiringRofBonusPostPercentSpeedLocationShipModulesRequiringGunnery | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,LocationRequiredSkillModifier,51,293,3300,∅,∅ |
| 587 | surgicalStrikeDamageMultiplierBonusPostPercentDamageMultiplierLocationShipGroupEnergyWeapon | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,LocationGroupModifier,64,292,∅,53,∅ |
| 588 | surgicalStrikeDamageMultiplierBonusPostPercentDamageMultiplierLocationShipGroupProjectileWeapon | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,LocationGroupModifier,64,292,∅,55,∅ |
| 589 | surgicalStrikeDamageMultiplierBonusPostPercentDamageMultiplierLocationShipGroupHybridWeapon | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,LocationGroupModifier,64,292,∅,74,∅ |
| 596 | ammoInfluenceRange | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | otherID,ItemModifier,54,120,∅,∅,∅ |
| 600 | ammoTrackingMultiplier | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | otherID,ItemModifier,160,244,∅,∅,∅ |
| 660 | missileEMDmgBonus | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | empty |
| 661 | missileExplosiveDmgBonus | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | empty |
| 662 | missileThermalDmgBonus | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | empty |
| 668 | missileKineticDmgBonus2 | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | empty |
| 672 | weaponUpgradesSkillBoostCpu | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | itemID,ItemModifier,50,280,∅,∅,∅ |
| 675 | weaponUpgradesCpuNeedBonusPostPercentCpuLocationShipModulesRequiringEnergyPulseWeapons | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,LocationRequiredSkillModifier,50,310,3421,∅,∅ |
| 677 | weaponUpgradesCpuNeedBonusPostPercentCpuLocationShipModulesRequiringMissileLauncherOperation | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,LocationRequiredSkillModifier,50,310,3319,∅,∅ |
| 761 | caldariFrigateSkillLevelPreMulShipBonusCF2Ship | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,ItemModifier,588,280,∅,∅,∅ |
| 762 | minmatarFrigateSkillLevelPreMulShipBonusMF2Ship | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,ItemModifier,587,280,∅,∅,∅ |
| 927 | caldariCruiserSkillLevelPreMulShipBonusCC2Ship | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,ItemModifier,657,280,∅,∅,∅ |
| 1024 | shipMissileHeavyVelocityBonusCC2 | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | charID,OwnerRequiredSkillModifier,37,657,3324,∅,∅ |
| 1173 | ammoInfluenceEntityFlyRange | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | otherID,ItemModifier,416,779,∅,∅,∅ |
| 1763 | missileSkillRapidLauncherRoF | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,LocationRequiredSkillModifier,51,293,3319,∅,∅ |
| 2809 | shipMissileAssaultMissileVelocityBonusCC2 | 0 | None | ∅,∅,∅,∅,∅ | FFFFFFF | charID,OwnerRequiredSkillModifier,37,657,25719,∅,∅ |
| 3001 | overloadRofBonus | 5 | None | ∅,∅,∅,∅,∅ | FFFFTFF | itemID,ItemModifier,51,1205,∅,∅,∅ |
| 3025 | overloadSelfDamageBonus | 5 | None | ∅,∅,∅,∅,∅ | FFFFTFF | itemID,ItemModifier,64,1210,∅,∅,∅ |
| 3519 | weaponUpgradesCpuNeedBonusPostPercentCpuLocationShipModulesRequiringBombLauncher | 0 | None | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,LocationGroupModifier,50,310,∅,862,∅ |
| 4357 | caldariCruiserSkillLevelPreMulShipBonusCC3Ship | 0 | ∅ | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,ItemModifier,1535,280,∅,∅,∅ |
| 4599 | caldariFrigateSkillLevelPreMulShipBonus3CFShip | 0 | ∅ | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,ItemModifier,1624,280,∅,∅,∅ |
| 4601 | minmatarFrigateSkillLevelPreMulShipBonus3MFShip | 0 | ∅ | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,ItemModifier,1626,280,∅,∅,∅ |
| 5131 | shipMissileRofCC | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,LocationGroupModifier,51,487,∅,771,∅; shipID,LocationGroupModifier,51,487,∅,510,∅; shipID,LocationGroupModifier,51,487,∅,511,∅ |
| 5278 | destroyerSkillLevelPreMulShipBonusCD1Ship | 0 | ∅ | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,ItemModifier,734,280,∅,∅,∅ |
| 5279 | destroyerSkillLevelPreMulShipBonusCD2Ship | 0 | ∅ | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,ItemModifier,735,280,∅,∅,∅ |
| 5779 | shipBonusSPTFalloffMF2 | 0 | ∅ | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,LocationRequiredSkillModifier,158,587,3302,∅,∅ |
| 7097 | surgicalStrikeDamageMultiplierBonusPostPercentDamageMultiplierLocationShipGroupPrecursorTurret | 0 | ∅ | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,LocationGroupModifier,64,292,∅,1986,∅ |
| 7248 | shipPBonusROFMF | 0 | "" | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,LocationRequiredSkillModifier,51,460,3302,∅,∅ |
| 11447 | destroyerSkillLevelPreMulShipBonusCaldariNavyDestroyer | 0 | ∅ | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,ItemModifier,5225,280,∅,∅,∅; shipID,ItemModifier,5228,280,∅,∅,∅; shipID,ItemModifier,5229,280,∅,∅,∅ |
| 12814 | destroyerSkillLevelPreMulShipBonusCD3Ship | 0 | ∅ | ∅,∅,∅,∅,∅ | FFFFFFF | shipID,ItemModifier,6088,280,∅,∅,∅ |

## Gate 和拒绝优先级

先完整数据身份，按原实例/effect ordinal遍历；pilot、missing typeDogma、empty effects独立实例coverage。
保留原Instance、DeclaredState对象（absent为null）、Type/Group/Category/Dogma/Effect全部原记录来源。
132且source cat16以及七marker(12/13/11/2663/16/40/42)按已审冻结谓词直接coverage，先于任何状态。
这些纯marker不调用声明链，132原operation9不会被误送T115；不据空modifier认marker。
特殊Validate-before-state识别集按28窗与447–692原条件完整拒绝，不能inactive吞掉。
JumpPortal/6753/context/Defender/DeployedProbe及其他未审helper明确能力拒绝，不复制helper。
其余须源/type/group/category/effect完整签名匹配后才解释普通gate：
cat4 !Online，cat5 !Overheated，cat1/2 (!Active或!IsDefault)均inactive；absent Active仅此处当false。
不开放cat0/4；只有83有限源对的完整已审结构能进入通用链。
签名category本卡锁定实际值，不为测试新加假ID或新category生产成功行。
已审gate后依冻结顺序判weapon/outside/category/空adapter/声明；34/101/9且cat1/2为outside。
263真实空声明非default时inactive；变为default且Active=true真正到空分支才adapter拒绝。
Caracal原请求首个为空adapter skill.3321/effect660，instance17/effect2；保此前coverage和semantic，
不删除技能/8效果，不发布部分Plan。未知category变化为未审签名能力拒绝，不用状态把它隐藏。
T115全effect成功才保声明选择和Expansion；无目标保空Expansion，全部effect成功才发布Plan。
失败只保coverage/semantic前缀；Error含分类/code/原文件行/两个ordinal/全部来源和原T115错误。
选择模型保两个ordinal，不引用T116。当前T113已实证在Plan之前拒绝重复effect reference，
因此不宣称重复Plan实测。控制准确断言DuplicateAssignment原位置，
将同原合法selection重复原样交T116断言位置1拒绝；不改T113或手造Admitted。
五Pending和Host/CLI/图/机制门控不变。

## 固定控制样本（24）

1身份失配；2同身份独立Data对象；3同ID异source；4重复effect ordinal；5missing typeDogma；
6empty effects；7pilot状态absent；8marker先于gate；9skill132先于operation9；
10特殊2670 inactive不能绕Validate；11cat0离线仍应用；12cat2 active+default outside；
13cat2 active+nondefault inactive；14cat1 active+default outside；15cat1非default inactive；
16cat5热声明；17未知category；18未知Name/metadata签名；19真实263到空adapter；
20后项T115operation错误不发布且保实际空semantic前缀；21合法operation变化拒绝；
22必需modifiedAttributeID/groupID缺失（Operation→Required属性优先级）；
23只读所有权/不可外构/五Pending；24JumpPortal或Defender特殊识别拒绝。
每个只采用真实签名原数据定向变异并公开双Compile，不加生产假测试ID支持表；
多个断言可核同一固定样本，不扩枚举。五固定Rifter全图/coverage/semantic与80根为成功承诺边界。
