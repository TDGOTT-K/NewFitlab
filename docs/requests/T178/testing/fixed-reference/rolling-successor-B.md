# B：常规AB/MWD静态推进adapter建议

建议先准备常规Afterburner/Microwarpdrive静态推进合同，再准备非空drones。
用户可在现有普通配装请求中开启推进器，取得实际质量、最大速度、MWD信号半径及同图解释；
无需新input family、第二套计算器或新Scope。不是推进战斗、燃料、轨迹或完整资格合同。
本文件是有界准备与已授权一次public helper探针结果；AO1独占路线/拆分/派工，GUI只按具体
请求integration/acceptance，不二次planning。本worker未获生产实现、full fitting或capture授权。
用户选T177先做1851最小接线，T178消费其固定生产接口，不等T177最终测试/accept。

## 固定基线与选择理由

formal main固定`7b773d4286adf03bffe733a382cbabbea79738c1`；T150–T176按AO1已accepted，不重派。
默认Prepare已选Scope6：`src/NEngine.Host/Static/Ordinary/EveOrdinaryStaticService.cs:36`、`:47`。
该文件最后来源提交`ae6709f7b4e00795b442dd31cf96da2c2a46380f`，Bay消费者来源
`c07b6c86dc5401c3e4cf1284e548a9bc1068b01a`；只消费固定main对象，不消费在途worker树。

| 候选 | 用户价值/真实缺口 | 建议边界 |
| --- | --- | --- |
| 常规AB/MWD | 常用推进器Active时目前被空声明adapter拒绝；已有输入和通用公式链 | 一个静态adapter，优先 |
| 非空drones | 当前输入直接拒绝；Stored也先做实体/完整drone投影，再聚合资源 | 另立跨准入、实例、效果、资格及参考合同 |
| 完整资格/参考补齐 | 当前是有限Analyze政策；公开Compile还拒coverage/errors/resource warnings | 按真实缺口逐合同，不借推进器清空五Pending |

来源：`src/NEngine.Admission/NativeFitting/Input/EveFitInput.cs:42`；
`Qualification/EmptyDroneResources/EveOrdinaryEmptyDroneResourceConsumption.cs:25`
（该相对路径属`src/NEngine.Admission/NativeFitting/`，三行Used均为0）；
`oracle/raw/src/src/NEngine.Core/Dogma/EveFitting.cs:896`、`:913`、`:255`。
因此只取消drones输入拒绝会误报资源，不能把已有Scope6当非空许可。

## 最小生产合同

冻结依据：raw commit`d45e7547f6daba2a9d94707ac30d85b2e60b59c8`。
`oracle/raw/src/src/NEngine.Core/Dogma/EveFitting.cs:631`、`:643`–`:651`：原普通state/category
gate之后、modifierInfo为空才进入6730/6731；非空声明仍走原声明链。
实际helper是`oracle/raw/src/src/NEngine.Core/Dogma/EvePropulsion.cs:13`，没有动态
PropulsionInput依赖；category7/group46与这两个effect才适用。不额外发明TypeId/name/GUID白名单。

按该helper`:17`–`:20`原样核**显式原实例属性**及定义单位，不拿default补缺：module20/unit124、
567/unit125严格正，796/unit2非负；ship4/unit2、37/unit11严格正；MWD额外module554/unit124
非负、ship552/unit1严格正。保原EVE_PROPULSION_UNSUPPORTED/ATTRIBUTE及来源，失败不发布部分Plan。
inactive/未选default不提前验证此adapter；现有state/installation/skill诊断顺序保留。

`EvePropulsion.cs:23`–`:29`的固定边按原位置/顺序生成：

- `<module>.<effect>.mass`：module796→ship4，operation2，penalty=false。
- `.velocity`：module20→ship37，operation4，penalty=true，group=`post_multiply`，绑定公式
  `1 + ((module20 * module567) / (100 * ship4))`，逐原AST；三个slot引用RequirePositive=true。
- 仅6730追加`.signature`：module554→ship552，operation6，penalty=true，默认penalty group。

公式消费同图**最终**ship mass和module speedFactor/thrust，不预算double、不用平坦百分比代替，
不重复训练等级缩放；overheated3175等现有声明可改变20，MWD在线58可改变482，均沿旧链。
保边来源、effect顺序、stacking family、bits/单位与解释。旧请求及Scope0–6不迁移期望。
静态最大速度不是实际航行速度；本合同不引入动态推进、加速/跃迁/战斗动作资格。

## proposed write / consumes与A分域

生产worker只建议授予`src/NEngine.Admission/NativeFitting/Effects/Propulsion/`：
`EveOrdinaryPropulsion.cs`（冷绑定/原校验）与`EvePropulsionExpansion.cs`（原序边和内部公式）。
规格`docs/specs/native-ordinary-propulsion.md`；独立测试域
`tests/NEngine.Integration.Tests/NativeFitting/Propulsion/`及其任务专属requests。
以上是T178卡的写域建议；本worker只写本文件及B专属preflight/probe证据，不改任务图。

共享接点归AO1，T177由producer5独占四file最小接线：
Application/EveOrdinaryEffectDispatch.cs、EveOrdinaryEffectApplication.cs，
Declarative/EveDeclarativeEffectModels.cs（均在原Effects/内）。分类与应用用同一次绑定结果，
原coverage位置追加2/3个target，新的可信internal factory不得让空declaration留RequiresAdapter，
也不授外部调用者覆盖State/Formula权。现有graph拒RequiresAdapter，不能靠worker绕过。
Selectors若真需接线亦归主控；本adapter直接绑定source.ShipId，不需改通用selector。

与A effect/skill/diagnostics共读固定provider、共用主控接点，但worker写域独立；不改
ImperativeSkills/、StateValidation/、InstallationValidation/、技能诊断或既有selector规则。
样本所需Navigation/AB/HSM均有现有非空声明。T178消费真实固定T177 production HEAD、
trusted factory签名/公式入口、完整consumes对象及allow_candidate，不等最终测试/accept。
T177卡明确ResolvedNoTargets/ResolvedTargets，普通空声明仍RequiresAdapter；生产接口未固定，
不虚构factory或HEAD。不能让两个worker竞争application/models，后继shared接线由AO1安排。

下表均为固定main上的真实Git对象；file为blob，注明tree的为完整consumes根，不裁依赖：

| consumes（根均相对main） | 对象 |
| --- | --- |
| src/NEngine.Admission/EveStaticData/ (tree) | `5fe29171e5babc00768eaaf066609179e307b0b2` |
| NativeFitting/Input/ (tree) | `da8a2489587c9e61f45e584b64aad6250ebe83af` |
| NativeFitting/Instances/ (tree) | `a77686cdeb422c83d5f9f7310e756f09d92348c0` |
| NativeFitting/Instances/EveFitInstanceBuilder.cs | `21d40aaec149630058571df060b7bd360a24ee5c` |
| Effects/Application/EveOrdinaryEffectApplication.cs | `d4ddeac2e18cfa3a8ef43ea9c1bcda4f7b97d16d` |
| Effects/Application/EveOrdinaryEffectDispatch.cs | `abc167206ac738d4fa72a7533edeb1e8376ff0ba` |
| Effects/Declarative/EveDeclarativeEffectModels.cs | `7f0c1f4d07c3cf186df42bbaa596ef2f68b51e08` |
| Graph/EveNativeGraphAdmission.cs | `cc76eef121f23a2917784e40bf36ac3acec058bb` |
| Effects/Declarative/ (tree) | `9bde32e874ec9ce212f3e21bd54d58a8b61acfc3` |
| Effects/Selectors/ (tree) | `2319aeb0914e9a6dee379924be818e4d4fd1653c` |
| Effects/Application/ (tree) | `56b7cd42008d39f1eebe3f1bdde82b1a21c05ed5` |
| Graph/ (tree) | `08360cc2ac2ceb6895917dfaad0a8e9cd7d265d2` |
| Qualification/ (tree) | `cdc69a87aa39b0b86e0e1991ca3d92a48e5464ba` |
| src/NEngine.Dogma/ (tree) | `ab7a7cd54e4e96eee27eb69bddb75dcd36eb7d8e` |
| src/NEngine.Kernel/Attributes/ (tree) | `db1cd5c6eb831aa4c56b8a96543e708651457b8e` |
| src/NEngine.Dogma/DogmaModel.cs | `1180654cf2c6de866f22f19c551752299dd2e5bb` |
| tests/fixtures/eve-static-data/ (tree) | `138ed4afef978065301c87de4f6945250e34a275` |
| docs/requests/T168/inputs/gun-missile.json | `9b150726fb7a384e67c35cf1f04f75df7d7b23b9` |

表中NativeFitting/以`src/NEngine.Admission/`为前缀，Effects/、Graph/、Qualification/以
`src/NEngine.Admission/NativeFitting/`为前缀。完整provider families包括Input/Instances、
Effects/Declarative与Selectors、Graph/Qualification、Dogma及Kernel.Attributes；未来卡须列
真实完整编译consumes，不以关键对象表裁闭包。Application/Declarative及trusted factory/spec
须换为fixed177对象，不将当前main治理HEAD31d31b8f冒充T177 production pin。
`Effects/Declarative/EveDeclarativeEffectModels.cs:19`、`Graph/EveNativeGraphAdmission.cs:104`、`:115`、
`src/NEngine.Dogma/DogmaModel.cs:14`、`GraphValidation.cs:66`证明已有内部BoundFormula/AST通路。
未发现Kernel/API缺口，不扩Kernel或创建另一套formula evaluator。

## public oracle：helper已实际通过，full fitting尚待integration

`docs/requests/T900/rolling-source-preflight/B-propulsion/probe-1/`是本次实际证据。
一次task-local Csc exit0/timeout=false、1.125s；一次原public helper exit0/timeout=false、1.484s。
supervisor真实exit0/timeout=false、6.234s，完整child6.156s，整体在≤120s内。
真实shared heavy/checkout receipt在slot-release.json，state=finished/error=null。
最初Python metadata suffix准备错误发生在Csc/native启动前；旁边evidence/保原wrapper、
exit1/原log/failure/finished slot，不重写或追认；随后仅一次编译及一次helper启动。

Compile92例保完整原图投影、2/3原序边与AST、输入binary64 bits、真实异常code/message/details：
439/6731、434/6730自然成功；每个必需属性缺值、缺定义、错unit、0/-1/NaN/+Infinity控制，
796/554零值保原允许；wrong category/group/effect保原UNSUPPORTED。5例成功、87例拒绝。
SpeedMultiplier另16例：4个有限正值成功，12个非正/非有限控制保原DOMAIN/NON_FINITE。
七个定义及显式属性是helper需要的原记录投影；非已准入配装，不调用DogmaEvaluator、
EveFitting.Analyze/Compile。mass1067000/1567000的直接公式观察不冒充最终配装速度。

helper加载本prepared树oracle/raw/bin/NEngine.Core.dll，SHA256
`6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f`。
与T174 round16 raw-oracle DLL/PDB pair一致；525 PDB文档中的helper/interface/math/fitting
4个嵌入源记录再次核当前原源码SHA。实际SDK10.0.401、FX/hostfxr/CoreCLR10.0.12；
381原文件before/after一致，包括原DLL/PDB/deps/源码、五张原fixture表、compiler/config/refpack、
framework/native/host与prepared环境。完整公开接口及所有观察managed/native路径/版本/MVID/SHA
在public-helper.stdout.bin；独立raw streams/argv/exit先保存，机器JSON随后strict UTF8解析。
localized compiler150bytes不强制UTF8或丢字节；stderr真实空仍存独立文件/size/SHA。
编译仅新harness，未restore/重建raw/产品/参考；不是捕获、封存、批准或完整配装PASS。
result.json SHA256=`6a5f3e455e6846c1a88da673948ed0ae995a656258c04097394f4bbd18007c3c`；
helper原stdout SHA256=`346b55b0372946295f96ddecd56aacca836b9fb7202f544d70f4e887738456aa`。
同目录evidence-index.json列25个实际原文件/哈希及92例真实结果，SHA256
`0060bbe1054cf271507ae63caeb830482c32688c6e0a92a1d36a8392d233f8b5`。

### full fitting最终integration入口与样本

公开入口是原`EveFitting.Analyze`（`:172`，useAnalysisCache=false）与独立`Compile`（`:236`）；
两次各new/Parse原UTF8，Analyze失败也执行Compile。共同投影为ship4/37/552原bits、实际边/公式/
来源/coverage及相关拒绝；保完整公开观察/原数据/身份，不能用手算速度充oracle期望。

同一31文件fixture中已有439=1MN Afterburner I、434=5MN Microwarpdrive I与Rifter587。
精确来源根为`tests/fixtures/eve-static-data/files/tests/fixtures/eve-static-3503375/`：
types.jsonl:11/12/28，typeDogma.jsonl:11/12/28，dogmaEffects.jsonl:436/437；两effect均category1空声明。
先用T168原gun-missile请求新增无charge的mid0推进模块，保原两武器原序/empty families；
skills追加3449=3、3450=3，MWD另3454=1，覆盖原必需技能链
（typeDogma.jsonl:149/150/153）。这是后续full fitting建议，尚无该双入口成功证据。

最小候选：AB在线inactive/active、MWD在线inactive/active；active+overheated以原3175证明读取
最终20。独立参考/集成证明这五/六例双入口真实成功或原拒绝，再定共同投影/封存合同。
随后只加必要控制：缺显式值/错unit/正值边界，非空声明继续旧路径，错误family保拒绝；
多推进源的post_multiply排序/叠加仅在原公开输入确实允许时验成功，拒绝不改成成功。
现有数据58/3175、技能222/394/208/225/230/506/243/244皆为非空声明，未知分支不能隐去。

raw EveFitting SHA256=`e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16`；
EvePropulsion SHA256=`b52e7c439b3fd65838249210c67cd21e994b4d33f1375d9c9e3bab87098619d8`，
与`oracle/raw/ORACLE.json`声明一致。旧T174只证明空Bay九例，不能借其批准推进器；
原参考批准不扩展到推进器。helper已实测可行；T178按用户选择消费fixed177 production
立即开发，不等最终accept。full fitting/新冻结期望由独立测试及最终integration合同约束；
无需重捕获既有参考。本worker不扩大本次授权为实现、full fitting或reference capture。

非空combat/utility drones、deployed资源/1730技能、fighters、mutation、完整兼容/资格、
五Pending、战斗及产品门控另需真实合同。用户若改优先级为非空drones，需先决定stored/deployed、
combat/utility与是否包含DPS；fighters及utility目标/战斗生命周期不能默认为同一次授权。
本树原source包6e1ff663与所有dirty notes/失败/93/377/27/37证据保持；本建议不修改任何原字节。
