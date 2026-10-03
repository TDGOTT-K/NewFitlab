# T900：有界自动普通效果的只读Host消费

依赖T126完整评审、当前main固定验证及accept；派发前核最终实际API与读包。
本请求属于既有static-workflow-scope，只接普通静态计算，不开启机制迁移或客户端默认切换。

## 契约与允许路径

新增NEngine.Host.Static的sealed EveOrdinaryStaticService，以真正AdmittedEveStaticData构造，
公开只读Data原引用。Evaluate(ReadOnlyMemory<byte> requestJson,
IReadOnlyList<StaticAttributeQuery> orderedQueries)不接手工效果选择、不补根。
依次只调用一次T114输入准入、一次T126普通应用；成功才原序映射每份选择的SourceId/EffectId
交原T116图准入，成功才一次Evaluate。应用使用同一实例Plan与Data，不重新读文件或封存。
T116内部按原接口重新展开声明是既有行为，本卡不增加复用Expansion后门或改公共图契约。
不排序、去重、过滤选择；原重复选择及预算拒绝保留。不得重新调用T117字节入口再准入。

EveOrdinaryStaticResult不可外构，直接保存InstanceAdmission、可空ApplicationAdmission、
GraphAdmission及Evaluation原对象。State为InstanceRejected/ApplicationRejected/GraphRejected/Evaluated；
每段拒绝之后对象为空，错误优先按上述管线，不让非法根隐藏输入或应用能力/声明错误。
Evaluated只表示取得求值对象，保未知根、default资格、fault、Unsupported及未求值后缀。
Application原coverage/semantic/两ordinal/来源/身份不重写；图semantic单独保留，不二次合并。
底层Plan/Query可访问全部身份、来源、单位、原64位和五Pending；不另造规则/hash/元数据DTO。
数据可共享，每请求编译/状态独立，无可变全局配装、缓存或写回。

仅写src/NEngine.Host/Static/Ordinary/、tests/NEngine.Integration.Tests/Host/Static/Ordinary/、
docs/specs/native-ordinary-static-service.md及docs/requests/T127/。
不改既有T117/Output/Files/CLI/Explanation、Admission/Kernel/Dogma、旧测试/helper/冻结、
项目/包/治理/预算/门控；不增加新效果签名或adapter。不借此支持Caracal或完整普通类型空间。

## 固定有源验收

真实字节→服务管线，五固定Rifter变体仍取真正冻结Wire.Parse/EveFitting.Compile完整Graph/Analysis，
全definitions/items/关系/有序边、coverage/status/reason/targets、semantic及16根80结果逐字段逐位比较。
不以新选择传NativeGraphOracle.Assemble反推自动期望，不读snapshot数值、不扩冻结helper正文。
Caracal原请求必须ApplicationRejected，首missile空adapter原instance17/effect2/effect660、
已有coverage/semantic前缀与原失败全部来源保持，后段对象为空；即使根非法也不能掩盖它。
与独立底层调用逐字段对照包装、所有权、状态与来源，但底层自比不代替冻结差分。

控制固定至多16输入：非法request/身份优先；application签名/后项声明优先；重复效果→
原T116第二选择拒绝；非法/重复/空根原预算；unknown/default未授权/missing；
success后fault/未求值后缀；±0；Unsupported；只读不可外构/五Pending。
变异用T126已审真实源签名及31文件公开准入，不为测试新增生产签名或手造Admitted。
同请求重复、不同固定输入交错及八请求有界并发核状态独立；不扩性能或跨平台承诺。
如控制被上游真实准入先拒绝，准确核原错误，不制造不可达输入或降低断言。

任务图与卡由主控在API核定后登记。阅读预算220000B，必要helper定向计量，超出拆分不增预算。
先raw→patched完整1081封存；主控核原生NuGet审计缓存并错峰数字；固定build180/dotnet180/handoff60，
零警告/失败/跳过，最多两轮有因修复且保原失败。提交保完整launch身份、scope及原证据。
主控一次完整单包、独立语义/回执范围审、精确串行集成、当前main验证后accept。
这只使已验收普通子集可不手选效果地计算；T201–T205/T110、大规模迁移、正式注册、
业务兼容及27产品资格门控保持，不报告完整配装/新引擎产品可用。
