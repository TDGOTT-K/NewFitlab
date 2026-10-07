# 分段资格根与用户前缀

`DogmaProgramCompiler.CompileSegmentedPrefix(graph, qualificationRoots, userRoots)` 接受同一静态图、
资格根原序列表和用户根原序列表，返回 `GraphSegmentedPrefixCompileResult`。
它只编译，不判定业务资格，不发布用户查询结果。

全图结构只验证一次。两段分别使用原 `RootClosure.TryRoot` 的成功缓存、128 层深度检查和
失败根回滚；资格段不能预热用户段，即使用户根已经存在于最终程序中也不能视为用户接受成功。
遍历结束后合并成功键集合，沿原稳定排序及 Build 路径只构造一个程序。
原 Compile、CompilePrefix 和构造签名保留，原 RootClosure 算法不变。

## 返回值

- `Value` 的 RootCount、RootSlot、RootKey、FirstFaultedRoot 只描述成功用户前缀。
- `QualificationRootSlots` 为封闭只读列表，按成功资格根原序映射到同一程序的槽。
  重复资格根以及两段重叠根共用槽；输出不持有调用方的可变根列表。
- `StoppedSegment` 为 None、Qualification 或 User；`StoppedRootIndex` 为该段原索引。
  全部成功为 None/-1，Error=None、Location 为空。
- 结构错误返回 Value=null、None/-1；无效根返回 Value=null、RootReference 及其段和原索引，
  两类无程序结果的资格槽列表为空。
- 资格 unsupported 保留资格成功前缀、零用户根程序，完全不访问用户段。
  用户 unsupported 保留资格闭包和用户成功前缀。Error/Location 保留原能力错误及位置。

## 数值消费与边界

调用者从同一个 AttributeState，或同一次初始 Replay 的槽结果读取两段。
资格数值故障与编译 unsupported 分开可见；调用者须按资格原序检查已接受资格槽的 fault，
较早资格 fault 优先于后续 unsupported，资格失败不得发布用户成功结果。
资格 fault 不加入用户 FirstFaultedRoot；用户索引没有内部资格偏移。
资格与用户共用槽意味着同一状态每槽只计算一次；一次 Replay 每槽只有一对 SlotStart/SlotEnd。

这里没有 Host/Admission 消费者、安装/资源资格业务规则、用户 1–256 预算或重复拒绝政策。
原同根内早期算术 fault 隐藏后续环/超深的完整惰性缺口仍存在，不宣称完整资格等价。

## 固定验证与来源

Dogma/Segmented 独立测试覆盖空资格的旧前缀分支、状态序列化指纹和解释事件相等，129 节点
赋值链两段各自冷/暖及重排、重复/重叠根共槽、失败回滚、结构/无效根、数值故障与 unsupported、
单次全图读取、DTO 所有权和稳定映射。逐槽比较已有单段结果的 64 位及 fault，成功根沿每段
独立冻结公开 DogmaEvaluator 校验；状态计算计数和 Replay 事件对证明没有重复槽运算。
原 Prefix、Compiler、真实图及来源断言保持。

合同来源为 T900/segmented-prefix-contract、qualified-root-cache-boundary、attribute-compiler。
冻结 d45e7547 的 DogmaGraph.cs 101–167 先查成功缓存再检查 128 守卫，SHA256 为
`4e46675756f66e809feb691443eacdb69d9492d9fa32fc6154fa0c142bed07c9`。
实现复用 GraphValidation、RootClosure 和原 Build；测试复用 GraphFixture、初始 Replay API 与
已验单段编译，不引入第二套参考算术。
