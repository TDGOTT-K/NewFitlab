# 参考判定表

一行一条：哪个机制或属性、采用哪边、依据。格式和用法见 `docs/ARCHITECTURE.md` 第 2 节。

| 机制或属性 | 采用 | 依据 |
|---|---|---|
| 运算阶段顺序 | EVE dogma 顺序：PreAssign、PreMul、PreDiv、ModAdd、ModSub、PostMul、PostDiv、PostPercent、PostAssign | SDE 运算码的定义。Pyfa 把 ModAdd 放在全部乘法之前，两者在同一属性同时有 PreMul 和 ModAdd 时会不同 |
| 舰体上被技能 PreMul 的加成属性（如 shipBonusMF） | 不直接比较 | SDE 用 `skillLevel` 对舰体属性做 PreMul，这些属性的值是"已乘等级"的；Pyfa 保留原值、在使用处乘等级。使用处的结果照常比较 |
| cpu、power、cpuOutput、powerOutput 的取整 | 不取整，比较时容差 0.005 | Pyfa 显示用的两位小数取整，不是 dogma 规则 |
| 属性缺省值 | 物品没有声明、也没有修饰的属性，取属性定义的默认值 | SDE 属性定义的 defaultValue |
| Pyfa 与 SDE 3503375 基础数据不一致的案例 | 计为 data-drift，不参与通过/失败 | Pyfa 自带数据是 build 3424810；半径差异（属性 162）单独排除，不影响配装数值 |
| OwnerRequiredSkillModifier 的作用范围 | 只作用于弹药、无人机、铁骑 | 与 Pyfa 一致。旧引擎把它也作用到已装配模块（例如 Drone Durability 改了无人机伤害放大器自身的 hp），模块的这类属性对配装数值没有影响，旧引擎这部分不比较 |
| online 效果（16） | 在线模块把自身 cpu/power 加到舰体 cpuLoad/powerLoad | SDE 把它登记为激活类效果但没有 modifierInfo；旧引擎同样计入。Pyfa 不维护这两个属性，不比较 |
| 导弹伤害倍率 | 弹道控制系统等改角色的 missileDamageMultiplier，弹药伤害属性本身不乘 | SDE 修饰目标是角色属性；Pyfa 和旧引擎都把它折算进弹药伤害，比较前按角色倍率还原 |
| 指挥脉冲强度技能 | 技能加到模块的 warfareBuffNValue | SDE 修饰目标是模块；Pyfa 改加到弹药的 warfareBuffNMultiplier（且只处理前 3 项），这几项不按 Pyfa 比较 |
| 隐形装置 CPU（隐秘行动舰） | 0 | 旧引擎与 SDE 一致；Pyfa 给 100，列为争议 |
| Nanite Repair Paste 的三倍维修量 | 不写进 armorDamageAmount，留给战斗期的循环计算 | 与 Pyfa 一致；旧引擎写进了属性，这一项不按旧引擎比较 |
| Pyfa 未实现的效果 | 受其影响的属性（含传递影响）不按 Pyfa 比较，只按另一个参考比较 | 名单由 `tools/capture/pyfa/effect_handlers.py` 从 Pyfa 源码生成 |
| 只乘技能等级的效果 | 不算参考缺口 | 例如技能自身的 `skillLevel` PreMul；Pyfa 在使用处乘等级，结果相同 |
| 两个参考给出不同值 | 列为争议，不判定通过或失败 | `ne check --disputes` 列出；需要时由人裁定并在本表加一行 |
| Revelation 的 advancedCapitalAgility（6484 专项案例） | 待判定，沿用参考争议规则 | Pyfa v2.68.0 为 1，冻结旧引擎为 0.75；四种船体共振及 EHP 两参考一致，不在此项工作中改变技能规则 |
| Breach Control（12916）的静态加成 | 激活时以模块 6257 对舰体 6255 做 PostPercent；不改变四通道 EHP | SDE 3503375 的 6257=-90、6255 缺省值为 1；Pyfa v2.68.0 Effect12916 与冻结旧引擎 EveBreachControl 及专项采集一致。伤害投递、持续时间与单次烧毁不在静态支持范围；与普通损伤控制同组，专项交互用同舰体的 EM 装甲增强器对照配装，不同时装两个损伤控制 |
| Reactive Armor Hardener 初始静态抗性（4928） | 仅激活时使用模块 267–270；与 Damage Control 共用 pre-mul 叠加组，独立于普通抗性模块；不模拟适应 | SDE 3503375；Pyfa v2.68.0 的 rahPatternOverride=disable 与冻结旧引擎 reactiveArmorMode=initial 的 8 个案例一致（#13） |
| 装甲指挥脉冲（6732）支持边界 | 6732 为接收者运行期行为，接收者应用未实现；仅验收未激活来源案例 | SDE 3503375 的来源数值已由 6737/6776/5572 通用修饰计算，5 个 Pyfa/冻结旧引擎案例通过；Pyfa 激活时自接收改变装甲抗性/HP，旧引擎拒绝激活采集（COMMAND_BURST_STATIC_RECEIVERS_REQUIRE_RUNTIME）；不改变激活比对边界，不增重复 handler（#17 已确认） |
| Shield Command Burst（6733） | 接收者应用归运行期，未实现；inactive source 值照常比较 | SDE 3503375 无 modifierInfo；Pyfa Effect6733 登记接收者加成，source 由 6737/6777/5573 处理；采集的 Drake I 与 Vulture II 模块值为 -12/-17.25，冻结 legacy 一致；active 自接收改变盾抗，legacy 拒绝（#20） |
| Skirmish Command Burst（6734） | 接收者应用归运行期，未实现；inactive source 值照常比较 | SDE 3503375 无 modifierInfo；Pyfa Effect6734 登记接收者加成，source 由 6737/6779/5574 处理；采集的 Cyclone I 与 Claymore II 两项值为 -9/-12.9375，冻结 legacy 一致；active 自接收改变签名与灵敏度，legacy 拒绝（#20） |
| Information Command Burst（6735） | 接收者应用归运行期，未实现；inactive source 值照常比较 | SDE 3503375 无 modifierInfo；Pyfa Effect6735 登记接收者加成，source 由 6737/6778/5575 处理；采集的 Myrmidon I 为 13.5/27，Vulture II 为 19.40625/38.8125，冻结 legacy 一致；active 自接收改变锁定属性，legacy 拒绝（#20） |
| Mining Foreman Burst（6736） | 接收者应用归运行期，未实现；inactive source 值照常比较 | SDE 3503375 无 modifierInfo；Pyfa Effect6736 登记接收者加成，source 由 6737/6780/3744 处理；采集的 Ferox I 为 60/3，Porpoise II 为 82.5/4.125，冻结 legacy 一致；active 自接收改变采矿射程与扫描升级，legacy 拒绝（#20） |
| PANIC（6719）支持边界 | 运行期接收者效果，包含来源舰体；接收者应用、激活条件、持续/烧毁及工业核心玩法未实现；无独立静态 handler | SDE 3503375 的 6719 为 active、无 modifierInfo，42522 描述明确为来源 Rorqual 和舰队接收者的护盾/运动及行为效果；本引擎/旧引擎的 2535/2788 的 240000→360000 来自技能通用效果 208/6807，Pyfa 的 2788=240000 和舰体 600=1（本引擎/旧引擎 0.75）仍列争议，不作新裁定。Pyfa v2.68.0 无 Effect6719、使用 DummyEffect，采集脚本拒绝 active（Invalid state active）；冻结旧引擎 53ac7539 无适配器，active 报 IMPERATIVE_EFFECT_ADAPTER_MISSING。#21 七项 Rorqual 采集仅验收 bare/offline/online/普通 EM Shield Hardener II/online+hardener 五项，两项 active 诊断失败不入案例；不据空处理器推定激活时无加成，不隐藏接收者属性，不改变比对规则 |
| Titan Phenomena Generator（6753）支持边界 | 运行期范围接收者效果，含来源舰体自接收；未实现接收者舰体/模块加成、距离资格、电容/燃料支付、持续/再激活生命周期；不增静态 handler | #25 在 main e20e8e61、SDE 3503375（sha256 ae0c9a8f2b695f3d425fa32db3f6087e6c8e7094e016d9c7f78b147a30a182d2）确认 gap 仅涉及发布类型 43658/43660/43662/43664；6753 为 active，无 modifierInfo，绑定 6/73/54（消耗/周期/范围）。四型描述明确附近友方和敌方舰船受影响：Amarr 回充/动抗/电抗/速度，Caldari 盾量/电抗/动抗/远程装甲维修，Gallente 甲量/爆抗/热抗/远程护盾维修，Minmatar 签名/热抗/爆抗/激光与混合炮最优射程。Pyfa v2.68.0、数据 3424810 的 Effect6753 把四个 warfareBuff ID/value 交给 addCommandBonus，fit 的接收者管线应用 39–54；冻结旧引擎 53ac75391ce1673a2fb591e676a351d10ef51c26 的 EveStaticPhenomena 仅在显式 assume_self_reception 下投射，不等于来源静态修饰或运行期准入。使用现有采集脚本原样采集六个完整 all5 配装，均含普通 Damage Control II：四族 online 和 Amarr offline 五例验收，Amarr active 在旧引擎报 STATIC_INCOMPLETE / IMPERATIVE_EFFECT_ADAPTER_MISSING（6753），Pyfa 自接收把速度 75→67.5、回充时间 5625000→3937500 并改变三层动/电共振；原始 active 输入、Pyfa 输出和旧引擎失败保存在 cases/diagnostics/6753/，不作为通过案例。旧引擎原始采集保留于 artifacts/s2-legacy-ej5k94gl，复用已冻结 CLI（coreDllSha256 4b52a26eeef847a843d099ad66cdb7f05d41731997d46349206a071dddfa6725），未改源码或自接收选项 |
| Titan Phenomena Generator 来源时长（2535） | 已由通用技能效果 208/6765 计算，不属于 6753 的缺失变换 | SDE 3503375 技能 43728 的 durationBonus=10，经 208 乘 all5 等级，再由 6765 的 LocationRequiredSkillModifier/shipID 对要求 43728 的模块 2535 做 PostPercent；四族 online 与 Amarr offline 的 300000→450000 两参考及本引擎一致，四组原始 buff ID/value 和普通 Damage Control II 属性均照常比较，不重复添加修饰 |
| Titan Phenomena Generator 专项参考分歧 | 保留现有争议与半径排除规则，不作新裁定 | 五个验收案例的舰体 advancedCapitalAgility（874）为 Pyfa 1、冻结旧引擎/本引擎 0.75；warpSpeedMultiplier（600）两参考均为 1.5，照常比较。Pyfa 与 SDE 的模块半径（162）1/0 为既有数据差异。所有原始输入、参考分歧、过滤和容差保持原样；ne check 从 337/0 增至 342/0，不以 active 自接收结果推定静态支持 |
