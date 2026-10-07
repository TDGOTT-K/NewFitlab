# 常规最终武器资格独立公开参考

T157只固定已经实测可达的五项公开参考，消费T155当前接受的原来源辅助与稳定数据/实例API。
它不消费T156生产产物，也不与T156写路径重叠；两卡可以独立推进，主控串行集成不产生任务依赖。
主控采用本合同；预探针成功和源码事实均不等于正式Capture、冻结或接受。

## 已实测入口与固定控制

预检真实入口为冻结提交d45e7547f6daba2a9d94707ac30d85b2e60b59c8的公开Analyze与独立Compile。
round2在原输入与同派生files/store上，T113/T114五项均成功；三个异常Details/Issues均null。
实际目录.tools/T157-preflight-preparation/captures/round2；正常开发probe
ab38e1924c174834bba041debee35e07为17.938秒exit0、未超时。两原独立Compile均真实完成
ExportGraph及EvaluateBase，原1081 Check保持。它只证通路，不能直接冻结或借预探针身份。
首46cfcbc83ea2416dbeae7edd0c64bb27原4.657秒路径前缀拒绝保留，尚未创建捕获；
仅规范绝对前缀分隔符后新编译512698e50925431f8c1a52505c4c2b52实际4.297秒通过。

| Case | 原字段唯一控制 | Analyze与独立Compile实测结果 |
|---|---|---|
| rifter-original | 原Rifter484/178 | 两入口成功 |
| caracal-original | 原Caracal501/209 | 两入口成功 |
| caracal-skill-damage-negative | type3324/292，5→-100 | EVE_WEAPON_VALUE；Message=launcher1 |
| rifter-tracking-zero | type484/160，417→0 | TURRET_PARAMETERS；Message=Positive tracking/resolution and nonnegative falloff required. |
| caracal-explosion-radius-zero | type209/654，140→0 | MISSILE_APPLICATION_PARAMETERS；Message=Positive finite explosion radius, velocity and reduction exponent required. |

每个控制在原31文件中的typeDogma均只有一处：209/654第4行，484/160第15行，3324/292第108行。
执行仍须枚举并核对全部occurrence，不把这次计数变成只改首项的实现。
定义292/unit105、160/unit=null、654/unit1保持；原Caracal技能3324等级5、charge209要求3324、
skill effect668非default、OwnerRequiredSkill操作6从292到charge117的实际绑定保留。
不手算技能负伤害；公开旧入口是期望的唯一来源。

## 来源事实与边界

直接冻结调用链：EveFitting Analyze172–178、Compile236–258、技能662–669、武器866–885；
EveWeaponBaseline全文1–81、Sde263–299、EveCompiledFit全文1–50、Turrets29–34、
MissileApplication6–32、Attributes189的Finite。序列化/异常/返回类型、图导出与源绑定可有界补读。
完整文件只作SHA/身份核查，窗口是阅读入口而非删减捕获字段的许可。

Online且装载的常规pair先读原baseline；最终charge114、炮module64相乘并Finite，再按116/117/118；
module51/unit101除1000后核cycle≤0或负伤害分量，失败EVE_WEAPON_VALUE(input.Id)。
随后volley求和Finite；炮读54/160/620/158并Validate tracking/resolution>0、falloff≥0；
导弹读654/653/1353并Validate三项有限且>0。这里只记录既有源码顺序和上述固定故障。
Compile独立运行AnalyzeCore，另有coverage/Errors/resourceoverflow拒绝；五例没有授权迁移该分支。
不把Analyze资源warning改成Host新拒绝，不承诺所有组合全局首错。三项资格源窗口止于882；
883–893只用于区分后续flight/crystal/reload及最后DPS除法，不授予这些机制的迁移资格。
完整公开返回仍全部捕获，来源窗口不能成为裁剪Analysis或独立Compile投影的理由。

## 正式捕获与审批

新FinalWeaponCapture.Run留在integration test程序集，同程序集直接复用现有internal辅助；
新的requests/T157/Probe.csproj正常ProjectReference该程序集，先审定新锁，再按WORKFLOW准备。
必须新源码构建与新工具身份，禁止复用ignored预检反射程序、二进制、默认身份或预检期望。
实际调用Wire.Parse原UTF8与new EveFitting(store,useAnalysisCache:false).Analyze；
另新EveFitting独立Compile并重新Parse同原UTF8。两调用分别捕获，不能互相派生或短路。

成功完整保存Analysis；Compile保存Analysis、Source、FitHash、GraphHash、完整ExportGraph、
EvaluateBase。若Compile成功而投影失败，保Compile成功事实与独立投影异常，不将其伪装Compile失败；
本固定正例必须实际完成全部投影。拒绝保存四字段异常和null，不补图、数值、Errors或Warnings。
T113/T114无Plan时保真实失败并停该例旧入口，不为了固定控制强迫准入成功。
所有double用CalibrationCapture.Options/DoubleBitsConverter，包括完整图/trace/来源值；
保数组/来源顺序、完整字段集合、null与原JSON数值位。未执行项不能伪造成运行trace。

每项保存原请求字节与原/派生manifest、input/subset/sourceManifest、Changes完整记录/RawLine、
完整Data/Plan及全部来源；31原文件逐长度/SHA/Git blob和字节核对，原manifest不重写。
仅目标字段变化；受影响provenance仅更新 sibling哈希，其余字段保持。两正例完全保持原文件。
额外来源库存含最终资格输入、292技能/定义/效果/要求技能目标绑定、160/654定义与实例原值，
以及现有module/charge type/group/category/default effects及group/size/51/64/四伤害来源。
同一实际WeaponFixture的ZIP由manifest顺序首记录合并，重复逐JSON核对、表/ID排序；
WeaponStore.Save核ZIP内容及Import显式LF输出，保存实际ZIP/store身份、原行与合并顺序。
来源注明测试派生输入，不能称为官方archive；保完整源与绑定，不只存投影库存。

身份覆盖新Capture/Probe源码、测试/Probe程序集及PDB、raw/loaded Core/PDB、冻结直接源码SHA、
SDK/global.json/相关原锁及新Probe审定锁；不整套借用WeaponCapture.Identity的T155列表。
运行前后原1081资产Check与身份核对、原树/捕获/失败均保留，每轮只写新capture目录。
执行者先报告正式原字节、路径和真实回执；T900亲核完整来源/位值/字段后写明确冻结决定。
机械freeze仅复制该决定指定的正式observed/identity，拒绝覆盖，不从预检/新算法造期望。

## 比较与交付

五份完整observed和identity冻结原字节，测试只读；复用HullJson严格比较所有字段/null/原数值位/
64位编码/数组序。独立反例验证漏字段、null、64位、数组/来源顺序、来源字段、Message、原数值±0。
核五例真实双入口执行、准入、拒绝四字段、两正例全部独立编译投影、唯一字段和全部来源身份。
保旧十二合法完整图/全部根及所有旧参考断言，不迁移生产，不裁Compact差异来要求全图相等。

唯一写域：FinalWeaponReference/新测试目录、native-final-weapon-reference规格、requests/T157/。
新增C#按build/dotnet/handoff验证；当前新launch预算180/900/60，自动排队，旧600身份保持。
依赖T155当前接受与稳定API理由写清，不强刷新旧历史卡blob、不把T156作为虚假依赖。
五Pending、兼容/跨平台/性能、战斗纵切/正式注册与产品门控保持；本卡只授予五项参考资格。

## 阅读与机器材料

packet只将31原夹具及两请求登记machine_read；LEDGER是正常read文本。旧参考JSON保持
原目录按本合同机器解析，不移动/复制期望或灌入正文，完整tests输入与T155当前接受绑定。
冻结源按上列窗口有界补读，完整文件用于SHA/身份，不把源码伪登记为机器JSON来绕阅读预算。
采用后由packet核实际正文及缺失材料；普通相关补读记录来源，不改400行/120字符或100k上下文要求。
