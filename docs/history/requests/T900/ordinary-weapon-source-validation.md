# 原配对中的武器周期与伤害来源消费

T156依赖T155获批机械冻结、精确集成及当前接受的八例完整来源参考；正式接受前不能launch。
已实测预探针仅证明通路，默认十进制/不完整来源不得作为生产卡冻结期望。
T143/T146现有配对消费者和Host API是已集成稳定基础；机器依赖只列T155当前接受，
完整主线证据核原及演进后行为，见weapon-source-baseline-dependency；不强刷已变旧blob。
T153/T154不是本卡产物依赖。

## 最小公共演进

在原EveOrdinaryChargeValidation增加ValidateWithWeaponSources(EveFitInstancePlan)。
原Validate(plan)保持Scope0及原全部行为；两个入口进入同一内部逐pair实现，不调用两次检查，
不重新准入、不调用冻结引擎、不展开效果、不构图/求值、不计算baseline输出。
Scope追加RawConventionalWeaponChargePairAndWeaponSources=1，原值0不变；结果Scope保存实际值。
Result其余公开成员不变；既有内部构造可委托明确scope的内部构造，禁止optional替代旧形态。
EVE_CYCLE使用既有FailureKind.Value，不新增状态或失败类别，不改Kernel/API快照。

Host两普通入口共用Prepare，仅其Validate调用改新入口。InstanceRejected先于新资格，
非LimitedComplete沿原ChargeRejected早停；成功原对象继续传递到应用/规划/图/session。
原显式入口、结果构造和enum不改。T153的Hull应用属于后续层，不改其生产/测试文件。

## 原序与来源

保持特殊屏障/唯一default34或101、按原实例扫描模块、OtherId配对、pair/module/实例索引。
每pair执行原显式604/605/606/609/610固定序，先各unit115与非负再匹配group；炮随后module128
再charge128各unit117与非负及直接double比较。组/尺寸失败保持原字段/来源/读取前缀。
通过后立即读module51/unit101，非负检查成功后执行value/1000，seconds<=0返回
EVE_CYCLE / Cycle must be positive.；禁止用raw>0代替转换后判断。炮再读module64/unit104，
导弹跳过64。随后charge114、116、117、118，各unit113及非负，严格逐项顺序。
51/64/四伤害均原Data.Attribute显式读取，不替换最终值或默认值；不新增finite/夹紧规则，
数据准入的非有限拒绝保持。规则来自冻结源码，不以八样本type白名单实施。

新Scope当前pair只有完整来源成功后才加入CompletedPairs；失败保之前全部完成pair、
实际Attempts含首故障及ValidatedInputs单位/非负成功前缀，不读取后字段/后pair。
51零的Read已通过单位/非负，所以同Attempt仍属于ValidatedInputs；Cycle失败定位同一Attempt，
当前pair不完成。Data/Unit/Value故障及四字段/null按获批原参考精确复现；Group无伪属性定位。
Pair、Instance、TypeSource、ModuleDogma/ChargeDogma、Definition、Raw.Source保持原对象；
失败缺值/缺定义保持实际status/null，不补Source。集合封闭只读，结果不受交错输入影响。
无charge模块不分类/不读取，离线装载pair照常检查。原bare_weapon_and_charge指武器加弹药，
不代表无弹药武器资格；不声称固定全局Hull/charge/来源首错或完整Analyze等价。

## 旧控制精确开放

只开放以下原方法；未列方法保持。下面行号是当前main定位，实施以方法名为边界。

| 文件/方法 | 范围及原断言保持 |
| --- | --- |
| ChargeHostAssertions.Owned（31起） | Scope断言0→1；原50–67全Attempt对象/位值/只读断言保持 |
| ChargeHostTests.Frozen_combinations_preserve_boundary_pair_order_and_diagnostics（29起） | 58新来源辅助；成功每炮9项/三pair27项；原第一坏pair/无charge/诊断全保持 |
| ChargeHostTests.Both_entries_keep_pair_failure_fields_and_success_before_cpu_fault（110起） | 122新来源辅助；原失败/后CPU资格位置和无用户结果保持 |
| ChargeHostBoundaryTests.Unsupported_stops_before_application_and_retains_only_actual_prefix（19起） | 仅later控制局部补21/31合法raw51/四伤害及单位；首101完整6读；原屏障/索引/前缀保持 |
| ChargeHostBoundaryTests.Pair_failure_preserves_completed_and_attempt_prefix_from_unmodified_reference（52起） | 60新辅助；second-pair-cross第一完整炮9+第二604共10读；其它首坏前缀不改 |
| ChargeHostBoundaryTests.Successful_charge_survives_planning_or_graph_rejection（78起） | 原9读→27；完成pair/后续planning或graph拒绝原断言保持 |
| OrdinaryFaultTests.PilotFormulaFaultUsesTheSameExplanationAndOriginalTrigger（70起） | 仅本方法补raw51与四显式伤害/unit101、113，保原pilot212图域故障/位置/解释/来源 |

禁止改公共ChargeStructureFixture/PilotDamageFixture/NumericFixture、旧ChargeAssertions、原期望
或参考。T151 SkillHostTests:89和T153 HullHostTests:114只在第一pair坏group或特殊屏障分支，
没有51/64/伤害读取，原调用不需演进。其它Host目录未发现Scope0/固定charge读取数断言。

## 严格新来源辅助与验收

新WeaponSourceHostAssertions在新测试目录内，复用旧Equal/Json/Identity但不改旧Sources。
接收旧PairSources、原Scope1结果和测试规定的完整有序Attempt定位序列；先精确核Count及
每项PairIndex/InstanceIndex/AttributeId/ExpectedUnit。禁止用实际Count截断期望或只验出现项。
group/size每个Attempt保持原Sources全部冻结64位、单位、TypeSource、Instance.Source、
缺值status/null及Definition/实例Same语义，完成pair原typeDogma/实例来源Same也保留。
每个新增Attempt必须核Data.Attribute的status/origin/unit/64位/Raw.Source引用，以及
原Plan实例/定义Same；Available还核Instance.Attributes原值位/Origin/Source Same，
缺失项保持真实null，ValidatedInputs保持实际单位/非负成功原对象序列与失败尾部。
完成pair必须具备完整新尾部，失败只允许真实前缀，导弹无64，不能仅过滤extra后不验证。

T155八例分别在独立入口及两个Host入口核获批公开四字段异常/null与成功来源投影，
原SourceManifest/输入/派生文件身份和全部64位保持；新来源另对完整冻结Plan/Store投影，
不以新Data与新消费者自洽替代独立参考。本冷资格不产出完整Analysis/Baseline公式。
结构控制有界覆盖新读取顺序、51unit/负/零、64/四伤害、缺定义/显式值与默认不代替、
正负零/极小正cycle、后pair故障/后unsupported、无charge/离线/非样本34/101与Same/封闭集合。
null queries证明Host早停无Application/规划/图/session/数值/解释；后续拒绝保新原对象。
原Scope0/T142/T143/T145全部控制、十二合法全图/全根与预算/129链/解释/故障前缀保持。

写域及机器入口以本卡与docs/plan/tasks.json交集为准。生产仅两个原ChargeValidation文件和Host一处；
新消费者/Host测试目录、七旧方法所在四文件、两规格及requests。禁止Application/Hull/Graph/
session/Kernel/旧参考/公共fixture改动。T153不构成代码依赖或写域冲突；主控集成串行，
最终主线组合仍须验证，不能据此宣称全局优先级等价或产品完整。
build180/dotnet900/handoff60按当前规范排队，零警告/失败/跳过，1081Seal前后保持。

## 阅读规模

配套read已存在的28文本及ChargeValidation三文件按大小约165241字节，
T155七C#约30714字节；集成映射见ordinary-weapon-source-reference-review，
正式当前接受前不能launch。建议read_budget_bytes=250000给批准合同/卡/新增规格/完整源码
余量；机器读取夹具/冻结JSON不计入正文灌读。正式集成后由主控packet重测，不把预算当正确性。
工具machine_read只登记符合原Fixtures路径规则的31夹具和两请求，不为本卡放宽路径防护。
原八武器JSON/identity及三旧expected.json在原目录按上述限定机器解析，保完整来源投影；
不搬迁/复制冻结文件。当前完整tests输入及T155参考接受直接绑定其真实原字节。
只读源最短链：EveWeaponBaseline全文1–81；EveFitting313–377与866–876；Sde263–299。
正文SHA分别daa9a74949be7f0088b04dbe24a15f0607d0598169bf87f3250c6292f68e8b83、
e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16、
50e8aa9574c85ddee9c1253af1407d63f71abeda8c80fe3279fcb951b3baccff。
范围内相关补读自主记录来源，不扩beam/晶体/Vorton/脚本等机制。五Pending/完整资格及门控保持。
