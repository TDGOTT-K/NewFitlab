# 常规弹药与状态、占位、结构拒绝的公开组合参考

范围为原 T142 Rifter/484/178 输入的 12 个派生组合。参考来自冻结 Core 的公开
`Wire.Parse → EveFitting.Analyze`，禁用分析缓存；没有实现或接入 Host 拒绝优先级。
T142 原 Rifter/Caracal、交叉/offline、pair-before-cpu、610 准入拒绝及原期望不变。

## 实际观察

| 控制 | T113 / T114 | 公开 Analyze 实际返回 |
|---|---|---|
| no-charge | 成功 / 成功 | 完整 Analysis，Errors/Warnings 空 |
| offline-legal | 成功 / 成功 | 完整 Analysis，Errors/Warnings 空 |
| same-state-legal | 成功 / 成功 | Analysis，MODULE_OVERHEAT_NOT_APPLICABLE，gun1 |
| same-state-bad | 成功 / 成功 | EVE_CHARGE_INCOMPATIBLE 异常 |
| gyro-before-bad、gyro-after-bad | 成功 / 成功 | 均 EVE_CHARGE_INCOMPATIBLE 异常 |
| occupied-legal | 成功 / 成功 | Analysis，SLOT_OCCUPIED，gun2，/items/1/slotIndex |
| occupied-bad | 成功 / 成功 | EVE_CHARGE_INCOMPATIBLE 异常 |
| two-bad-forward | 成功 / 成功 | EVE_CHARGE_INCOMPATIBLE 异常 |
| two-bad-reverse | 成功 / 成功 | EVE_CHARGE_SIZE 异常 |
| structure-before-bad | 成功 / State 拒绝，无 Plan | 独立公开观察 EVE_ITEM_STATE，Message=gyro1 |
| structure-after-bad | 成功 / State 拒绝，无 Plan | 独立公开观察 EVE_CHARGE_INCOMPATIBLE |

四份 Analysis 的全部字段均保留，不只挑选错误或资源字段；Warnings 都为空。
八份异常完整保留 Code/Message/Details/Issues，Details、Issues、Analysis 都为 null。
旧入口没有返回中间已累加的诊断时，不自行重建诊断或补造部分 Analysis。

## 控制的确切派生

原 Items 顺序是 gun1/gun2/gun3/gyro1；gun1～3 为 484，原弹药 178，high slot 0/1/2；
gyro1 为 520，low slot 0。未特别说明的字段保留原值。

- no-charge 将所有 Items 的 chargeTypeId 置 null；offline-legal 仅 gun1 Online=false。
- same-state 两例从 484 的 typeDogma 移除 3025 引用，只令 gun1 Overheated=true，
  保唯一 default34、显式 604/128；bad 双胞胎另将 gun1 弹药改为 209。
- gyro 两例将 gyro1 Active/Overheated 都置 true，gun1 装 209；before 将 gyro1 移到首位，
  after 保原位置。这里没有独立新增 gyro-only 窗口，合法 gyro 状态参考仍使用原参考。
- occupied 两例令 gun2 slotIndex=0；bad 双胞胎另将 gun1 弹药改为 209。
- two-bad 两例将 178 的显式 128 改为 2，gun1 装 209，gun2/gun3 仍装 178；
  reverse 只交换 gun1/gun2 顺序，身份及 slotIndex 仍各为 0/1，无额外同槽占位。
- structure 两例只改请求：gyro1 Online=false、Active=true，gun1 装 209；before 将
  gyro1 移到首位，after 保原序。31 个文件和 manifest 均与封存原字节完全相同。

最后两例的 T114 错误为 State=4，Path 分别是 /items/0/active 和 /items/3/active，
Detail 为 `Active/overheated requires Online.`，Source=null。仅此两例依合同允许
`InstanceFixture.Store` 从原 31 文件建立独立 SdeStore 后调用公开 Analyze。
`PublicAnalyzeExecuted=true`、`IndependentPublicObservation=true`，PairSources 和
SourceManifestSha256 均为 null；没有伪造 Plan、绕过生产准入或追认 T142 未执行入口。
其余十例沿 EffectFixture，来源投影基于真实 T114 计划。

## 输出与来源合同

完整公开返回中的 double 统一机械序列化为 IEEE64 十六进制位；字段集合、null、数组原序
精确比较，不用容差或期望计算器。PairSources 复用只读 T142 投影，表达原始值与实例来源，
不声称为动态执行轨迹；抛异常后出现的来源清单不表示公开 Analyze 读取过全部这些字段。

控制文件保留全部 31 文件路径/长度/SHA/Git blob、原/派生 manifest 与 subset/input 哈希、
原新请求、完整改前后记录及精确文件/行。成功计划的 SourceManifest 单独保留。
EffectFixture 的十例按既有夹具 Seal 重写 provenance，原 JSONL 除明确记录的两种修改外
逐行不变；结构两例不调用该 Seal，使用原始全部字节。原始请求字节哈希与派生序列化请求
哈希明确分开。raw/loaded Core 相同，六个最短源码 SHA/窗口及原 31 文件独立核查。

复现与资产检查见 `docs/requests/T145/reproduction.md`。探针只写新目录；固定测试不能更新
期望。store、31 文件副本、原轮次输出和验收 evidence 留工作树，不纳入源码提交。

此参考只证明上述固定组合。未覆盖 hull/rig 限制、缺定义、未知 family 及完整安装/资源/
状态错误之间的所有竞争，不能由最短链推广完整 Analyze/Compile 首故障一致性。
Effects、ChargeCompatibility、ActivationApplicability、Installation、Resources 五 Pending，
兼容、战斗纵切、正式注册及完整产品验收门控均不变。
