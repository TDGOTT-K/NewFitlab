# T127 来源与直接依赖阅读范围

工作树基线 `c9e8faf4f2d2af838c4d5d7b97100c36aef96242`；冻结来源提交
`d45e7547f6daba2a9d94707ac30d85b2e60b59c8`。初始 packet 60266/220000 字节。
下表包含初始源码及有界补读，重复阅读只列一次；冻结源的范围外只搜索入口/定义/状态分支定位。
读取目的为公开资格、Compact可见性、已有图消费者字段与数值比较、封存及固定SDK命令；不扩新机制。
治理入口另读AGENTS、START、客户沟通规范、COORDINATION、ACCEPTANCE、next-wave、architecture-realignment、
t126-frozen-reference-blocker及LEDGER相关行。machine_read是卡内两请求与原始eve-static-data文件。

| 路径 | 行窗 | 阅读字节 | 完整文件 SHA256 |
|---|---|---:|---|
| `oracle/raw/src/src/NEngine.Core/Dogma/EveFitting.cs` |1–290, 306–327, 440–475, 660–669, 722–738 | 31813 | `e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16` |
| `oracle/raw/src/src/NEngine.Core/Dogma/EveCompiledFit.cs` | 全文 | 3437 | `fb74238c48c53a5aad82392928f95ef3e3f74ca04301b76e3d72bcf68e1ec84b` |
| `oracle/raw/src/src/NEngine.Core/Dogma/DogmaGraph.cs` | 1–160 | 10179 | `4e46675756f66e809feb691443eacdb69d9492d9fa32fc6154fa0c142bed07c9` |
| `oracle/raw/src/src/NEngine.Core/Dogma/EveDogmaAttributes.cs` | 全文 | 774 | `1a6fa798b511d901252d60dc9d7a49a3c14f239540babf1baa5be706568479a0` |
| `oracle/raw/src/src/NEngine.Core/Dogma/EveFittingGraphSnapshot.cs` | 全文 | 2513 | `52203fcb383c3705b351ae4637f86656823f3844b54c5ede933304325815deee` |
| `src/NEngine.Admission/NativeFitting/Graph/EveNativeGraphModels.cs` | 全文 | 1809 | `4d2bab9b258b507fc15f1120fd2eb99b380956a1b966cd1cb296deaefc6fedae` |
| `src/NEngine.Admission/NativeFitting/Graph/EveNativeGraphAdmission.cs` | 1–100 | 5742 | `dead5b35cea82782a1d75b74c35f4c59d35a15cb8ee5b4d9e9cd1783547934bc` |
| `src/NEngine.Admission/NativeFitting/Graph/EveNativeQuery.cs` | 1–145 | 7703 | `d91735df14acaaf41d83cdb0a87cdd9048585b01bc91882ec012c2facb538365` |
| `src/NEngine.Admission/NativeFitting/Effects/Declarative/EveDeclarativeEffectModels.cs` | 全文 | 3563 | `577031e847e3a0102c17d438c7a29ec92cde2e57b09507d39f9bfc1720e74bce` |
| `src/NEngine.Admission/Static/StaticSnapshotAdmission.cs` | 1–110 | 4034 | `253edb3bf546a5a0ead4fc731f99a3ee1090aea65932a0224b429281b1da4337` |
| `src/NEngine.Admission/Static/StaticSnapshotEvaluation.cs` | 1–120 | 5224 | `a2fb8ddab8d8f4dbb01fccfc122b7d3d09f3081a8450807659f958602fa24627` |
| `src/NEngine.Admission/Static/StaticSnapshotTypes.cs` | 1–225 | 6381 | `1f4c18d5acbdebde5e5d408c6e233402ec58593a78faef72c3b393a44e088a9b` |
| `src/NEngine.Admission/EveStaticData/EveStaticDataModels.cs` | 全文 | 7060 | `051f86a293eb17c8c0a44239e5c5ea1cbed37d593f00b04aca80585820aa3bc2` |
| `src/NEngine.Admission/NativeFitting/Instances/EveFitInstancePlan.cs` | 全文 | 3816 | `702404754252f2e1882c0ce751387922c970a54aa30a2b43a629b5789cb2b230` |
| `tests/NEngine.Integration.Tests/NativeFitting/Graph/NativeGraphOracle.cs` | 全文 | 11912 | `7326da34dad0ffb9385f446e36de016a90cc5ed8028a91bef67805bb628ab9e5` |
| `tests/NEngine.Integration.Tests/NativeFitting/Graph/NativeGraphFixture.cs` | 全文 | 2991 | `750fab3f2f187a0950365c689b9b9b420ff56bff4b8f05ce1d7c15c09c939e18` |
| `tests/NEngine.Integration.Tests/NativeFitting/Input/EveFitInstanceAdmissionTests.cs` | 1–100 | 5389 | `6f87cfa1304a2afb5bd2883f424b59dc80fd418d00e59836b3b6cd15f50e1745` |
| `tests/NEngine.Integration.Tests/Static/StaticSnapshotAssertions.cs` | 全文 | 7112 | `e54a106b842f5712ca369ad66f45a4327ee7ebaa9a45956e09f5d08eec1f4782` |
| `tests/NEngine.Integration.Tests/NativeFitting/Input/InstanceFixture.cs` | 全文 | 6330 | `e9a9a01f4ae309d30f02290850b1b07f92317e2bedd43d6c7a0cbcac89769f51` |
| `tests/NEngine.Integration.Tests/EveStaticData/StaticDataFixture.cs` | 全文 | 6685 | `e06e61b5cbfd2058021b83e46aba622dff500db8cdda75e8b136047629e0d962` |
| `tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj` | 全文 | 1365 | `8b6aea3723d700434d2edb06fd9198f813485fd20b567dba7bc7a0af7acf68f1` |
| `tools/build-oracle.ps1` | 全文 | 1800 | `8b2d0fb66004b3dd5d79e5008554460a3349764198cf0dd160f3fe1f3a1a4f2c` |
| `tools/build-patched-oracle.ps1` | 全文 | 1253 | `80108e0835b366fd108c6f0b2b4b8315ae40d97a0905e712631775f34bd67c5e` |
| `tools/oracle-patch.ps1` | 全文 | 2683 | `16303431e979c8dd4d14d7f9cdb6e0a6cf86064f2f33723ff5d7062bbf3a44ff` |
| `docs/requests/T123/ReferenceSeal.ps1` | 全文 | 1837 | `3367a891dc481103069f82de03b27dea9af2002d843fad27dbf1e6928dc0cf04` |
| `ne.ps1` | 全文 | 2426 | `ce4981e4270e6f06fd7cdd36a50e41b785ad75ef852201a8a0180f8ad29c6fca` |

上表窗口合计 145831 字节（包含初始包已计的源码）；与初始包直接相加仍低于220000。

参考预封存用 `ReferenceSeal.ps1 -Mode Seal`，已有seal只用Check。封存raw/patched全部源、
导出、manifest与输出（排除src内bin/obj中间文件），比较路径/长度/SHA256，不覆盖已有封存。
数字前1081文件存于工作树 `.tools/T127-reference-seal.json`，不提交生成证据。

另按主控519核16真实来源与660首次缺口：前者在模块槽位/online阶段生成CPU与PG两边，
后者使用292对OwnerRequiredSkill选中目标伤害属性执行operation6。未实现这些机制。
