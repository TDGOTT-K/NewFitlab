# T900：普通配装输入与实例的独立准入

状态：T113 已在主线接受，数据消费者签名、控制资产入口和冻结摘录核验成立。
T114 的 native_instance_data_contract_review 工程门控已解除；先执行实例小卡，再拆效果/显式根求值。
本请求批准实例冷接口与范围，不在未完成工作树上编程或改冻结任务，不需要客户代审普通工程决定。

## 接口与路径

新增 `EveFitInstanceAdmission.Compile(requestJson, admittedData)`，admittedData 为
T113 的 AdmittedEveStaticData。返回输入拒绝/能力限制或不可由外部构造的 EveFitInstancePlan。
计划包含同一原输入 SHA、已准入数据 manifest/subset 身份、完整属性定义和有序只读实例。
实例保留 type/group/category、owner/ship/location/other、online/overheated、
值位/Origin/数据来源与必需技能原序；Active 保存为独立声明状态，不加到旧图不存在的item字段。
允许本路径内必要 DTO/枚举。该计划只有输入/实例已准入，不意味着完整图、有效安装或运行资格。

允许新增 src/NEngine.Admission/NativeFitting/Input/、NativeFitting/Instances/、
tests/NEngine.Integration.Tests/NativeFitting/Input/、docs/specs/native-fit-instances.md、
docs/requests/T114/。不修改 Kernel API、T112/T113 API、Dogma 算术、依赖项目或现有测试。
若消费 T113 缺少已批准数据视图，写最小局部请求处理，不能自行重写数据加载或绕过准入。

## 冻结行为与支持边界

正文依据 native-static-builder 与 native-static-builder-core 的已批准窗口，固定 commit d45e7547。
执行卡只读 EveFitting 1～40、241～446、1033～1055 的相关普通输入/实例段，
EveDogmaAttributes、EveCharacter、EveTargetCounts、EveFitMetadata、EveRequiredSkills、
EveSourceTemplates、EveHullInstallation 及 DogmaGraph 公共模型；
ID规则仅补读Fitting/FittingCompiler.cs 241～245（289字节）。
其他旧函数只按卡精确定位，不通读完整旧模块。完整 Analyze 与默认根/指标仍不在本卡。

身份为1～80 ASCII，首位字母/数字，其余字母/数字/下划线/点/减号；不得规范化或改写。
pilot 是 type/group/category=0，四基值来自1373，不把pilot类型设1373。
ship、模块/紧随弹药及技能按冻结顺序构造；OtherId双向，遗漏技能显式0且有不同Origin。
必需技能六对及队列首见规则按任务卡，不能按type ID重排技能。
type属性与types的capacity/volume/mass数值相等判断沿冻结行为，保留首个显式值的原位。

只构造普通舰/装备/category8弹药/技能实例；尚未证明其武器/弹药family或配对能力。
特殊舰group963/1305、非空Subsystems、非nullTacticalModeTypeId、变异、
非空脑插/增效剂/无人机/舰载机、库存及外部context明确能力限制，不能忽略。
省略集合使用已确认空默认，显式null为结构错误，不能当空或能力限制。
Active applicability、武器/弹药完整匹配、效果支持、槽容量、CPU/PG等计算由后续卡完成，
计划暴露尚未完成的职责，不给CanRun/有效配装等承诺。
Effects/ChargeCompatibility/ActivationApplicability/Installation/Resources分别为Pending枚举状态。
必要源类型/属性/单位资格在本冷入口验证，不在后续数字热路径重复检查。

## 验收与门控

四固定图的全部实例字段、顺序、值位、Origin、RequiredSkills及所有权精确差分；
完整definitions对照已准入数据，不能用裁剪snapshot来假造完整定义集合。
至少一次合法模块输入重排，使用独立测试期冻结引擎重新生成期望实例，不抄写预期产物。
测试期可从 T113 独立原文件生成旧 SdeStore，旧 DLL只用于期待值；生产无旧Git或Core依赖。
冷请求原 SHA 与旧规范化FitHash分开，未证明的等价不宣称成立，不制定历史文件兼容承诺。
实际 build/dotnet/handoff，零警告/失败/跳过；主控一次一包评审、当前证据与精确集成后接受。

解除门控前必须核T113实际只读视图：build/manifest/subset绑定，type→group→category，
types原可选属性存在性，完整definition字段，typeDogma显式数值/缺记录，以及原记录全部来源。
控制夹具必须经真实公开数据准入，不能反射或手造已准入对象；若固定manifest约束阻挡控制数据，
主控先审定最小测试方案，不能降低生产准入门槛。原manifest/31文件/十二表及当前证据必须齐全。

## 实际数据契约

命名空间为 NEngine.Admission.EveStaticData；成功结果 EveStaticDataResult.Data 为
AdmittedEveStaticData。Binding 保存 Format/SourceCommit/BuildNumber/OfficialArchiveSha256/
ManifestSha256，另有 SubsetSha256 与 SourceManifestSha256；这三个 SHA 不能混用。
Types/Groups/Categories 的 ID 为各元数据 Record.Id，关联分别为 GroupId/CategoryId。
EveTypeMetadata 的 Mass/Volume/Capacity 是 double?；其余可选原字段从 Record.Raw 取得，
isDynamicType 没有独立 typed 成员。T114 对需要的原字段在自己的冷准入验证种类与冻结语义，
不能假定 T113 已验证未结构化字段，也不能把缺失与显式零或 false 混同。
Attributes 为完整 EveAttributeMetadata：Name/UnitId/DefaultValue/Stackable/
MinAttributeId/MaxAttributeId；默认值是 double?，界限仍为 int? 属性 ID。
TypeDogma 为 EveTypeDogmaMetadata，Record.Id 是类型 ID；Attributes/Effects 保持原数组序，
元素分别为 AttributeId/Value 与 EffectId/IsDefault。没有 typeDogma 用 TryGetRecord 查询缺失，
已存在记录的缺数组已准入为空。Record.Raw 与 Sources 保留原记录及全部来源，首条投影稳定。

控制数据沿实际公开 Compile 入口生成独立 manifest 和同 31 路径布局，再绑定其实际 hash。
入口不将 4656 行或原内容 hash 写成控制数据必须命中的常量；循环、±0 与第 1001 个不同技能
可在同布局表达。已读 StaticDataFixture 只作为测试取源/封存示例，不能在生产引用测试程序集。
正常固定输入仍使用已封存的原 manifest 和原字节；合成控制不能冒称官方数据。

五个大文件只需要指定窗口，整份文件计量会挤占本卡冷实现空间。
使用绑定完整冻结源SHA及精确行段的只读摘录作为正文，原oracle资产仍完整封存用于测试。
摘录位于 docs/requests/T900/native-instance-sources/；五个原文件都逐Git blob核对固定提交，
manifest记录原SHA、准确起止行、原行段SHA及摘录文件SHA/字节。摘录总33497B，没有改写源码行。
执行者从此正文包读指定段落；原EveFitting、DogmaGraph、FittingCompiler、Sde、TargetCounts全文
不再作为该卡正文计量或阅读许可，oracle生成和冻结差分仍使用完整原资产。
保守packet限300000B，实际窗口正文限240000B，不增加旧阅读窗口、产品范围或约100k token要求。
超过任一实际预算先提交拆分建议，不能通读被排除的旧段落。

## 门控核验依据

T113 执行提交 7d814eaa204319cd8ce709e1388d8341542adecb 精确映射主线
a6183afe4e8ac87d23b414697185faea03891c8f；build-23140b856763、dotnet-2849e9b37d33
和 handoff-dfbfd4a8c9b7 均通过且已用于主线接受，dotnet 实际335项、零失败或跳过。
数据契约独立评审正文74056/75000B，所需视图与控制数据公开入口满足本卡；未添加测试后门。

五摘录独立只读核验锚定 8dd02367ded380869130d553283d96ee55f92a1e，正文8971/12000B。
manifest 的 frozen-reading-windows-v1 格式、固定旧提交、五完整源SHA/Git blob、八行段SHA/bytes、
五最终摘录逐字节一致；源码行/数字改写0、扩大窗口0，合计33497B，只有五txt和manifest。
manifest SHA256 为 5e51005418ea08b476426b48bea06202407d210d87d791a06923a5228f00bd76。
该核验只证明阅读材料身份，不证明T114尚未实现的规则或完整配装能力。
