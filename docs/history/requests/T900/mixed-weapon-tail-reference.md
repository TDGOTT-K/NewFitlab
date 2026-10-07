# 混合pair与最终56的完整公开参考合同

只做独立参考/消费者，不写生产、不依赖T165/T166。正式新编译/捕获/封存，预检不晋升期望。

## 固定输入与六项资格

每项独立派生原31文件。Rifter587，两个online/non-active/non-overheated high槽、mutation=null：
炮484/178(z.gun.20)，导弹499/210(a.missile.3)，slotIndex=0/1；原两请求技能并集/level5。
保原请求/新input原字节/SHA；id=mixed-tail-qualification。反词法序/含点ID保原序与完整身份。

| case | Items 顺序 | 相对原 source 的全部控制 | 公开 Analyze / 独立 Compile |
| --- | --- | --- | --- |
| gun-missile | 炮→导弹 | 无 | 完整成功 |
| missile-gun | 导弹→炮 | 无 | 完整成功 |
| first-flight-later-final | 导弹→炮 | typeDogma210/37:3750→0；3300/441:-2→-20 | EVE_MISSILE_FLIGHT |
| first-reload-later-final | 导弹→炮 | types499.capacity:0.6→0；3300/441:-2→-20 | EVE_RELOAD_VOLUME |
| final56-skip-raw1 | 炮→导弹 | effect414.modifierInfo[0].modifiedAttributeID:51→56；types484.capacity:0.5→0 | 炮跳 reload，后导弹完成 |
| final56-select-raw2 | 炮→导弹 | 同414目标51→56；3300/441:-2→-10；typeDogma484/56:1→2 | 炮选 reload，后导弹完成 |

六项T113/T114真实成功，四成功无errors/warnings且Compile六投影完整。
skip：raw56=1(3ff0000000000000)→最终0.9(3feccccccccccccd)，显式capacity0，
Reload=null、ONE_CHARGE_PER_ACTIVATION_REQUIRED。select：raw56=2(4000000000000000)→最终1，
Reload八字段、200发/10s，ColdSustainedDps=402320c6318c6318。
两方向正常炮200发/导弹40发，Analysis.Weapons 的对象键顺序严格等于 Items 原序。

flight 拒绝 Message=Positive flight speed, lifetime and HP required.；
reload 拒绝 Message=Explicit finite positive magazine and charge volumes required.。
两入口各保Code/Message/Details/Issues，后两字段null；Analysis/Compile/ProjectionFailure=null，不补成功。
后炮沿原skill132 level5、441=-100、414/op6得最终51=0，raw cycle3000正；只证明公开首错，无后炮partial trace。

## 来源控制与保存边界

目标/源改动标synthetic source control，保414的op6/domain shipID/LocationRequiredSkillModifier/
requiredskill3300/source441及真实技能绑定；不注图、反推expected或改安装/资源逼成功。
枚举31文件全部occurrence（每control现有1），核原值/位值，保完整前后RawLine/Record/路径/行号/字段。
只更新关联provenance sibling SHA，保其余字段及完整前后文本，原Seal(false)。
保原/派生files31、manifest/sourceManifest、input/subset身份及准入失败。

保完整Data/Plan/定义/实例/技能/绑定/来源/fixture-plan；可无损gzip，消费者比解压原字节。
保实际Store全目录/ZIP/index/manifest/store-identity、表/条目哈希、first-record merge原序/重复occurrence。
WeaponFixture按manifest原序合并同ID、重复Record须相同，原SdeCompiler.Import生成Store；
如实标test-only31文件派生Store，不是官方归档或用户根子集。

成功保Analysis80字段（非CLR反射89属性）、Compile的Analysis/Source/FitHash/GraphHash/
ExportGraph/EvaluateBase六完整投影，完整Graph/EvaluationKeys/元字段/全解释/Coverage/null/原序。
投影异常独立记；两new禁cache引擎各Parse同UTF8独立Analyze/Compile，不借前一个结果。
double沿原DoubleBitsConverter存16位binary64；Raw另核位值/±0/原拼写，不转decimal/舍入/容差。

保WeaponSources完整库存；增补module/charge56/38/161/1795、51/64、四damage、37/281/9/552：
definition/explicit存在性/default/raw Data/实际Store/Origin/成功FinalTrace/全部modifier来源。
56两例保typeDogma:484:56、skill.3300/441、skill.3300.414.0.module.z.gun.20、penalty1，
Coverage applied_static/MatchedTargets=1/Reason=null。失败不补final，reason/null逐字保留。

## 比较对象与 trace 边界

消费者比较同冻结公开通路完整结果，保全图/全根/来源；后继生产共同语义仅按Items的
final/flight/reload/reason/DPS、合法来源绑定及四字段首错，不要求新旧原生图布局/全局Hash相同。
公开Analyze末尾EvaluateAll把跳过炮38也纳入Attributes；Store/EvaluationKeys/解释及
selected-source-inventory不证明实际读序，不因跳过删库存。
后继backend实测56即时unit→选中38/unit9、161/unit9、1795/unit101，三read全成才Project，
最后DPS再下一pair；跳过无尾部TryRoot/read/attempt/独占事件。q/user独立游标、真实trace、
未选unsupported不截后pair、128/129及一次Complete须独立断言；六例不证明DPS溢出/三尾单位首错/晶体。

## 新项目、真实 pin 与封存入口

记A=tests/NEngine.Integration.Tests，R=A/NativeFitting/MixedTailReference，Q=docs/requests/T168。
新Q/Capture.csproj为net10.0 Exe、EnableDefaultCompileItems=false，精确Compile Program/R/Capture，
只直接ProjectReference Admission、Reference raw Core/Private=true；不引用integration、T160新类或旧DLL。
只读复用docs/requests/T160/Capture.csproj已核18整Compile Link闭包（6 Weapon、4 Hull、
2 Calibration、3 Charge、StaticDataFixture/InstanceFixture/EffectFixture），新项目逐项列完整路径，
不裁未调用方法、不改helpers。包只需assert3.2.2及继承Banned4.14，无runner/Test.Sdk。
SDK10.0.401生成新真实锁，完整项目/依赖边/contentHash交主控核；不复制预检单Banned锁冒充新图。

逻辑依赖T155六Weapon helper/native-weapon-source-reference、T113原31文件/Data、T114 Input/Instances，
按真实路径/已接受Git对象pin。18Link/原两请求/native-graphs/serializer/raw资产/配置锁到固定树，
reference-bundle实现/CLI/合同固定版本；不借T160/T157/T159旧身份/批准。
T165/T166非规则依赖，但Admission全编译闭包仍录已存在源码；独立固定树不受主线集成抢写。

capture-plan 含 capture/auxiliary/oracle/input/schema/lock 六组，计划本身入身份。捕获源码、
18整 Link、Admission及传递 Kernel/Dogma/Rules.Eve/Analyzers的真实 Compile源/项目/锁/
导入配置、deps/runtimeconfig/assert DLL、原raw封存资产及 serializer、全部原/新输入都列全。
纯源可 tree，混有 bin/obj的目录用精确 file；不能把阅读窗口当来源清单。消费者/反例不入身份。
runtime 按真实加载位置记录 Capture、loaded/raw Core、Admission/Kernel/Dogma/Rules.Eve七对
DLL/PDB；核实际 Assembly.Location、SHA/长度、CodeView GUID/stamp/age与PortablePDB ID。
新 Program/Capture/18 Link及生产文档 checksum 绑定原字节；生成文档单列，原 oracle未导出
generated文档如实 unavailable，不能用后来源补证明。

正确入口是 tools/reference_bundle.py（--root在子命令前），不是 board approve/verify 或旧封存：

1. identity Q/capture-plan.json → 实际 Capture核前后输入/加载身份并执行六例，写原 run.json。
2. 任何重编前 seal Q/capture-plan.json .tools/T168/observations/<新轮> .tools/T168/candidates/<新轮>。
3. inspect核历史字节/集合、capture_matches及current_runtime_matches分别报告，historical-only不称当前通过。
4. 主控亲审一个具体 manifest SHA后写独立 approval，才publish完整新候选至 R/Approved/.bundle。

输入/观测/runtime/候选/发布分离；相对根/路径，无绝对/../链接/reparse；预检Junction禁入plan。
已有目标拒绝覆盖，run.json须实际前后核验，含同identity/argv/exit0/runtime_verified_by_capture=true。
工具不证明依赖闭包或程序集来源，seal只为候选；publish保完整原字节，不追认旧历史。

## 写域与接受条件

写域仅R/、Q/、docs/specs/native-mixed-weapon-tail-reference.md；Capture/Consumer分开，Program留Q。
.gitattributes禁Approved/锁文本转换；不改辅助/旧参考/公共项目/生产/图/台账/工具，主控批准和接线。
消费者核全部发布文件/集合/哈希/批准绑定/历史 PE-PDB，再真实重跑六完整公开观测及 Data/
Plan/控制/Store。加漏字段、null、bit/±0、Weapons对象键序、数组/来源序、Message、源字段/
occurrence、历史DLL错配的有限反例，全部必须实际断言失败；不改 expected或重新捕获来配合测试。
HullJson.Equal排序对象key，单独使用抓不到Weapons键重排；需原字节流比较和显式顺序断言。
定向dev稳定后早提交，主控组合build/dotnet/handoff，零警告/失败/跳过。

候选交回时主控逐项亲核：

- T155/T113/T114接受对象、18helper字节；新固定树/SDK/锁/项目SHA/依赖边。
- schema完整字段、源码/PDB映射、运行身份及无Plan停止入口；新manifest/实际六例。
- tools/reference_source_policy.py已增第二精确MixedTailReference/Approved/.bundle入口并保T160绑定。
  只给完整获批成员例外；不裁历史源码、不免检可编辑源码，候选仍待独立manifest批准。
- 新目标SDK隐目录排除、Git原字节属性和源门控实效。

六临时观测SHA/形状/序/control资格已实核；它们不是正式期望。新候选必须完整来源审查，不借预检身份。
晶体/特殊family、资格/兼容/五Pending、战斗/注册/T201–205/T110、性能/跨平台及产品门控保持。
