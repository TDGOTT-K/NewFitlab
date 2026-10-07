# 舰体allowlist与普通拒绝的完整公开组合参考

T152消费已接受T147的源声明Hull参考、T145配对组合及T149技能组合捕获模式。
这三份现有参考没有Hull与其它普通拒绝同时出现的完整公开证据；先实跑，不从源码
检查顺序推导生产firstError。与T150冷消费者和T151应用接线无API/写路径依赖。
仅建立独立公开参考，不写Host/生产、不修改adapter或旧期望、不决定完整产品首故障。

## 九个有界候选

各项独立重新解析原Rifter，船/其余技能/装备/弹药保持；载体为无charge的520/gyro1。
前四项仅在原520显式属性后追加1298=26；后五项仅追加1298=0。
不重复T147正负/单位/改名矩阵，不追加1302或新声明adapter，派生数据明确ALTERED CONTROL。

| 候选 | 独立附加输入变化 |
|---|---|
| hull-bad-pair | gyro1移items首项；gun1 chargeTypeId=209 |
| hull-state | gyro1 active=true、overheated=true，online保持 |
| hull-skill | 省略skills中的3318 |
| hull-installation | gun2 slotIndex=0；末尾追加rig1/type31680/slot0/online=false、无charge |
| source-pair-after | 原items序；gun1 chargeTypeId=209 |
| source-pair-before | 上项仅将gyro1移items首项 |
| source-diagnostics | gyro1 active/overheated=true；省略3318；gun2 slot0；追加同一offline rig |
| source-structure-after | 原items序；gun1 online=false、active=true，overheated保持原值 |
| source-structure-before | 上项仅将gyro1移items首项 |

不预设T113/T114成功、Errors次序、来源异常或公开入口成功；每项先保存真实准入/no Plan。
一般准入拒绝不执行旧入口，只有末两明确授权独立公开观察，不能绕过生产准入。

## 可执行通路与来源

正常成功计划沿HullCases.Files/Request、真实files.Compile与EveFitInstanceAdmission.Compile，
再EffectFixture(files,targetRequest)与HullCapture.Observe取得全部Analysis或异常四字段/null。
保完整字段集合、数组位置、Errors/Warnings及原始IEEE64位，不从局部Hull结果生成完整期望。
原T147十八完整Analysis/两独立Compile及T145/T149参考全套回归仍实际执行。
本卡不新增Compile/ExportGraph/Host包装或成功数值承诺。

末两先保存目标准入错误/Plan=null，明确IndependentPublicObservation=true。
在同一派生files上使用T147已证明T114可准入的原合法Rifter请求创建EffectFixture作为StoreCarrier，
仅取其Store，使用新的EveFitting(store,useAnalysisCache:false)对目标原请求执行公开Analyze。
载体不执行Analyze，不将载体Plan当目标Plan/Sources；另保存StoreCarrierInput原字节/hash、
载体准入结果/身份及独立store manifest。不能照搬InstanceFixture.Store的原31文件导入，
它会丢新增1298控制。直接旧叶方法局部复用，不修改公共fixture/capture。

原31文件/manifest/subset/sourceManifest、原请求和唯一候选输入变化、所有重复目标记录的
完整原新行/对象/文件长度/SHA/blob独核；派生provenance与独立store身份分开封存。
成功目标计划保Hull原Attributes/定义Name/unit、船type/group、原skill诊断及280/RequiredSkills、
状态/安装/原pair输入和来源；完整RawLine/Raw/全部文件身份逐引用核，不称执行trace。
结构拒绝时目标Sources保持null，不用载体填充；原异常不补造已累加Errors。
raw Core、实际Probe加载Core、直接源码SHA/window独核，局部来源缓存不省略逐引用核查。

最短直接链为已核EveHullInstallation1–27，EveFitting172–178、313–377、430–455、
722–735、1033–1055，Contracts63–72及Attributes1–12；SHA沿T147/T149 identity。
本卡捕获通路已有接口，普通相关补读自主记录理由/SHA；新机制族/业务歧义再集中报告。

## 冻结、窗口与边界

仅写新NativeFitting/HullHostReference目录、native-hull-host-reference规格及requests/T152。
每轮新目录拒覆盖，首次完整返回/来源报主控；获批后机械冻结完整原字节，不裁字段/次序/null。
必要有限比较器反例核漏字段/null/Errors/Dependencies序及原位64位，必须是真Xunit断言异常。
不提交store/31副本或巨大重复sources-full，原树/失败/Seal及捕获保留。
先真实6.1Sol身份/两缓存/packet/消息往返；缺原资产由主控完整无覆盖复制。
固定SDK/原锁/源/audit、原check/数字前首次1081Seal/数字后Check，Probe及完整180/600/60
须主控明确错峰；轻量读取/实现可与T150/T151并行，最多两轮有因修复，不无限重跑。
后继Hull生产消费待T150真实API与本卡实际完整返回验收，不按草稿提前接线。
五Pending、完整首故障/技能adapter/安装/动作/资源、兼容、战斗、注册、性能及产品门控保持。
