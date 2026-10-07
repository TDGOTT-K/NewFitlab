# T132 有界来源

生产范围为独立 Effects/StateValidation，消费原实例计划与 Data，复用已存在的 Reviewed helper。
初始 packet 为 91532/180000 字节；机器材料保持任务清单原样。

冻结提交 `d45e7547f6daba2a9d94707ac30d85b2e60b59c8` 的实际 raw 导出，SHA256 已实测：

| 文件 | 行窗 | SHA256 |
|---|---|---|
| Data/EveModuleConfiguration.cs | 全文1–50，核心17–32 | 75de7f9e1e773c21f09df1ecdf1c5d63a38620b2ef99956009261b8f15c5790b |
| Dogma/EveStaticJumpPortal.cs | 全文1–38 | 87922d74afffe2a3e2ac53974ced64c0d0ddee0d31514f480fc8401b1db2300b |
| Dogma/EveFitting.cs | 1–100、240–359、720–743 | e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16 |
| Data/Sde.cs | 258–281 | 50e8aa9574c85ddee9c1253af1407d63f71abeda8c80fe3279fcb951b3baccff |

本地基线 `d1fc8e8aca27cfa2821680ebda0050706bbc7d88` 补读：
InstanceBuilder 的实例/声明原序生成；ApplicationFixture 与 EffectFixture 的真实准入及独立 SDE Store；
ApplicationStateTests 与 JumpPortalApplicationTests 的已核控制布局；固定 ne/oracle/patch 工具及项目引用。
这些是当前状态机制与验证入口的直接依赖，不复制或修改共享实现、原参考样本或冻结源码。

独立状态控制从 `EffectFixture.Control(9000, [])` 初始化，再显式声明 effect16 与各 shape，
不依赖普通应用夹具自动补资源元数据。补读主线 `ac5cb8d2d91fcc207071111161870c89f83f9471`
的 `ApplicationFixture.cs` 1–30：Files 自动添加 effect12/16 定义及四个资源属性默认值，
不自动添加模块 effect16 引用。JumpPortal 控制没有重复添加这些定义或属性；其显式效果引用、
精确签名正反例及未迁移舰效果覆盖口径保留。

当前主控合同 `state-fixture-mainline-integration.md` 与提交 `bc0250c` 的直接依赖已核全文：

| 文件（NativeFitting 下） | 行窗 | Git blob 内容 SHA256 |
|---|---|---|
| Application/ApplicationFixture.cs | 1–113 | 36a863320e204e2954c8849c9ea9b56d3fedf069ef78acf747f8c943a4bda469 |
| Effects/Declarative/EffectFixture.cs | 1–132 | f5ccfaf3493f11829a6e01a4638f6d09a13a3a35577fb7d8cf781c3a36823db2 |

Files 调用 SetEffects；后者会为 category7 模块补非default槽marker12，不能用于独立状态形状。
StateControlTests 的本地 SetExactEffects 直接保传入 effects/isDefault 原序，不增加marker；
两次调用与主控 `bc0250c` 产物精确一致。EffectFixture.Control 原有 type10/type20 记录保证写入目标存在。
原主线19项 MissingReference/dogmaEffects/12 失败由主控保留；本树不修改共享夹具或冻结期望。

控制用例中的未知舰效果只表达完整覆盖未迁移；不裁冻结图、改期望或用测试自写规则冒充 oracle。
状态诊断列表没有全图成功含义。主应用接入仍属于 T129。
