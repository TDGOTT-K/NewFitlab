# 普通换弹与单武器 DPS 的完整公开参考

范围为原 Rifter484/178、Caracal501/209 与七项固定来源控制，共九例。
请求原 UTF-8 字节、技能、状态和 Items 顺序保持。参考生产消费另卡；不消费 T158/T159。

## 原公开规则

冻结提交为 `d45e7547f6daba2a9d94707ac30d85b2e60b59c8`。
Analyze 和 Compile 各用新的禁缓存 EveFitting，分别 Wire.Parse 同一原请求。
每个 pair 内先最终武器值、导弹 flight、crystal/reload，再对 volley/cycle 做 Finite。
普通 reload 先检查 group 与显式 38/161，再读最终 56；56 != 1 不读取后三根。
选中时按 38/unit9、161/unit9、1795/unit101 顺序读取，1795 除 1000，三读完才 Project。
51 沿原 final 读取；来源库存不是运行读取 trace，不以 raw56 代替最终分支。

MagazineCharges 保原 decimal 转换、零精度、binary ratio、decimal.Floor 与 1..100000 顺序。
ColdSustainedDps 保 `damage*count/(count*cycle+reload)` 的原 IEEE 运算顺序，仅终点 Finite。

| Case | 唯一来源控制 | 两公开入口 |
|---|---|---|
| rifter-original | 无 | 完整成功 |
| caracal-original | 无 | 完整成功 |
| caracal-decimal-03-01 | 501.capacity=0.3，209.volume=0.1 | 五 launcher 各 3 发 |
| caracal-capacity-zero | 501.capacity=0 | EVE_RELOAD_VOLUME |
| caracal-capacity-below-charge | 501.capacity=0.02 | EVE_RELOAD_CAPACITY |
| caracal-reload-negative | 501/1795=-1 | RELOAD_PROJECTION |
| caracal-charge-rate-two | 501/56=2 | Reload=null，ONE_CHARGE_PER_ACTIVATION_REQUIRED |
| caracal-no-explicit-capacity | 删除 501.capacity，原缺 38 保持 | Reload=null，EXPLICIT_VOLUME_REQUIRED |
| caracal-capacity-zero-reload-unit | capacity=0，1795.unitID=107 | EVE_UNIT，module.launcher1/1795 |

四拒绝的 Message 分别是 `Explicit finite positive magazine and charge volumes required.`、
`Magazine must contain 1..100000 charges.`、
`Positive activation count and cycle, nonnegative finite damage/reload required.`、
`module.launcher1/1795`；Details 和 Issues 都为 null。

## 独立捕获与完整历史

`docs/requests/T160/Capture.csproj` 只直接引用 Admission 和原 raw Core；
精确链接合同 18 个完整辅助文件，assert3.2.2 与继承 BannedApiAnalyzers4.14.0 的完整锁独立保存。
消费者及反例不进入捕获依赖。固定 SDK10.0.401、本树缓存、原生 locked restore/audit 保持。

capture-plan 显式声明 capture/auxiliary/oracle/input/schema/lock 六组。
捕获进程实际核验前后全部输入与运行身份、loaded 位置、PE CodeView GUID/stamp/age 与 PDB ID。
Program、新捕获源与 18 Link 的 PDB 文档 SHA256 必须匹配实际源；生产及原源另记全部文档证明。
原 raw 导出没有原编译时四个 generated 文档；证明明确记录缺失，不重建或伪造源码。

候选 `round2` 的 manifest SHA256 为
`323b294d3b6724504abd91c3227b9abdb6ba2593888535a5f890c51ca2622543`。
完整历史包含原/派生 31 文件、manifest/Git blob、所有 occurrence/唯一字段 Changes、
关联 provenance 哈希、请求、完整 Data/Plan、定义/实例/技能绑定及来源，实际 Store/ZIP/index
与首次记录合并/重复顺序、80 字段 Analysis、Compile 的 Source/GraphHash/FitHash/Analysis/
ExportGraph/EvaluateBase 六完整投影，以及 Code/Message/Details/Issues 四字段异常。
无 Plan 时保存实际失败并停公开入口，不能补成功。所有 double 用原十六进制 64 位。
admission.json.gz 与 fixture-plan.json.gz 是完整 JSON 的无损 gzip，未裁字段或改变数值。
原始数据文件/RawLine/Raw 保原字节与原数值，Raw 数字另做逐位比较。

56/38/161/1795、51/64/四 damage 的完整定义、原显式/默认/缺失、实际实例来源与最终
Analysis Trace 另保；没有成功 Analysis 时不虚构最终 Trace。types 的容量与 Store 的
typeDogma/default 来源分别标识；原 Source 库存保留，完整 Compile 图保实际 modifier/技能绑定。

候选在重编前封存完整历史 DLL/PDB 与依赖。首失败 round1 的原观察、错误及失败身份原位保留。
正式发布位置为 `ReloadReference/Approved/.bundle`；独立主控按具体 manifest SHA 批准后
工具完整机械复制。隐目录使用 SDK 原排除规则避免历史 .cs 再编译，不改变历史文件名或内容。
消费者核全部原字节/文件集合/批准与历史身份、历史 PE/PDB/18 源 checksum，再真实重跑九例。
完整比较保字段集合、null、64 位、数组/来源顺序；有限破坏反例覆盖这些边界及 Message、
原 Raw 正负零和输入/运行身份错配。消费者不更新期望，也不把当前测试程序集当历史捕获 DLL。
完整 Data/Plan 及 fixture-plan 使用原捕获序列化器逐字节流式比较解压后的全部 JSON，
额外保留对象字段顺序和原数值拼写，避免将大对象展开成重复 JSON 节点。流式比较器与
字段比较器均实际执行破坏反例；来源字段反例只定位含 RawLine 的完整记录来源。

## 资格边界

本参考只证明九项普通换弹公开行为。开发检查点不等于正式组合接受或产品验收。
晶体/特殊 family、额外容量上限/decimal 精度、DPS 溢出、跨 pair 混合首错、战斗/补给、
完整资格/兼容/adapter/五 Pending、性能/跨平台及 T201–T205/T110/注册门控保持。
原十二完整图/全根/资格/预算/129 链/故障/解释断言与旧参考不改。
