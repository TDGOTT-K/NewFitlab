# T107 静态入口补充阅读申请

现有阅读包为 62387 / 300000 UTF-8 字节。DogmaGraph.cs 覆盖原始求值、作用域和解释，
Serialization.cs 覆盖通用 JSON；两者没有配装事务、实例变异、持久保存的入口实现。
以下路径仅通过文件名和长度定位，批准前不读正文。来源仍为冻结提交
`d45e7547f6daba2a9d94707ac30d85b2e60b59c8` 的 oracle 导出，不读旧仓库 HEAD。

| 申请路径（相对 oracle/raw/src/src/NEngine.Core/） | 字节 | 调查目的 |
|---|---:|---|
| Fitting/FittingEditor.cs | 5830 | R04 预览、提交、取消和版本冲突 |
| Fitting/FittingCompiler.cs | 18391 | R01/R05/R06 配装编译、硬限制和资源警告 |
| Persistence/FittingStore.cs | 1264 | R14 保存和版本校验 |
| Dogma/EveFitting.cs | 97158 | 配装模型、安装校验、静态编译入口；只读相关成员 |
| Dogma/EveCompiledFit.cs | 3437 | 静态图快照、解释与读取缓存 |
| Dogma/EveImplants.cs | 2928 | R03 脑插和增效剂槽位边界 |
| Dogma/EveMutations.cs | 11915 | R02 实例变异与来源 |
| Dogma/EveFitValidity.cs | 763 | 安装警告与编译有效性区别 |
| Dogma/EveMetricReadouts.cs | 14992 | R07/R15 指标、单位与解释适配 |

新增最多 156678 字节，合计最多 219065 字节。只扩充静态调查，不实现这些入口，
不要求公开 API 变更，不把兼容承诺、校准策略或部署方式当成已定。

独立于批准可继续：已准许两份源码的数值/故障次序分析、需求映射、八场景的验收结构。
