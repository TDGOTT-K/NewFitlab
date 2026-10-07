# 非有限值参考码的最小复现

公开封存控制数据令 ship/37 与 module.a/114 均为 double.MaxValue。
明确选择 `(module.a,9000)`，modifier 为 shipID/ItemModifier、114→37、operation 2。
根按 ship/114、missing/37、ship/37、ship/596、module.a/182 顺序查询。
新服务在原索引 2 返回 ArithmeticFault/NonFinite；成功前缀为索引 0，合法后缀未求值。
独立冻结 Operation→Resolve→Bind 图的 DogmaEvaluator 对同根抛出 `NON_FINITE`。
冻结已读源码 DogmaGraph.cs 第 144～149 行执行 operation 2 的加法后调用
`AttributeEvaluator.Finite(value)`；异常发生于这次对非有限结果的检查，
而非第 116 行对基值的检查。两原基值的原位模式均为 `7fefffffffffffff`。

现有只读 NativeGraphOracle.Compare 的 NonFinite 映射为 `ATTRIBUTE_NONFINITE`，
因此最初服务测试在该 helper 第 132 行失败。原失败回执
`evidence/dotnet-c31c8a833e52/result.json`、日志和 TRX 保留，730/729/1/0。
本卡不修改现有 helper 或数值实现。本人 ServiceAssertions 使用独立 Assemble，
逐字段比较完整图、全部身份与 semantic，再直接比较服务的原64位值与冻结实际异常码。
NonFinite 严格对应 `NON_FINITE`；没有吞异常、放宽容差、删除该用例或改变故障索引。

独立断言方案由主控消息 307 批准。第二轮固定 build 在进入构建前被
ServiceAssertions.cs 第 263 行超过 120 字符拒绝；回执为
`evidence/build-e996b8316c8b/result.json`，1.548 秒、退出 1、inputs_unchanged。
该行含两个原本严格的字段断言；只需分行，不需更改断言、数据或 API。
主控消息 311 仅批准两断言机械分行；单独 check_source 退出 0 后，准一次
原固定 build→dotnet→handoff 串行复验。门控或后续再失败即保留并返回，
不继续修复循环；原失败、两轮事实、数值边界和门槛均不改变。
