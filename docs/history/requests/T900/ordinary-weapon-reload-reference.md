# 普通换弹与单武器DPS的独立参考边界

只准备正式参考，生产消费另卡。真实依赖T155原fixture/store/来源辅助与稳定T113/T114；
不消费T158/T159，写域独立。新参考按reference-bundle-contract独立编译，消费者不入捕获身份。

## 已实测资格

主控已亲读新ignored预检源码、真实辅助、同构项目及原锁；固定SDK正常prepare通过。
编译b6ee0a4d5ea247b7a66b78dc6557a07b零警告/错误、3.25秒；
公开预检91f142adcf184bb28f8dbecfc84667fe真实32.297秒、exit0/未超时。
原目录`.tools/T160-preparation/captures/round1`只证明资格，禁止冻结或追认为正式捕获。
九例均T113/T114成功；两禁cache新引擎各重新Parse同原UTF8，分别Analyze/Compile。
五成功保80字段Analysis及Compile六完整投影，四拒绝保Code/Message/Details/Issues且后两者null。

| Case | 相对原31文件的唯一控制 | 两公开入口实际结果 |
|---|---|---|
| rifter-original | 无，原Rifter请求 | 成功，正常reload |
| caracal-original | 无，原Caracal请求 | 成功，正常reload |
| caracal-decimal-03-01 | types501.capacity 0.9→0.3；types209.volume 0.03→0.1 | 成功，五launcher各3发 |
| caracal-capacity-zero | types501.capacity 0.9→0 | EVE_RELOAD_VOLUME |
| caracal-capacity-below-charge | types501.capacity 0.9→0.02 | EVE_RELOAD_CAPACITY |
| caracal-reload-negative | typeDogma501/1795 10000→-1 | RELOAD_PROJECTION |
| caracal-charge-rate-two | typeDogma501/56 1→2 | 成功，Reload=null，ONE_CHARGE_PER_ACTIVATION_REQUIRED |
| caracal-no-explicit-capacity | 删除types501.capacity，原typeDogma501无38保持 | 成功，Reload=null，EXPLICIT_VOLUME_REQUIRED |
| caracal-capacity-zero-reload-unit | capacity→0；definition1795.unitID 101→107 | EVE_UNIT / module.launcher1/1795 |

四拒绝Message分别为Explicit finite positive magazine and charge volumes required.、
Magazine must contain 1..100000 charges.、
Positive activation count and cycle, nonnegative finite damage/reload required.及module.launcher1/1795。
原两请求/技能/状态/安装/Items顺序不改。枚举全部occurrence，核原新完整RawLine/Record与
唯一字段；只更新关联sibling provenance哈希。缺显式容量不是显式default0，不补38。
预检前后身份同SHA d5086415592bd00f9efbe7d349b771cb92c6626440eb08245e5b7e8d942db625。

## 原规则与完整性

直接冻结源：EveFitting866–895、847–853、1033–1052，EveReload1–28，Reload72–76，
EveCrystals53–57只界定排除，DogmaGraph101–166、Data/EveWeaponBaseline1–81、Sde263–299、
EveCompiledFit公开六投影及Serialization/Attributes.Finite。可有界补读相关序列化/模型记来源。
每pair内final→flight→crystal/reload→Finite(volley/cycle)，随后下一pair；库存不是读取trace。
普通非晶体reload先group/显式38及161，符合才Read最终56/unit null；56!=1不读后三根。
否则按38/unit9→161/unit9→1795/unit101并除1000，三读完成后才Project；51沿final原read。
decimal容量保原转换/零精度/binary ratio/decimal.Floor及1..100000顺序；ColdSustainedDps
保damage*count/(count*cycle+reload)原IEEE顺序，仅终点Finite，不用floor(double)或改代数式。

正式观测保完整原/派生31字节/manifest/Git blob、所有Changes/provenance、请求、Data/Plan/
定义/实例/绑定/技能/来源、实际Store/ZIP/index/首记录合并与重复、80字段和六投影/null/顺序。
额外保56/38/161/1795及51、四damage和64的完整定义、显式/default来源、最终Trace、
真实modifier/技能绑定；原两完整Plan/source库存复用，不裁旧字段。所有double原64位，
Raw数字另外核原位，不能把原容量/volume或raw56替代最终值。无Plan保真实失败并停目标入口。

## 独立项目与身份

新类仅放ReloadReference/Capture/，消费者放独立Consumer/。Capture.csproj位于requests/T160，
EnableDefaultCompileItems=false，精确Compile新Program/Capture源及下列18整文件Link；
不ProjectReference整个integration，不改18辅助或裁掉未调用方法。主控已核18份与T155树原字节同。

下列路径前缀均为tests/NEngine.Integration.Tests/：

- EveStaticData/StaticDataFixture.cs；NativeFitting/Input/InstanceFixture.cs。
- NativeFitting/WeaponSourceReference/WeaponCases.cs、WeaponFixture.cs、WeaponSources.cs、
  WeaponSourceAssertions.cs、WeaponStore.cs、WeaponCapture.cs。
- NativeFitting/HullReference/HullJson.cs、HullCapture.cs、HullCases.cs、HullSources.cs。
- NativeFitting/QualificationReference/CalibrationCapture.cs、CalibrationCases.cs。
- NativeFitting/Effects/Declarative/EffectFixture.cs。
- NativeFitting/ChargeReference/ChargeCapture.cs、ChargeCases.cs、ChargeProjection.cs。

唯一直接生产ProjectReference为Admission；实际传递Kernel/Dogma/Rules.Eve与构建分析器照录。
raw Core用Reference/Private=true。允许xunit.v3.assert 3.2.2及原继承BannedApiAnalyzers4.14.0；
无runner/Test.Sdk新需求。新依赖图不是旧同构Probe锁，先产生并呈报新完整锁/项目SHA由主控核，
再prepare固定SDK/原生locked restore/audit。不得复制旧大锁冒充新图，不关审计。

主控已核T160独立项目和完整六项依赖图，批准按以下原字节prepare：
Capture.csproj SHA256为74613896c257ee31ac3ca45aab5384c859d9d8d3314f3b891a0a31df18a32e6b；
packages.lock.json为540b37bae021235cc3a6500742b93437f42b3cc91a0085d45d7b1ea81af1a64a。
两个包的版本/contentHash与当前原锁一致，四个生产Project及全部边与实际项目一致；
直接assert与旧锁传递assert的角色差别如实保存。18整文件Link、唯一Admission引用、
raw Core Private=true及无runner/Test.Sdk/integration引用已核；不批准新增依赖或冻结预检。

capture-plan按真实编译/运行依赖列capture、auxiliary、oracle、input、schema、lock六组；
计划本身入身份，所有捕获源、18辅助、实际生产构建源/项目/配置/锁、原31数据/两请求、
source manifest、serializer及原raw资产完整保存，生产源含bin/obj时用精确file，不误吸生成物。
消费者/反例及整个integration程序集不列入捕获依赖。新增包/版本/行为集中请求，普通补读自主。

运行前核入参identity与实际Capture/loaded Core/生产程序集及每对PDB的位置、长度/SHA；
PE CodeView GUID/stamp/age与PortablePDB ID关联，实读Program、新捕获源及18 Link的
SHA256文档checksum，交叉绑定实际源；生产源码/生成文档与构建来源另如实记录。
run.json只由实际执行程序保存format1、同identity、实际argv、exit0及runtime_verified_by_capture。
运行后再核同一身份，在任何重编前seal完整observations/依赖/实际历史DLL-PDB。
不改旧1081原资产，不复用T155二进制或ignored预检身份冒充新捕获。

主控只审一个具体manifest SHA，明确批准文件/目标后才publish到ReloadReference/Approved/，
完整复制原字节，不裁成九observed子集、不覆盖已有候选或目标。旧T157/T159不迁移。
消费者严格核发布bundle历史原字节/集合/身份及真实公开重跑的完整九结果，另用有限反例
验证漏字段/null/64位/数组/来源序/来源字段/Message/Raw±0及身份错配必失败。
当前重编/删除bin不能改历史身份；inspect的历史完整、capture_matches和current_runtime_matches
分别如实报告，不把历史核验称当前输入相同，不因单改消费者重捕获。

定向dev后早commit/submit；build180/dotnet900/handoff60由主控组合验收，零警告/失败/跳过。
只授予九项有限公开参考，不迁移生产/Host/Kernel/API，不改旧fixture/冻结/期望。
晶体/特殊family、额外容量上限/精度、DPS溢出、跨pair混合首错、战斗/补给、完整资格/兼容/
adapter/五Pending、性能/跨平台、T201–T205/T110/注册及产品门控不变。
