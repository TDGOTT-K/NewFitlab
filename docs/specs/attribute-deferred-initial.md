# 属性初态的有限按需初始化

Kernel 的 internal `AttributeState.CreateDeferredInitial(program, recorder)` 分配原初态数组、
守卫、pending、dynamic 与 scratch，不执行程序全拓扑求值。recorder 可为空；解释与数值计算
共用同一初始化路径，解释只增加实际事件记录。原 public 构造、ReplayInitial、Settle、Snapshot
与公开 API 保持原行为。

`InitializeInitialSlots(ReadOnlySpan<int> dependencyPostOrderSlots)` 接受编译器/资格游标提供的
可信完整依赖闭包，依赖先于消费者。调用者只传已成功选中的闭包，不传未选独占尾部。
每个新槽直接调用原 Recompute/Evaluate；fault 也算完成物理初始化，后续重复槽或跨根重叠槽
不重算。空闭包零计算。此入口不验证闭包、不编译图、不判定 logical 资格或 128 层资格缓存。
物理 initialized 位不代表某个 logical 根已经成功，也不授予用户段资格。

新态只由初态查询 backend 拥有，不挂入运行属性表、不外泄为运行态。backend 只读取已初始化
的槽，不对它调用运行修改、Settle、Capture/Restore 或 WriteState。其 initialized 信息不进入
旧运行快照或哈希，也不改变旧运行序列化身份。新入口没有 Host/Admission 接线。

`AttributeReplayRecorder.FinishInitialized(state)` 返回 internal `AttributeInitialTrace`：
Events 保持实际初始化动作原序；Slots 只包含已初始化槽，按原物理 slot ID 升序排列，不重编号。
成功值保原 double 位，fault 槽 Value 为 null。未算槽完全缺席，不伪装为零或 Fault.None。
事件数组与槽数组封闭只读；事件必须复制，因为 recorder 在后续根初始化时继续增长。
已经返回的 trace 不受后续初始化或其他 session 影响。它不是原 public 全程序 Replay。

## 来源与有界验证

实现合同来自 `docs/requests/T900/conditional-root-bridge.md`。数值和故障顺序直接复用
AttributeState/Evaluate、Scratch、ScalarArithmetic、ReplayRecorder；原 Program/Builder/
Identity、TableWriter、Snapshot 及 attribute-runtime/attribute-segmented-prefix 是所有权与
边界依据。补读仅原 Kernel 测试项目、任务写域及 Replay/Oracle/Snapshot 相关测试。

DeferredInitial 固定测试对原 eager 状态及原 Replay 逐槽核 fault、64 位值、事件全部字段和
nullable 数值位；冻结 raw DogmaEvaluator 独立核九种修改操作、penalty 分组/符号/平局/neutral、
formula 五操作及故障、bounds 与 clamp 步骤、signed zero assignment、缺失源和非有限故障。
闭包输入由固定夹具显式给出，期望不由新初始化实现推导。另断言空初始化、未选独占故障尾部
零计算/事件、重复/重叠只算一次、无 recorder 同值、交错 session、物理 ID 和 trace 封闭。
原 eager/Replay/Oracle/Snapshot 断言保持；不重建冻结参考，不运行 API 快照生成。

这里只提供同一初态的有限初始化桥梁，不证明完整 lazy fault 隐藏环/超深、普通换弹尾部或
Host 产品通过。完整组合验收与旧 128/129 合同由原相关测试和主控最终套件保持。
