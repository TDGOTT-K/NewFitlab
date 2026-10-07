# T103：适配入口、阅读授权与真实图边界

## 已批准入口

主控决定 114 批准在卡内 Import 增加：

```csharp
public static class FrozenGraphAdapter
{
    public static AttributeGraph Read(string json);
}
```

仅为冻结原图 JSON 的冷路径数值投影。默认缺值/实例值、修改器/操作/惩罚组、公式和界限保留；
无法表示的字段或操作明确拒绝。不改 Kernel API，不引用旧 DLL 为产品依赖，
不加入 EVE 作用域、运行守卫、完整 trace/指标、保存或历史迁移政策。
原始 JSON 中的单位、来源、实例关系和数据身份由完整夹具保留。

## 已批准阅读

冻结提交为 `d45e7547f6daba2a9d94707ac30d85b2e60b59c8`；未读取可变旧 HEAD。
原包 203222 字节；补充读取经主控决定 114、118、131、133 批准：

- EveCompiledFit.cs、EveFittingGraphSnapshot.cs、Serialization.cs：8352 字节；
- StaticSkillScopeTests.cs：7664 字节；
- static-skills provenance：7643 字节；
- EveFighterFitTests.Fixture 限定方法：1197 字节；
- DogmaTests.Fixture 限定方法：3542 字节；
- Data/Sde.cs：21966 字节；
- 两个原生示例：1111 字节；
- eve-static/carrier-static provenance：1941/892 字节；
- dogma-bounds/online-limit provenance：498/897 字节。

实际旧正文包合计 258925 字节，低于批准的 271245 字节及任务 300000 字节上限。
两个 Fixture 方法只读对应方法，不读相邻测试或其他 helper。
五个固定数据目录的 JSONL 仅机器解析、哈希及重复核对，不送正文进模型。
SDK 固定 10.0.401；原始 oracle 530 来源文件、未经 DetMath 补丁。

## 已批准真实导出

主控决定 134 核清官方精确记录、完整依赖链及 73 个重复记录后，批准固定四图：
Rifter/Caracal 原示例各 7 项五级且遗漏技能 untrained，以及各自 511 published 技能全五级。
不得将原示例称为无技能；不得使用 mutate 变体或补造数值。
导出只在本卡 Fixtures，旧 DLL 仅为测试/生成依赖。

完整快照与有序根保留，13051 个请求根已经逐位比较成功；范围见 attribute-adapters.md。
这不是完整 SDE 或静态产品验收，不解除运行注册/大规模迁移门控。

## 机器资产与阅读工具

完整四图 JSON 共 3265541 字节，属于机器读取的固定产物，不是新增旧正文阅读。
当前活跃基线 packet 仍把这些 JSON 并入正文而报 too large；该限制已通过 board 问题 136
交主控，并由决定 139 按 `docs/requests/T900/machine-fixture-packets.md` 处理。
执行者保留原始资产/哈希，不压缩、改名、删根或修改工具/任务卡来绕过预算。
主控在新工具基线核对机器夹具与模型正文的分别计量；不以此提高旧正文预算。
