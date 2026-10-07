# 声明状态诊断与普通闭环接法

范围：模块请求Active/Overheated的已核声明适用性；不实现完整动作、安装、资源或弹药资格。
冻结d45e7547的EveModuleConfiguration.cs全文1–50（核心17–32）SHA256
75de7f9e1e773c21f09df1ecdf1c5d63a38620b2ef99956009261b8f15c5790b；
EveFitting.cs333–356/253–257 SHA256 e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16；
EveStaticJumpPortal.cs全文1–38 SHA256 87922d74afffe2a3e2ac53974ced64c0d0ddee0d31514f480fc8401b1db2300b。
主控已亲读raw源码、现有实例/应用及T127真实拒绝，并核SHA；不依赖旧聊天。

## 冻结规则

activation为排除16后的category1/2效果；defaults为全部IsDefault效果。Active优先级：
1. 有activation且defaults多于1：Unknown/AMBIGUOUS_DEFAULT_EFFECT。
2. 恰一default且不是16、category1/2：RequiresFitValidation。
3. 有activation且精确ReviewedEffect jump portal成立：RequiresFitValidation。
4. 有activation：Unknown/ACTIVATION_EFFECT_WITHOUT_UNIQUE_DEFAULT。
5. 存在0/1/2/4/5以外类别：Unknown/UNINTERPRETED_EFFECT_CATEGORY。
6. 其余：NotApplicable/NO_DECLARED_ACTIVATION_EFFECT。

多个被动default且无activation不产生歧义。过热独立：有category5为RequiresFitValidation，
否则NotApplicable；不额外要求Active。Online结构资格已经由实例准入保证，不重复准入。
复用EveOrdinaryJumpPortal.Reviewed，不复制签名规则、不推广非default例外。

仅请求Active或Overheated的模块做检查，按实例中的模块原序。
Active NotApplicable/Unknown分别产生MODULE_ACTIVE_NOT_APPLICABLE/MODULE_ACTIVE_STATE_UNRESOLVED，
随后Overheated NotApplicable产生MODULE_OVERHEAT_NOT_APPLICABLE。三者消息逐字来自EveFitting，
Details=null，InstanceId保输入id（移除准确的module.前缀），另保原模块对象及来源/原序定位。
缺typeDogma不是空效果：Sde.cs270–274真实抛SDE_RECORD_MISSING；其SHA256为
50e8aa9574c85ddee9c1253af1407d63f71abeda8c80fe3279fcb951b3baccff。
新准入应明确返回同代码的数据缺失诊断，不伪造NotApplicable或默认成功；未请求状态则不做discovery。

## 独立产物与集成

T132只写StateValidation目录、独立测试/规格；提供EveOrdinaryStateValidation.Validate(instances)，
消费instances.Data，返回不可变原序诊断列表，不构图、不展开、不求值、不改共享应用/model。
诊断用类型/枚举表达类别，保Code/Message/InstanceId/Details及原实例/来源；无新Host服务族。
当前普通应用已由T129接入该检查，独立产物与最终主路径仍分别验收，不能提升完整动作资格。

T129消费T132与T131当前产物，获得精确Application/EveOrdinaryEffectApplication.cs和
Application/EveOrdinaryEffectModels.cs权限：既有结果增加StateDiagnostics原列表，
EveOrdinaryEffectFailure追加State并保持旧值；保旧internal构造调用行为。
数据绑定拒绝优先，之后验证一次。仍收集完整effect coverage/semantic，状态拒绝优先于effect错误；
任一状态诊断即不发布Plan，原Error指向首诊断，不伪造CoverageIndex。Host沿既有ApplicationRejected，
保同一应用结果及全部诊断，不重准入、不建另一错误服务。五Pending保持。
精确允许ApplicationStateTests.cs/JumpPortalApplicationTests.cs适配最终接入：保原coverage分类、
声明/签名正反例及全部边断言。合法状态仍成功；真实未决/不适用状态应核完整诊断、无Plan，
不能保旧“机制分派成功即完整应用成功”断言，也不能删除或跳过这些控制。
T130返回产物的OnlineResourceEdgeTests.cs原Rifter批量状态例曾明确计算成功、资格未决，
T129接入后改核原版两诊断、无Plan/图/求值；其Caracal旧负例已由T131新增技能能力覆盖。
OnlineResourceControls.cs的Active/Hot资源开关控制补真实合法状态metadata，并保仅Online决定
资源边的原断言。这两资源测试文件精确列入T129，其他冻结图、观察根及数值断言不变。

T132并行于T130，无共享写路径。T131仍消费T130；T129最终验收修改后的当前应用，不硬刷新
已演进T131旧blob。旧提交/接受/失败证据保留；不会从这项诊断推断全部配装资格。

## 验收

T127两真实gyro1拒绝按Code/消息/id/Details/次序精确比较；十二合法变体应无状态诊断。
控制先真实准入，含仅16、多个被动default、多default加activation、非default activation、
未知类别、精确jump portal正反例、仅过热不Active、模块重排/多拒绝、缺typeDogma及输入错误优先。
状态发现期望直接调用冻结公开Describe；实际拒绝期望调用Analyze，不用自写规则当oracle。
不修改FrozenFitReference或冻结样本，不让能力未迁移的控制伪装全图成功。
T132运行build/dotnet/handoff，重测试错峰；T129验证拒绝无图/求值及成功全图/全部根逐64位。
