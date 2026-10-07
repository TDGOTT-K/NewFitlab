# 普通结果容器保留真实构造签名

T129固定完整dotnet发现真实既有兼容缺陷：原internal三参构造被可选四参替代，
ExplanationOutputAssertions.Check以Activator绑定旧三参，实际MissingMethodException。
源码调用可编译不代表旧反射调用兼容；既有ordinary-host-result-contract要求原构造行为保持。
主控已亲读两个Host容器、应用模型与原反射断言，不改测试迎合新实现。

## 最小修复

仅允许原三份已授权共享文件：EveNativeStaticService.cs、EveNativeStaticExplanation.cs和
EveOrdinaryEffectModels.cs。两个Host结果类增加与原版完全相同的internal三参构造，
委托新四参构造传application=null；新四参构造去掉可选默认值，成员初始化保持原样。
EveOrdinaryEffectResult保原internal四参签名，委托新五参传stateDiagnostics=null；
新五参去掉可选默认值，保持原空列表语义与所有应用结果/诊断原引用。
不修改其他生产逻辑、enum旧值、公共入口、来源、数字/解释或任何断言/API快照。

## 有界处理

原T129两轮执行者自主修复已用完。此项由主控审定最小兼容修复，允许一次精确同步和验证，
不是新增自主修复循环；若再有其他失败，保失败并返回具体阻断，主控单独处理。
这是施工修复次数的显式工程例外，固定build/dotnet/handoff、300秒、断言和逐位标准均不变。
当前旧完整套件必须实际退出并生成原失败回执后才改源码，不能使失败输入指纹被新修复覆盖。
同步后先原解释输出及本卡定向，再预约完整三套；旧失败/原树/封存资产不改，不追认通过。
