# 普通 empty-drones Scope6 正式参考合同

T174按本合同建立新的独立Capture、完整候选与只读消费者。依赖仅T113/T114真实准入与
两份原helper、T168固定原请求及工程模板；不等待T173接线，不读worker树或在途程序集。
工程路径为docs/requests/T174/Capture.csproj，唯一发布目标为
tests/NEngine.Integration.Tests/NativeFitting/EmptyDroneBayReference/Approved/.bundle。
这是工程与审查合同，不批准尚未出现的manifest，不代表参考接受或Scope6产品完成。
生产接口、原位置Overflow传播与默认闭环见ordinary-empty-drone-bay-contract。

## prior与身份边界

原round2/round3是实际禁cache双公开入口先验，AcceptanceEvidence=false；用于证明下面九例
可达，不是正式bundle。原31文件/派生来源、完整Store/ZIP/index、准入Data/Plan、raw Core/
PDB内嵌源码已独立核。Plan包含完整Data，不能因DataDumpOmitted标记声称Data未保留。
它们没有封辅助实际xunit.v3.assert.dll、原Integration项目/锁与完整第三方加载闭包，
也没有独立plan/run/seal/approval链。原身份缺口不能事后补写成当时已经成功封存。
保原捕获、运行字节与失败；新参考必须以新独立编译/运行身份形成，不回写prior或T168。

## 最小独立编译闭包

独立Capture启用EnableDefaultCompileItems=false、net10.0、SDK10.0.401及锁定还原。
自己的Program、控制、观察与身份辅助显式Compile；只Link以下原源码，不改helper：

- tests/NEngine.Integration.Tests/EveStaticData/StaticDataFixture.cs
- tests/NEngine.Integration.Tests/NativeFitting/Input/InstanceFixture.cs

两helper的真实依赖为Admission、raw Core、Xunit.Assert；直接完成原Files/Seal/Compile/Store。
不反射加载整个Integration程序集，不引用其runner，不调用旧MixedTailCapture.Run或引入
原18-Link家族。直接调用EveStaticDataAdmission与EveFitInstanceAdmission，不注图/替换Store。
新观察器仅在参考层保存真实Engine与System异常，不把捕获策略移入生产或热路径。

直接ProjectReference Admission，传递Kernel、Dogma、Rules.Eve；完整构建还包含Analyzers及
继承BannedApiAnalyzers4.14.0。Reference raw NEngine.Core.dll，Private=true，实际加载DLL/
PDB必须等于原raw字节。PackageReference只需xunit.v3.assert3.2.2，完整新锁与T168同构
项目图、版本/contentHash机械核；不关闭audit/TLS，不引入xunit.v3/Test.Sdk/visualstudio runner。
Integration csproj与packages.lock.json仅作为helper原出处元数据保存；不冒称它们决定新
Capture运行图。新Capture自己的csproj/lock/assets才是运行依据。

若实际改为加载Integration.dll，本最小方案失效；须先审定其全部Compile/项目边/锁/
generated/Imports/第三方加载闭包，不能只多封两份配置就称闭合。
新增真实包、版本或构建行为须集中审定；同构模板可按WORKFLOW自主机械核并prepare。

## 六组capture-plan

最终JSON严格使用reference-bundle-contract的format=1、dependencies六组及runtime。
相对根路径使用/；不创建占位SHA或未知生成文件。实施者机械评估完整真实清单，主控一次
审查具体Compile/导入/锁/运行literal闭包。混合源码/输出目录使用精确file，不整树隐含过滤。

| role | 完整封存对象 |
| --- | --- |
| capture | 新csproj/全部Capture源/plan生成工具/compile-closure/dependency pins/观察实现；deps/runtimeconfig/实际package DLL/assets/nuget.g/Imports/generated源；reference_bundle两入口及合同 |
| auxiliary | 两Link原源码、Integration csproj原出处；新实际helper先核完整闭包及owner |
| oracle | ORACLE.json所列完整raw源/项目/配置/锁、raw/bin及身份；原PDB内嵌generated源码及checksum，不改冻结目录 |
| input | eve-static-data完整31文件/manifest/minimal-control；固定原gun-missile请求、九份原控制说明/合法token；其他请求仅实际引用时列入 |
| schema | 新observation-schema.json，含成功/Engine/System异常形状、null/64位/顺序 |
| lock | global.json、Directory.Build.props/targets、NuGet.Config、.editorconfig、两Banned清单、Capture/传递项目/Analyzers真实锁及Integration原出处锁 |

六组均非空，同路径只一role，selector不重叠。完整编译来源封存不等于调用全部业务API，
不为未调用机制挂宽owner依赖。消费者与后继Host测试不入capture身份；改消费者不重捕获。
附全部机器Compile/ProjectReference/PackageReference/实际Imports/generated来源、本树
project.assets.json/nuget.g；方法窗口不是编译身份替代品。外部SDK/缓存记实际位置、版本、
完整locked restore回执及内容身份，不借另一树缓存冒认本树。

## 真实运行身份

runtime七对槽只放实际有匹配PDB的Capture、loaded-oracle、raw-oracle、Admission、Kernel、
Dogma、Rules.Eve。核各真实Assembly.Location、原DLL/PDB/SHA、CodeView Guid/Stamp/Age及
PortablePDB Guid/Stamp。Capture两Link与全部自身Compile文档逐checksum绑定；Core全部
embedded/generated原字节保存并校验，不能把可由PDB恢复的源笼统记为缺失。

实际断言程序集是xunit.v3.assert.dll；与全部非framework第三方/native runtime资产保存原
字节并列capture精确file。package无PDB如实记录absence，不造空PDB/配对槽，不改工具规则。
每包同时核锁resolved/contentHash、assets、实际加载Location/SHA；锁不能替代运行身份。

按自己的deps/assets先加载声明闭包，再取前身份，至少typeof(Xunit.Assert).Assembly确认
断言DLL真实位置；全程记录AssemblyLoad，公开Analyze/Compile及完整投影后核最终集合。
未知非framework加载、路径或hash使本次捕获失败并保原失败；不得事后补plan追认成功。
native资产同样核原字节/实际来源，不以只枚举NEngine.*代替完整闭包。
LoadedAssemblies保存全部非动态FullName/Location/SHA；framework单列真实runtime路径/
版本/文件身份及runtimeconfig/SDK环境，不拿framework清单替代package封存。
捕获前后核同一来源集合/SHA、运行映像及Store集合/SHA，任何重编前立即保存原运行字节。

## 九个固定样本

全部请求逐字节等同docs/requests/T168/inputs/gun-missile.json，empty drones及Rifter587原
gun-missile双武器、技能、安装顺序不变，SHA：
40f332eacb199af6147dc16332aadb93b8626d4a3ee762ba9f96158b01c64bad。
原获批副本、完整T168 manifest f66b3e8d1ad5844e4688b5540a33fc72d93e499d7e01bce031e0f96a23a29786
与批准/发布身份机器核；不改旧参考。
控制仅从完整原31文件逐唯一occurrence派生，保old/new原行、字段及全部新来源。
下列是已有prior实际观察，不用源码或库存计算器生成新oracle期望；正式捕获重新直接运行。

| case | 唯一控制 | 双公开入口的原行为 |
| --- | --- | --- |
| natural | 无 | 成功，range bits40d3880000000000 |
| range-upper | type1373/458显式1e9 | 成功，range bits41cdcd6500000000 |
| range-over | 上值下一binary64 | EVE_DRONE_CONTROL_RANGE |
| count-intmax | 352 definition default2147483647 | 成功，MaximumActive2147483647 |
| count-intmax-plus-one | 352 definition default2147483648 | System.OverflowException |
| final-zero | 458 definition追加maxAttributeID459，459保原default+0 | 成功，range bits0000000000000000 |
| final-minus-zero | final-zero仅459 default原token=-0.0 | 成功，range bits8000000000000000 |
| final-negative | final-zero仅459 default原token=-1.0 | EVE_DRONE_CONTROL_RANGE |
| count-over-final-negative | final-negative再352 default2147483648 | 范围拒绝先于checked |

bound及混合控制保1373/458原显式严格正20000、definition unit1；459原unit1、无自身min/max、
pilot无459显式。不增加副作用/改早准入凑可达。九例真实T113/T114均须重新证明准入。
早源458负值/−0/错unit是EVE_CHARACTER_ATTRIBUTE，不充最终范围/单位差分；最终错unit/
非有限未证明可达，保持未知，不放开正源。九例不冒充全部资格或无人机分支覆盖。
既有正式参考/测试守护tail失败/reload skip/Scope0–5及q/user故障；新字段/场景另行有界捕获。

## 完整观察与有界生产投影

每case两个独立new EveFitting(store,useAnalysisCache:false)，各Parse原UTF8并直接调用
Analyze/Compile；Analyze失败仍执行Compile，不用NoPlan省旧入口，不反射unwrap异常。
保ThrowType/ThrowMessage、EngineFailure及原四公共字段：

- 范围拒绝：NEngine.Core.EngineException；Code=EVE_DRONE_CONTROL_RANGE；
  Message=Finite bounded native drone control distance required.；Details/Issues=null。
- 溢出：System.OverflowException；ThrowMessage/Message=Arithmetic operation resulted in an overflow.；
  EngineFailure/Code/Details/Issues=null，不造EVE_DRONE_COUNT或默认Bay。
- 失败Analysis/Compile/CompileAnalysis=null，不补成功资源/trace，admitted Plan不是执行记录。

成功保完整Analysis80序列化字段、Compile.Analysis/Source/FitHash/GraphHash、完整ExportGraph
所有根/元字段与EvaluateBase。所有null/数组/对象键顺序、double原hex16保持；Analyze/
Compile共有值逐项核。完整Data/Plan/定义/实例/技能/绑定/来源保无损gzip，不剪成几根。
原31/派生31/manifest/provenance、Store全目录/ZIP/manifest/index/coverage、前后identity/
运行字节/加载集合、input/control/artifact index全部保存并逐成员SHA核。

未来生产只比后段公共投影：Bay四字段、Scope5三资源及原资源前缀、相关错误/单位与原count/
最终458/容量来源。不宣称新Analysis与旧80字段完整对象等价；完整原观察不能因比较有界而裁。
MaximumActive为真实int，其余原double bits，负零不规范化，Host不从Resource重算Bay。
Attributes/EvaluateBase/SourceInventory是库存，不是重复Read执行trace。新session独立核
Scope5原352/283/1271之后458→283→1271，每次即时unit、范围成功才读两容量，随后checked/
赋Bay。不能因同slot缓存省逻辑Read；ReadIndex/PlanOrdinal/Attempt实际记录分别断言。
失败旧入口没有后续库存/trace，不伪造它458之后尝试了什么。

## 候选、批准与消费者

实际完整计划/闭包审定后按identity→独立真实capture→任何重编前seal→inspect。
run.json记录真实argv/exit_code、完整同一前后identity与已实际执行核验；工具不替程序证明
依赖完整。只新建目录，既存拒覆盖，原失败保留，不回写prior/T168/helper/上游树。
第三精确源码根已由T900纳入完整门控，邻接目录无例外；根不存在不等于参考获批。
主控亲审唯一实际完整manifest SHA及所有成员/运行证明，再以board真实决定编号批准，
独立approval绑定本合同唯一目标后机械publish。执行者不得自批或改工具/源码例外。

消费者不进捕获身份；真实重跑九完整双入口、Data/Plan/控制/Store及全部发布成员/哈希/
批准/历史身份。反例实际拒绝字段/null/bits/负零、数组或对象键重排、原Message、源occurrence
与历史DLL错配；不修改冻结期望/容差。修改消费者不重新捕获，新增缺失观察另建合法身份。
执行者当前dev-build/dev-test零警告/失败/跳过后提交稳定产物，主控当前主线组合完整验收。
参考不等于生产：生产必须经真实planner/RootPlan/CompileExpandedQualified/同session、
默认共同Prepare/Evaluate/Explain/JSON/Files/CLI闭环；后段正常失败保prefix且封用户，
原Overflow直接传播，合成fault/unsupported不冒充旧公开入口可达样本。
非空drones/fighters、其他adapter/五Pending、兼容、性能/跨平台及产品门控保持。
