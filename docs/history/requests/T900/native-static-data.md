# T900：固定原生数据准入与资产落地

状态：主控在已授权的静态贯通范围内审定数据准入小卡；不改变产品政策或战斗门控。
本请求与 T112 路径独立。数据加载不是配装构图、规则支持或产品验收。

## 有界调查与路径

沿 native-static-builder 请求的已核来源，补充读取当前 NativeFixtureSource/Exporter、
native-graphs.json、冻结 Data/Sde.cs 与 EveSourceTemplates.cs。
为精确保留可选属性定义政策，追加冻结 EveDogmaAttributes.cs（774 字节）。
只为准确冻结任务输入，允许读 scripts/workboard/model.py、store.py、dispatch.py
的文件/目录展开及 launch 定义快照相关函数；正文总量不超过 100000 字节。
大数据只机器解析字段、引用、重复及哈希；不把 JSONL 正文加载进会话。

允许新增 src/NEngine.Admission/EveStaticData/ 冷数据入口、
tests/NEngine.Integration.Tests/EveStaticData/ 测试、tests/fixtures/eve-static-data/ 原字节资产、
docs/specs/eve-static-data.md 与 docs/requests/T113/ 专属取源/问题材料。
仅此目录批准新增数据 DTO、来源/文件身份、准入结果与不可由外部构造的已准入数据 API。
具体参数/输出在 T113 定卡前写回；不改 Kernel API、依赖方向、套件或现有测试。
允许根 .gitattributes 仅新增本卡 fixture 前缀的 -text 规则，确保原字节跨 checkout 保持；
不改变现有文件规则，不在 machine_read 目录新增非 JSON/JSONL/BIN 文件。

## 批准的冷接口

`EveStaticDataAdmission.Compile(manifestJson, files, expectedBinding)` 返回具名拒绝位置或
不可外部构造的 `AdmittedEveStaticData`。输入文件 DTO 为原来源 path 和只读字节视图，
准入时解析/取得所有权；返回元数据、列表、JSON 记录不能泄漏可变内部容器。
expectedBinding 绑定格式版本、SourceCommit、BuildNumber、OfficialArchiveSha256 与实际 manifest SHA-256。
manifest 使用 `eve-static-data-subset-v1`，包含按冻结回执原序列出的 31 条 file 身份；
来源/文件清单由既有 native-graphs 的固定 SHA 取出，不重编码原文件。
实际 subset 身份是 UTF-8 的逐文件 `path + NUL + bytes(十进制) + NUL + sha256 + LF`
按 path ordinal 排序后 SHA-256；此身份不同于旧派生 zip/索引身份，不猜测相等。

七核心表提供稳定的类型/group/category、属性定义与 type 属性/effect、effect modifier 元数据视图，
十二表均保留 `_key`、不可变原记录与每个实际 source path/line/hash/blob。
已准入数据可按表/ID 查询及枚举稳定序列；没有声明默认与显式 0/-0 分开。
所有 effect 保持未完成规则验收状态。未知但合法的原元数据保留，不预认定游戏机制可用。

31 文件在 T113 工作树中作为该卡新产物生成，主线不提前创建 MB 级资产。
board launch 只冻结 task_spec/suite_specs；packet 对缺失 machine_read 目录报告缺失，
认领不会给目标任务建立 input_stamp。提交/接受则必须有完整输出，不能用缺失包通过验收。

## 来源和边界

取源只限 native-graphs.json 中 31 条路径，固定提交
`d45e7547f6daba2a9d94707ac30d85b2e60b59c8`；原字节逐个核 bytes/git blob/SHA-256。
一次性测试取源工具可读已指定旧仓库的固定 Git objects，不能读取其活动工作树、联网换数据或改旧仓库。
执行产物必须独立落地，生产数据加载不依赖旧 Git、SdeCompiler、EveFitting 或旧 DLL。
官方声明 Source 与精确子集/合并身份分别记录，不能称完整 archive 已重新验证。

数据准入保留实际原记录和未支持 effect 元数据。EffectStopper、target/targetID、operation 9
等不能导致未使用它们的整个数据集被拒，也不能被记成已经支持的游戏机制。
冲突、来源篡改、重复身份、所需引用和数值位由真实数据调查确定规则，不猜测缺省语义。

## 已审定的准入细节

所有 `_key`/引用ID按非负 Int32，不凭现有样本附加正数或名称唯一性限制。
types 的 name、group/category 名称为本地化对象；types.en/zh、mass等可选字段保留存在性。
typeDogma的属性/effect数组、effect的modifierInfo缺失为空，但显式null或错误种类拒绝。
属性定义stackable为必需bool；UnitId/defaultValue/minAttributeID/maxAttributeID可选，
默认数值与min/max属性ID分开。typeDogma数组内部重复ID拒绝，不按值相等合并。
modifiers的func/domain为原字符串，operation为可选有符号Int32；EffectStopper缺三个数值/ID字段合法。
所需核心引用全闭合；variationParentTypeID有19个子集外目标、装饰性外部ID不新增整体拒绝。
额外五表只保留原记录/来源及能在本包确认的顶层引用，不宣称已审查未读领域helper。

固定重复73次中3次原文本不同；旧JsonNode.DeepEquals均相等，全部实际double位相同。
合并按manifest的原序和文件原行序选择首记录，files DTO传入顺序不改变这个选择。
JsonNode.DeepEquals认为+0/-0相等；接受该语义，保存每个来源的原位，首条投影不能重编码数字。
对外枚举按表/ID稳定排序；subset SHA使用path排序，不能拿这个排序重排合并来源。

## 评审与验证

数据/来源边界采用独立只读核验，具体职责和字段写入任务卡及规格。
T113 必须实际运行 build、dotnet、handoff；零警告/失败/跳过，不改差分容差。
主控串行评审、集成及当前证据接受；T112 不 rebase/pull、不更改其冻结定义。
