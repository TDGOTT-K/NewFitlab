# T107 静态入口补充阅读申请

现有阅读包为 62387 / 300000 UTF-8 字节。DogmaGraph.cs 覆盖原始求值、作用域和解释，
Serialization.cs 覆盖通用 JSON；两者没有配装事务、实例变异、持久保存的入口实现。
以下九个路径已由主控决定 70 批准，具体边界见主线
`docs/requests/T900/supplemental-reading.md`。来源仍为冻结提交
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

两份初始源码和已批准入口共同用于数值/故障次序、需求映射与八场景结构调查。

## 事务委托与原生 EVE 入口的最小补读

状态：主控决定 88 已批准，主线 `supplemental-reading.md` 已列入上述范围，正文已读。
已读 FittingCompiler 明确只支持 synthetic catalog；FittingEditor.Execute 的状态转换
委托 RevisionKernel。原生 EVE 的编辑、保存和增效剂选择不能由 synthetic 包装器推断。

| 路径（相对 oracle/raw/src/src/NEngine.Core/） | 字节 | 目的 |
|---|---:|---|
| Fitting/RevisionKernel.cs | 4168 | 取消、撤销、重放、版本冲突及故障优先级的实际转换 |
| Fitting/Contracts.cs | 5659 | 事务状态、receipt 与资源差量字段及 schema 默认值 |
| Dogma/EveEditor.cs | 17929 | 原生 EVE 预览/提交和安装、资源策略，与 synthetic 入口区分 |
| Persistence/EveSessionStore.cs | 5185 | 原生会话锁内读取、保存、冲突及迁移入口 |
| Dogma/EveBoosters.cs | 4400 | 增效剂槽位、确定副作用输入和人物来源边界 |

新增最多 37341 字节，累计最多 256406 / 300000 字节。仍仅调查上述静态契约，
不实现产品入口、不改公共 API、不扩大到战斗、文件库或任意其他旧源码。
十六份已读冻结来源均与固定提交的对应 blob 精确一致，身份见 `static-contract.json`。
EveFitting 仅静态片段；未列出的类型模板、缓存、公式投影和文件库 helper 保持未读，
其隔离、AST 完整性和迁移政策不由本次入口调查推定。
