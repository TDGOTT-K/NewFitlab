# 混合武器完整公开参考

本参考只比较冻结公开通路，不接生产或 Host。输入是 Rifter587、炮484/178(z.gun.20)、
轻导弹499/210(a.missile.3)，原 Rifter/Caracal 请求技能并集 level5；两个 high 槽按 Items
原序给 slotIndex0/1，online=true、active/overheated=false、mutation=null。

六个固定输入来自 MixedTailCases，保原两请求、新输入原 UTF8、独立 input/manifest/subset/
sourceManifest 身份。完整31文件每例独立派生；每项 source control 在全部文件中仅一次，
核原值及64位、完整前后 RawLine/Record/路径/行号/字段，provenance 只更新关联 sibling SHA。

| case | 顺序 | 相对原来源的控制 | 冻结公开结果 |
| --- | --- | --- | --- |
| gun-missile | 炮→导弹 | 无 | 完整成功 |
| missile-gun | 导弹→炮 | 无 | 完整成功 |
| first-flight-later-final | 导弹→炮 | 210/37=0，3300/441=-20 | EVE_MISSILE_FLIGHT |
| first-reload-later-final | 导弹→炮 | types499.capacity=0，3300/441=-20 | EVE_RELOAD_VOLUME |
| final56-skip-raw1 | 炮→导弹 | effect414目标51→56，types484.capacity=0 | 炮跳 reload，导弹成功 |
| final56-select-raw2 | 炮→导弹 | effect414目标51→56，3300/441=-10，484/56=2 | 炮选200发 reload |

四成功保存80个序列化 Analysis 字段，独立 Compile 的 Source/GraphHash/FitHash/Analysis/
ExportGraph/EvaluateBase 六个完整投影；全部 Graph、EvaluationKeys、元字段、解释、Coverage、
null 与原序保留。每例用两个 new 禁 cache 引擎分别 Parse 相同 UTF8 运行 Analyze/Compile。
double 沿原 DoubleBitsConverter 保存16位 binary64；Raw 数值和原拼写另核，含负零。

失败保持 Code/Message/Details/Issues，末两字段 null；Analysis/Compile/ProjectionFailure=null。
flight Message 为 Positive flight speed, lifetime and HP required.；reload Message 为
Explicit finite positive magazine and charge volumes required.。后炮原 cycle3000 正值，技能
3300 的原132效果沿 level5 使441=-100，再经414/op6使最终51=0；失败不补后炮结果或读 trace。

最终56的 skip 例 raw1→0.9(3feccccccccccccd)，炮 Reload=null，reason 为
ONE_CHARGE_PER_ACTIVATION_REQUIRED；select 例 raw2→1，炮200发/10s，ColdSustainedDps 位值
402320c6318c6318。两例保持原技能绑定、skill.3300/441、
skill.3300.414.0.module.z.gun.20、penalty1 和 applied_static/MatchedTargets1/Reason=null。
完整成功中 Weapons 对象键严格等于 Items 顺序，不由词法序或 HullJson 排序比较代替。

## 来源和身份

独立 Capture 项目只直接引用 Admission 与 raw Core，精确 Link 已审18整辅助文件；assert3.2.2
及继承 Banned4.14 的完整锁图与已审模板一致。真实依赖按本代八个 accepted_artifacts pin核对；
T165/T166/T167 不是规则依赖，已存在生产源码仍进入 Admission 的完整编译身份。

capture-plan 六组包含真实 Capture/Program/18辅助、生产 Compile 与生成文件/项目导入、配置/
SDK/锁、完整 raw 封存资产和 serializer、原31文件/两请求/native-graphs、新六输入/schema。
compile-closure 记录固定 SDK 的实际 MSBuild 评估；消费者和反例不进入捕获身份。

捕获前后核同 identity、实际 Assembly.Location、Capture/loaded与raw Core/Admission/Kernel/
Dogma/Rules.Eve 七对 DLL/PDB 哈希与 PE-CodeView GUID/stamp/age、PortablePDB ID；核文档
checksum 对应原源码字节。原 oracle 缺失的 generated 文档明确 unavailable，不借后来源。

完整 Data/Plan/定义/实例/技能/绑定/来源及 fixture-plan 无损 gzip 保存。实际 Store 全目录、
ZIP/index/manifest/身份及 first-record merge 的原序/重复 occurrence 全保；它是原31文件
派生的 test-only Store，不是官方 archive 或只含用户根的子集。OriginalWeaponSources 和
SelectedSourceInventory 是库存；成功 FinalAnalysisTrace 来自完整公开 Analysis，不证明实际读序。

工具顺序为 identity→真实 capture→任何重编前 seal→inspect；历史 runtime 和当前相符状态
分别报告。新候选在 .tools/T168/candidates/round2，manifest SHA 为
f66b3e8d1ad5844e4688b5540a33fc72d93e499d7e01bce031e0f96a23a29786。
主控决定1223批准该精确完整 manifest 与唯一目标 MixedTailReference/Approved/.bundle；
独立 approval-round2.json 绑定同 SHA，机械发布保完整原字节。捕获/批准/开发检查不代表产品接受。

## 消费者和边界

消费者核全部发布文件集合、哈希、批准目标和历史运行/源码/PDB 绑定，再真实重跑六例，
逐完整解压字节比较 Data/Plan/控制、完整公开结果和 Store。HullJson 核字段/null/数值位及
数组来源序，完整字节流和 Weapons 明确序断言补其排序 key 的盲区。
有限破坏反例覆盖漏字段/null/bit/负零/数组/来源/对象与Weapons键序/Message/控制源字段/
occurrence/历史 DLL 错配，实际比较必须失败；不改期望或重捕获以配合消费者。

此六例不证明实际条件根读序、129边界、DPS溢出或三尾单位首错；晶体/特殊family、完整资格/
兼容/adapter/五Pending、性能/跨平台、战斗/注册及 T201–T205/T110 产品门控保持。
