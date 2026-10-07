# 属性运行状态、所有权与快照

模块 Initialize 时通过 `ModuleContext.CreateAttributeTable` 注册属性表，
并给有效实体 `Attach(entity, compiled.Program)`。同一表可容纳不同配装程序，也可有未挂属性的空行。
程序在准入时共享；每实体的可变属性状态独立。

拥有者收到 `AttributeTableWriter`，可改基础值、守卫、动态效果；其他模块通过
`ReadAttributes(owner, tableIndex)` 获取独立 `IAttributeView`，不能强转回写句柄。
表序号是模块契约，不得不同实现各自猜。Host 暴露同样的只读视图。

## 结算与生命周期

修改器只标记已触及实体；属性表通过最小堆只结算有待重算的行。
Simulation 在调用受影响模块的 Settle 前、后自动结算其注册表，
因此 Settle 能读取当前模块的新属性，并向其他模块发送后续结算消息。
Handle/Apply 中读取同阶段尚未结算的值仍属错误；跨模块依赖需要显式消息，不会自动推导。

实体销毁清掉所有表行；索引重用不继承旧配装、守卫或动态效果。
`DynamicModifierHandle(Index, Generation)` 的初始有效代次为 1；默认句柄不是有效效果。
移除后重用槽位会增加代次，`IsDynamicAlive` 可用于过滤过期效果计时器。
Set/Remove 的有效句柄是内部契约，由 Debug Invariant 检查，不在 Release 对已准入操作层层重复验证。
句柄仅在其所属实体属性状态内有意义；若存入周期/效果行，须连同实体身份一起保存。

## 保存内容

世界快照自动包含属性表，不要求每个机制自写属性序列化。
`AttributeState.Snapshot` 保留基础值、计算值、fault、dirty、守卫、动态池、空闲栈次序、句柄代次。
计算队列由 dirty 和固定拓扑次序恢复；临时算术 scratch 不属于语义状态。
动态项的现有排序键原样恢复，不能在删除产生间隙后重新编号，避免哈希和后续插入次序失真。
RecomputeCount 随内部快照恢复，但作为诊断量不参与语义哈希。

属性哈希包含程序槽定义、修改器/公式、字符串身份和所有影响未来行为的运行数据；
当前值相同但未来守卫/效果/句柄不同，哈希也应不同。
字符串用长度加 UTF-16 code unit 的规范整数表示；不依赖区域、GetHashCode 或平台内存布局。
这些仍是同编译定义的内部快照，不是可导入的用户文件格式或跨版本保存承诺。

## 可复用样板

`Rules.Sample/AttributeRelayModule.cs` 演示：整数槽输入 → 改属性 → Settle 读结果 → 跨模块消息，
效果句柄也放在注册表中。其少量实体扫描只是契约样板，不作为性能实现模板。
`AttributeBridgeTests` 验证中途分叉、从头重放、异常后旧检查点独立。
`AttributeTableLifecycleTests` 覆盖不同配装、稀疏行、待重算实体销毁后重用和恢复。

所有会影响边界后行为的模块可变状态必须注册；普通私有集合不能成为遗漏的持久状态。
外部持有的派生缓存/临时缓冲不能跨恢复复用；框架没有自动扫描任意对象图来修复模块违规。
