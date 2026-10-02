# T103：原生静态图的基础来源与专用导出

状态：主控与独立只读代理已核基础来源，批准四图专用导出；不把补集当完整 SDE。
回应执行者问题 126、129、130；不改活跃卡的写入范围或固定断言。

## 调查阅读包

固定来源提交为 `d45e7547f6daba2a9d94707ac30d85b2e60b59c8`。
批准以下补读，冻结导出未包含的材料仅用 git show 固定提交获取：

- `tests/NEngine.Tests/DogmaTests.cs` 的 Fixture 方法及必要声明，最多 5000 字节。
- `src/NEngine.Core/Data/Sde.cs`，21966 字节，来自未修改 oracle 导出。
- `examples/eve/rifter.json` 和 `examples/eve/caracal-heavy.json`，共 1111 字节。
- Fixture 实际使用的 `eve-static-3503375/provenance.json`，最多 12000 字节。
- `carrier-static-3503375/provenance.json`，892 字节。
- `dogma-bounds-3503375/provenance.json`，498 字节，及
  `online-limit-3503375/provenance.json`，897 字节；两者来自 Fixture 的必经属性依赖。

这一阶段主控只读调查最多 44000 字节，独立于上一阶段 48000 字节包。
执行者原批准 228881 字节，加上述最多 42364 字节，总上限 271245/300000 字节。
不得读取相邻测试、可变 HEAD 或其他 helper；实际来源超过上限时报告精确缺口。

## 机器来源核验

仅对这条 helper 链实际引用的五个固定 fixture 目录，机器清点 path、bytes、blob、SHA256。
即 eve-static、carrier-static、static-skills、dogma-bounds、online-limit 的固定 3503375 版本；
后两目录只允许其 attributes.jsonl 与 provenance.json，不扩展其他测试数据。
JSONL 可机器解析和逐文件哈希，不将正文送入模型；逐表核对各 provenance 的 SHA256、
build、archive 和 selection，并检查重复记录 DeepEquals。基础 helper 若有人工数据、
默认替代或未知派生，明确列出，不把它包装为官方完整数据。

## 导出边界

批准固定四图：rifter/caracal-heavy 原文技能和 published 511 技能全 5 级。
原文各有 7 项 level 5 且 omittedSkills=untrained；不能将“默认”理解成无技能。
允许执行者在原 Fixtures 写专用冻结导出器，仅作为测试依赖旧 DLL；不扩通用 SDE 导入。
必须使用冻结入口和真实固定记录，不拼造默认值，不使用测试的 mutate/未知技能变体。
保留有序根、完整 snapshot、原图、图/trace/输入哈希、数据身份及适用范围。
缺来源或 Unsupported 必须保留失败与最小复现，不能删断言、删根或换受控图充数。

不修改旧仓库、Kernel API、产品文件政策或机制行为，不解除迁移/注册门控。

## 来源核验与身份限制

DogmaTests.Fixture 3542 字节没有人工游戏值，补集合并后生成测试 ZIP，再用 SdeCompiler.Import。
基础 provenance 的官方 fixed-build URL、build 3503375 与原 archive SHA 一致；
bounds/online/carrier/skills 为同版固定依赖，未传 mutate，不使用人工未知技能变体。
五目录按 base→bounds→online→carrier→skills 核 26 JSONL；全部 SHA 与 records/ids 对应，
单文件零重复/空行，73 条跨目录重复均 DeepEquals 相同，当前跳过重复未隐藏数据冲突。
独立第二包实际正文 30847 字节；31 数据/来源文件共 6213998 字节，JSONL 正文未送入模型。

这是固定 provenance 声明的官方精确记录子集，不是本次重新下载或验证完整官方 archive。
测试重打包 ZIP 的 sourceLock URL=example.invalid 是导入包装，snapshot Source.ArchiveSha256
必须等于该派生 ZIP SHA；原官方 archive SHA 单列，不能互相改名或写成完整 SDE 覆盖。
每图仍须实际导出及逐根差分，来源通过不证明新适配器已支持全部根。

## 最终专用导出产物评审包

只读固定 T103 提交 00847c21732b8607a88bd06a9e71814fb677d05b 的
NativeFixtureExporter.cs、NativeFixtureSource.cs、export-native.ps1 和 native-graphs.json，
路径均在 tests/NEngine.Integration.Tests/Dogma/Fixtures/；该独立评审包正文最多 35000 字节。
核对冻结 DLL 调用、技能范围、根/图/trace 的完整导出、原档与派生 ZIP 身份、
固定 SDK 专用 csc 的入口/引用/输出隔离。无需再读取旧 helper 或大图 JSON。
主控按既有 31 文件清点机器复核最终 manifest；此包不修改工作树或替代主线全套验收。

当前交付 manifest SHA256 为 a02b4ecad466e3e80e7f40ab7d7e8474c55a508b5be21757fa34a8bf739310a6。
全部 31 路径、6213998 字节的 SHA/blob 与固定 d45 一致；四快照共 3265541 字节，
有序根为 330/6023/503/6195。原示例七项五级和遗漏 untrained 已机器对照固定原文；
各自的 511 项五级请求保留原舰船与装备字段，序列化补齐默认字段不改变原文提供的值。
独立专用导出审查正文 24434 字节；原 DLL 身份仍以主控 current oracle 证据为准。
