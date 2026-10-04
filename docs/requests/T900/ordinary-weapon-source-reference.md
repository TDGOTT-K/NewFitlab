# 常规武器周期与伤害原始来源参考

T143/T146只验有限弹药group/size，尚未消费配对后周期与伤害原始来源资格。
T155是独立参考卡，消费稳定数据/实例及既有捕获辅助，不等T153/T154产物、不写生产。
不新增算术或图资格根，不把bare_weapon_and_charge解释为无弹药武器。

## 已证明的通路

冻结Data/EveWeaponBaseline.cs全文1–81，SHA256
`daa9a74949be7f0088b04dbe24a15f0607d0598169bf87f3250c6292f68e8b83`。
EveFitting313–377在原Items建立module/charge配对后调用它，早于效果应用，不以Online为条件；
866–876另用于最终投影，不能把原始来源值替换成最终图值。Sde263–299说明显式读取/来源。
公开Analyze、异常/序列化和完整返回最短链可自主有界补读，记录SHA/窗口及理由。

group/size通过后，Read先核单位、再核非负；51/unit101换算毫秒后须严格正值，
炮64/unit104、charge114/116/117/118各unit113按原顺序读取。以上是源码事实；
实际完整返回必须由原公开入口捕获，不写第二个旧公式或从新代码生成期望。

八例预探针保留在.worktrees/T155-preflight/artifacts/T155-preflight/round2：
两原Rifter/Caracal成功，六故障均真实T113/T114准入并由公开Analyze及独立Baseline返回。
Rifter484/51=0及Caracal501/51=0为EVE_CYCLE；Rifter51=-1为EVE_VALUE51；
定义51/unit107为EVE_UNIT期待101；Rifter64=-1为EVE_VALUE64；charge178/114=-1为EVE_VALUE114。
完整异常Details/Issues均null。原请求不改，Caracal目标取原第一launcher实际type501。
这只证明固定通路；预探针成功值用默认十进制JSON且缺完整Plan/store来源，禁止直接冻结。

## T155固定捕获范围

仅这八个distinct控制；保原31文件和两原请求，只派生上述唯一记录字段，不追加定义/属性，
不重排Items或原属性。记录实际全部同ID occurrence；若多个必须全部核对，不能只改第一次。
不扩beam/晶体/Vorton/bomb/defender/脚本等族，不改变Online、技能、Hull、资源或规则。

正式Capture调用Wire.Parse→EveFitting.Analyze(useAnalysisCache:false)，另独立调用
EveWeaponBaseline.Analyze原Store/实际首module和charge，不能从Analyze推算Baseline。
保完整未裁Analysis及Baseline所有字段、四字段异常、null和原顺序；所有double用
既有DoubleBitsConverter的十六进制64位原表示，禁止默认十进制作为冻结数值或手算公式。
异常不补造Errors/Warnings/资源/图；若任何准入拒绝，保真error/noPlan并停止该旧入口。

每轮拒绝覆盖，保存原请求字节/原manifest/31文件身份，派生manifest/subset/input/
sourceManifest、精确原新RawLine/记录/字段、完整成功Plan来源及实际SdeStore/ZIP身份。
EffectFixture的ZIP是从原/派生31文件合成的实际输入，不称作官方原archive；核内容与合并顺序。
来源含原模块/charge的type/group/category/default effect、组/尺寸/51/64/四伤害、定义Name/Unit、
SdeValue与实例Value/Origin/Source、完整Data/Plan对象；未读取项不能伪造运行trace。
原31文件逐长度/SHA/Git blob、直接源SHA、raw/loaded Core及数字前后1081Seal必须保持。

先报告正式Capture原路径/真实回执及完整返回，主控单包核来源/原位值/字段后批准机械冻结。
新expected/identity只复制获批原字节，测试只能读取；不移植ignored预探针产物或其程序集。
补有限比较器破坏反例，至少漏字段、null、64位、数组/来源序和异常Message变动都不能误过。
原十二合法完整图/全部根及旧参考回归不裁。预探针失败和原树保持，不合入该detached树。

主控亲读预探针及原最短链，另一次6.1Sol独核原31/派生manifest与唯一字段、原请求、
raw530源/输出、loaded Core/PDB/锁及六个真实Probe成功/失败回执均通过。
仅认可八项正式参考通路，不批准冻结预探针默认十进制/不完整Plan和store来源。

只写新NativeFitting/WeaponSourceReference测试目录、native-weapon-source-reference规格及
requests/T155；可复用已有捕获/来源工具但不修改它们，不提交store/31副本/生成evidence。
环境/验证按WORKFLOW，build180/dotnet600/handoff60自动排队，prepare/probe自主有界，
原锁/audit/SDK保持，失败最多两轮有因修复。此卡不证明新消费者、完整首错/资格或产品可用。
五Pending、兼容/跨平台/性能、T201–T205/T110、战斗/正式注册与产品门控保持。
