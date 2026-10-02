# T103：原生静态图的基础来源与专用导出

状态：第二个有界来源调查已批准；机器导图须先核完基础来源，不把补集当完整 SDE。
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

在主控核清基础来源后批准固定 2～4 图：rifter/caracal-heavy 的默认技能与全 5 级。
允许执行者在原 Fixtures 写专用冻结导出器，仅作为测试依赖旧 DLL；不扩通用 SDE 导入。
必须使用冻结入口和真实固定记录，不拼造默认值，不使用测试的 mutate/未知技能变体。
保留有序根、完整 snapshot、原图、图/trace/输入哈希、数据身份及适用范围。
缺来源或 Unsupported 必须保留失败与最小复现，不能删断言、删根或换受控图充数。

不修改旧仓库、Kernel API、产品文件政策或机制行为，不解除迁移/注册门控。
