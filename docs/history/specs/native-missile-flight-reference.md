# 普通常规导弹 flight 公开参考

本参考仅覆盖原 Caracal 的 type501/charge209，原 UTF-8 请求、技能、Hull、Items 与状态顺序不变。
五项为原成功、charge209 的37/281/9各单独改零，以及37零与定义552/unit1→9的双字段控制。
全部 occurrence 保留原新 RawLine 和完整记录，仅相关 provenance sibling SHA 更新。
552 的声明默认100保持，不增加显式 charge552。不实现生产 flight 消费者。

冻结引擎为原提交 d45e7547f6daba2a9d94707ac30d85b2e60b59c8。每项经 T113/T114 真准入，
新 integration MissileFlightCapture 直接复用 T155 internal 文件、fixture、来源和 ZIP/store 辅助。
两个独立禁缓存 EveFitting 对同一原 UTF-8 分别重新 Wire.Parse 并 Analyze/Compile。
成功保完整80字段 Analysis，以及 Compile 的 Analysis/Source/FitHash/GraphHash/ExportGraph/EvaluateBase。
Compile 与后续投影分别记录状态；投影失败不改变 Compile 成功事实。
拒绝保 Code/Message/Details/Issues 四字段、null 返回及未执行投影，不补图或资源。

## 已限定的源码规则

EveFitting 883–885 先读取最终 charge37/unit11、281/unit101并除1000、9/unit113，再读取552/unit1。
每次 Read 先 Evaluate 后核单位，四项读完才统一核 speed/lifetime/HP 必须为正。
前三个零控制均为 EVE_MISSILE_FLIGHT，Message 为 Positive flight speed, lifetime and HP required.。
双字段控制为 EVE_UNIT，Message 为 charge.launcher1/552；两入口 Details/Issues 均null。
这些固定控制不承诺全部组合的全局首故障。

正常37原4300经原图效果成为6450；不能用 raw 弹速替代最终值。
552来源是 declared_dogma_default，定义原 default100及全部来源保持。
来源库存保存37/281/9/552的 SdeValue、T113显式/默认来源、原实例、完整定义和成功时真实最终 trace。
37全部真实 modifier、来源实例与 skill/effect绑定由公开 Compile.ExportGraph 提取。
固定原链为 skill.3334/280=5，经 effect927 把 ship657 原10变为50，
再 effect1024 的原op6把 charge37 原4300变为6450；完整原trace/modifier/实例/来源逐位保留。
拒绝没有公开最终图或 trace，库存明确保 null，不能充作失败入口的读取轨迹。
NominalPathMeters 是后续 getter 的 Finite(speed*lifetime)，不是885处提前检查，
也不代表含加速度、目标运动或拦截的实战射程。

## 完整来源与只读比较

正式捕获目录保原/派生31份原字节、manifest、bytes/SHA/Git blob、全部 Data/Plan/实例/定义/来源，
以及原请求、全部控制和实际 ZIP/store/index 身份。manifest 原序首记录合并、完整重复核查、
表/ID排序、ZIP平台换行与 Import显式LF均沿 T155 原辅助逐字节核实；ZIP只称测试派生。
新Capture/Probe源码、锁、固定SDK、捕获及Probe程序集/PDB、raw/loaded Core/PDB与直接冻结源码SHA保留。
原 launch preflight 的1081完整集合先逐路径/SHA独核，再首次Seal；之后只 Check，禁止重建或覆盖。

正式五 observed 与 identity 六原文件必须先经主控明确核验批准，再机械复制原字节冻结。
测试不执行冻结脚本、不生成期望；完整字段集合/null/double原64位/Raw数值位/数组及来源序严格比较。
独立破坏反例要求比较器实际抛出断言异常，涵盖漏字段、null、64位、数组序、来源序/字段、Message及Raw±0。
来源只有一项时使用两条不同 Line 的有限控制后交换，不冒充原来源读取 trace。

原参考、十二完整图/全根、资格、预算/129链、故障/解释保持。
不扩大 reload/decimal/DPS、晶体/其他family、战斗/补给；完整资格/兼容/adapter、五Pending、
性能/跨平台、T201–T205/T110、注册与产品门控保持。开发回执与环境预检不是产品验收。
