# T130 来源与有界直接依赖

基线70dddc020dabe1542ea8c18dff7ede3c9a8972ae；初始packet 128035/220000字节。
卡内T127参考、T128应用、T115展开、实例及图入口按packet读取。
治理追加以主控539/540及main9b131e6的T130卡/tasks.json、
`docs/requests/T900/online-resource-test-integration.md`为准；执行树治理与原launch身份未改。

直接依赖补读：五个获准Application测试（旧成功控制缺槽/资源数据）；
EffectFixture/EffectOracle（真实准入及独立Store）；Graph的EveNativeGraphModels、
Explanation/EveNativeQueryExplanation和Explain实现（原Query/原边引用）；
AttributeEvaluationReplay、AttributeReplayRecorder、AttributeTypes（解释Source事件实际字段）。
原生及冻结selector仅定位itemID/ItemModifier；没有引入新机制族。

冻结原版来自d45e7547f6daba2a9d94707ac30d85b2e60b59c8的原始导出：
`oracle/raw/src/src/NEngine.Core/Dogma/EveFitting.cs` 333–356、719–738，
SHA256=e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16。
模块原序、单槽marker、Online后置CPU/PG边直接对应这两个行窗；
DogmaDeclarativeModifiers的Operation/Bind仅用于定位测试控制，未修改参考。
原/补丁oracle及T127 ReferenceSeal脚本只用于固定构建和1081资产预封存/数字后核验。

机器材料仍为卡内真实Rifter/Caracal请求及T113原文件；控制通过重新封存与公开T113/T114准入，
不手造Admitted对象、不改冻结输出、不以生产输出生成期望。
