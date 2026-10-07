# 通用精确差分桥梁

共享实现位于 `tests/NEngine.Testing/`，只用于验收，不进入产品/热路径依赖。
机制作者只提供公共投影定义和两个 `IBoundaryAdapter`：冻结 oracle 与新引擎。

## 投影契约

`ProjectionSchema` 明确状态必需字段及集合；`RecordSchema` 明确字段名和类型。
构造 `BoundaryProjection` 时拒绝缺字段、多字段、类型错误、重复身份和漏掉的集合，空集合也必须声明。
这样不能靠“两边都漏写一个字段”得到虚假的相等结果。

`Scalar.Number` 保留 double 原始位，正负零和 NaN payload 区分；整数、文本、布尔用各自类型。
实体集合用 `ByIdentity` 按 ordinal 身份规范化；事件默认 `Sequence`，保留原次序和重复事件。
需要事件多重集时必须先由机制规格证明顺序无意义，再单独评审；目前没有默认宽松模式。

`ExactDifference.Compare` 比较 schema、边界时间、字段、集合大小、身份和数值。
默认只保留前 16 条明细但继续统计差异数；截断不等于相等。
差异包含边界和路径，如 `events[0].identity` 或 `entities[0].value`，数值以 64 位十六进制呈现。

## 有界运行

`DifferentialRun.Compare` 要求非空、严格递增、非负的固定边界表，默认最多 1000 个边界。
遇到第一个差异边界即结束，回执含夹具名、冻结提交、已比较边界数和差异。
适配器必须返回请求的实际边界，不能两边同时忽略时间而过关。
时间预算在每对投影后检查；不能强行中断挂死适配器，所以外层测试进程超时仍是必要约束。
oracleCommit 是回执标签，不是认证；实际参考 DLL 来源由 oracle suite 校验、dotnet suite 指纹绑定。

## 已验证范围

反例测试覆盖双方共同漏字段、多字段、错误类型、重复身份、缺少空集合、schema 不同、
事件换序、记录增加/删除、正负零、NaN payload 和明细截断。
真实冻结 `DogmaEvaluator` 已与编译图→模块→结算→只读投影在四个连续属性边界逐位对照。
尚未构建全 EVE WorldState/事件投影；T106 负责有来源的实际夹具和领域适配，不再写通用比较器。
