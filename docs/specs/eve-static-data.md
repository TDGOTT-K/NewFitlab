# 固定 EVE 静态数据准入

`EveStaticDataAdmission.Compile(manifestJson, files, expectedBinding)` 是独立冷入口。
生产 Admission 不调用旧引擎、旧 DLL、Git 或旧工作树；它不生成配装图或游戏结果。
外部输入在这里取得所有权、验证结构和引用。成功对象 `AdmittedEveStaticData` 无公开构造器。
拒绝返回枚举类别以及 path、原 line、field、ID；记录冲突另带首来源，不能最后值覆盖。

## 数据与身份

31 个文件来自固定提交 `d45e7547f6daba2a9d94707ac30d85b2e60b59c8` 的指定 Git objects。
一次性取源工具是 `docs/requests/T113/export_static_data.py`；只读 native-graphs 清单内的路径，
核对原 bytes、SHA-256、git blob，并将原字节写到 `tests/fixtures/eve-static-data/files/<source path>`。
原清单 SHA-256 是 `a02b4ecad466e3e80e7f40ab7d7e8474c55a508b5be21757fa34a8bf739310a6`。
`-text` fixture 规则保持原字节；没有重编码、重建 zip 或改旧仓库。

新 manifest 格式是 `eve-static-data-subset-v1`，files 保持原清单顺序。
其 SHA-256 是 `7dadca45d331a82fec6390dd93c9bdaed9fe55c72892129bf988de8a35ec9646`。
独立 subset SHA-256 是 `7824246951439458dc655c4b53473059c8493c3c90fa0c02d40dcfe77c86c68a`。
算法：按 source path ordinal 排序，将每条 UTF-8
`path + NUL + bytes(十进制) + NUL + sha256 + LF` 拼接后 SHA-256。
这个身份与旧派生 zip/index hash 分开；排序不参与重复记录合并。

expectedBinding 必须匹配格式、固定提交、build 3503375、官方声明 archive SHA 和实际 manifest SHA。
官方声明 SHA 是 `ae0c9a8f2b695f3d425fa32db3f6087e6c8e7094e016d9c7f78b147a30a182d2`；
只验证本包来源声明一致，没有重新下载或验证完整官方 archive。
manifest 必须列出完整且唯一的固定 31 路径；DTO 文件顺序任意，但路径集合必须完全一致。
每个原文件核 bytes/SHA-256/git blob，subset hash 独立重算。
五份 provenance 核 build/archive、每张表的原文件 SHA/记录数，独立属性文件再核 ids/table。
原 bytes 共 6213998，26 份 JSONL 共 6202127；这些清点是固定数据测试断言。

## 记录、字段与引用

JSON 为严格对象，所有层级字段唯一，所有数值可转有限 binary64，`_key`/引用为非负 Int32。
空白行不成为记录，行号仍计数，CR/LF/CRLF 均保留原位置语义。
每个来源保存文件身份、原行号、原行文本和不可变 JsonElement；未知合法字段完整保留。
同表同 ID 仅在冻结 `JsonNode.DeepEquals` 相等时合并；对象字段顺序不影响相等，数组顺序影响相等。
相等的 +0/-0 保留各自原位，投影取 manifest 原序、文件原行序的首条。
每个实际来源独立检查字段种类与引用，不因相等合并漏掉非法 ID/schema。
对外按表枚举顺序及 ID 排序，来源顺序保持合并顺序。

| 表 | 唯一记录 | 已结构化字段与准入边界 |
|---|---:|---|
| types | 1117 | 本地化 name、group、published；可选 mass/volume/capacity；group 必须存在 |
| typeDogma | 1045 | 显式属性 binary64、effect/isDefault；类型与所有引用必须存在；重复赋值 ID 拒绝 |
| dogmaAttributes | 1126 | name、可选 unit/default、必需 stackable；可选 min/max 是属性 ID，各引用必须存在 |
| dogmaEffects | 1048 | name/category、五类属性引用、原 modifier 及声明引用；规则状态始终 Unverified |
| dogmaUnits | 37 | ID/name 与完整原记录 |
| groups | 160 | 本地化 name/category/published；category 必须存在 |
| categories | 11 | 本地化 name/published |
| typeBonus | 30 | 原记录/来源及顶层 type ID 引用；领域未验收 |
| metaGroups | 13 | 原记录/来源；领域未验收 |
| fighterAbilities | 18 | 原记录/来源；领域未验收 |
| fighterAbilitiesByType | 11 | 原记录/来源及顶层 type ID 引用；领域未验收 |
| dynamicItemAttributes | 40 | 原记录/来源及顶层 type ID 引用；变异机制未验收 |

总计 4656 唯一记录、73 次相同重复；3 次原文本不同，实际数值位相同。
核心表状态 ReferencesAdmitted 只证明这里声明的引用，额外五表状态 RawOnly。
属性 min/max 不是伪造数值界限；unit 0 有明确身份，不与缺失 unit 混同。
typeDogma 缺失不等于 type 缺失。属性/effect 数组、modifierInfo 缺失为空，显式 null/错误种类拒绝。
不要求数据没有声明的可选字段；variationParentTypeID 等子集外装饰性关系不增加整体拒绝。
modifier func/domain 原样保留，operation 为可选有符号 Int32。
modified/modifying attribute、skill type、group、effect 的已声明引用必须存在。
EffectStopper 缺 operation/modified/modifying ID 合法，target/targetID/operation 9 完整保留。
这些元数据存在不表示对应 effect 已实现。

`Attribute(typeId, attributeId, allowDeclaredDefault)` 先取显式值，再按授权取声明默认。
缺默认与显式 0/-0 分开；默认未授权时返回 ValueMissing。
未知类型、未知属性定义与缺值分别返回枚举状态，不补零。
值连同单位、Explicit/DeclaredDefault 来源及相应记录返回。
输入 byte 容器可在 Compile 后改变；成功对象的记录、JSON、元数据和所有列表保持独立只读。

## 验证边界

固定资产测试逐文件与原 native-graphs 清单对照，并逐记录/来源/位置/原 JSON/数值位对照原文件。
七张表的每条结构化字段、全部 typeDogma value/defaultValue 位、min/max ID、modifier 元数据分别断言。
`minimal-control.json` 是合成控制数据；测试用相同 31 路径布局生成独立身份，不充当官方数据。
控制断言覆盖身份/来源篡改、文件集合/原字节、重复语义/冲突、字段/赋值重复、必需引用、
JSON/schema/非有限数值、缺默认与 ±0、缺可选数组、未知 effect 元数据、稳定顺序及所有权。
raw/patched oracle 在固定 build 前预先封存，build 完成后串行 dotnet/handoff。
固定套件仍为 build、dotnet、handoff，零警告/失败/跳过，证据留工作树；主控独立集成复验。
本准入不宣称八个静态产品场景、配装构图、完整 SDE、战斗或跨平台已验收。
