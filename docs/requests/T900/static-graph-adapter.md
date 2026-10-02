# T103：冷路径适配入口与固定静态图来源

状态：批准最小 Dogma 导入接口和有界补读；原生图来源核验尚待完成，不替代真实覆盖。

## 接口与允许路径

回应 T103 的 `adapter-and-fixtures.md`。批准在卡内 `src/NEngine.Dogma/Import/` 增加
`NEngine.Dogma.Import.FrozenGraphAdapter.Read(string json) -> AttributeGraph` 的公开静态入口。
它只投影冻结 DogmaGraph JSON 到现有数值编译模型，不改变 Kernel API 或依赖方向，
不引用旧 DLL 作为产品运行依赖，不加入 EVE 作用域解析、运行守卫或完整编辑/解释服务。

这是冷路径外部输入准入。默认缺值、显式值、修改器/操作/惩罚组、公式和界限须忠实保留；
格式、未知字段/操作及无法表示的输入明确拒绝，不删边、补数值或吞错误。
原始 JSON、实例/单位/来源元数据和来源身份由夹具保留；数值投影不声称已交付完整 trace。
本入口不决定用户配装/会话文件的未知字段与历史迁移政策，不切换保存、CLI 或 UI 入口。

## 执行者补读

只读冻结 d45e7547 的以下正文：

- `src/NEngine.Core/Dogma/EveCompiledFit.cs`，3437 字节。
- `src/NEngine.Core/Dogma/EveFittingGraphSnapshot.cs`，2513 字节。
- `src/NEngine.Core/Serialization.cs`，2402 字节。
- `tests/NEngine.Tests/StaticSkillScopeTests.cs`，7664 字节。
- `tests/fixtures/static-skills-3503375-v1/provenance.json`，实际全文 7643 字节。
- `tests/NEngine.Tests/EveFighterFitTests.cs` 中 `Fixture` 方法及必需声明，最多 2000 字节。

前三份来自未改的 oracle 导出。后三项不在当前导出中，只用 git show 固定提交读取，
不能读旧仓库可变 HEAD；记录实际 blob/SHA 和字节。追加最多 25659 字节，
原包 203222 字节，总包最多 228881/300000 字节，不通读数据 JSONL 或其他 helper。
provenance 的实际固定 blob 为 `367437731959510d11d885d46b83db2c1ffea6aa`；
完整来源清单保留派生条件，不能因先前 4096 字节预估不足而省略来源约束。

## 主控来源调查与退出条件

一个只读局部调查按以上精确来源、T103 请求和当前卡处理，预算最多 48000 字节。
核固定测试如何构建 store/原生配装并导出图，以及 provenance 是否支持真实官方数据身份。
该目录的八个固定文件只做文件名/字节/blob/hash 清点，不载入约 1.5MB 内容到模型阅读包。
在来源核验前不把该目录称为真实 SDE 或完整配装覆盖，不启动通用 SDE 导入/机制迁移。

至多六图由固定数据和真实冻结入口生成，必须保留有序根、原始图、数据/图来源哈希及适用范围。
手工机制小图和受控图单列，不替代真实来源；缺少导出前置继续请求最小材料。
此处不接受产品、修改 oracle、解除门控或提高既有卡的写入权限。
