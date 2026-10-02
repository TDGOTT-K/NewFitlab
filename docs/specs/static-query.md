# 静态图冷查询

`StaticSnapshotAdmission.Compile` 是真实 `eve-fitting-graph-snapshot-v1` 的冷路径准入入口。
它接收快照 JSON、调用方期望的 `StaticSnapshotBinding` 和一组 1～256 个唯一有序
`StaticAttributeQuery`。准入会严格核对版本、Source 四字段、FitHash 和 GraphHash，并用 Wire
规范的属性排序与原始数组顺序重算图哈希。输入文档 UTF-8 的 SHA-256 单独保存在
`StaticSnapshotMetadata.DocumentSha256`；它不替代 GraphHash，也不声称证明完整官方数据档。

准入取得 JSON 和元数据的所有权，再交给现有 `FrozenGraphAdapter`、`DogmaProgramCompiler` 和
`AttributeState`。已准入对象不持有调用方的可变数组或字典。`StaticSnapshotMetadata` 保留
Definition 名称/UnitId、实例的 type/group/category/owner/ship/location/other、Online、Overheated、
RequiredSkills、显式值 Origin，以及 modifier 的 EffectId、PenaltyGroup 和公式树。`BaseTracesHash`
和原 `EvaluationKeys` 只作为绑定身份与基线顺序保存；生产求值不读取旧 trace，也不把 trace 数量
当作请求完整性。

`Evaluate()` 返回与原请求索引一一对应的 `StaticQueryEvaluation`。每行有状态、值位、单位、
Origin、实例 OtherId 和 modifier 来源；可用的 0 与 -0 都是成功值。UnknownItem、UnknownAttribute、
DefaultNotAllowed、MissingValue、ArithmeticFault、UnsupportedCycle、UnsupportedQueryDepth 和
NotEvaluated 分开表达。声明默认值只有在请求显式 `AllowDeclaredDefault` 时才允许，基线根、显式
属性和被修改属性保留读值资格。首个数值故障后的合法根标记为 NotEvaluated，之前成功的根和
原请求索引保留；Unsupported 能力边界不伪造成旧引擎数值故障。

`CreateState()` 可取得该准入对象自己的 `StaticAttributeState`。通过 `TrySetBase` 修改实例的
准入值并重新 `Evaluate(state)` 会使用同一个新 `AttributeState` 结算；这只支持冷查询验证，
不构成安装编辑、保存、Host 发布或运行时步骤接口。

四份固定 native snapshot 的 13051 个 `EvaluationKeys` 在集成测试中按最多 256 根分批查询，
与冻结 `EvaluateBase` 逐位比较，同时核对单位、Origin、实例/OtherId 和 modifier 元数据。该
证据只覆盖四份固定图的静态子集，不扩大为完整 R01/R07/R09/R15、完整 SDE、旧格式迁移、trace
解释或 EVE 战斗能力。
