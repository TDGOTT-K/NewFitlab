# 原结果构造签名兼容

原 `EveNativeStaticResult` / `EveNativeStaticExplanationResult` 的internal三参数构造器必须保留真实签名。
新增可选第四参数仅兼容C#重新编译的调用，不能兼容既有Activator三参数反射。
应用结果原internal四参数构造器也应保留，状态列表走新五参数重载。

最小复现：既有 `ExplanationOutputAssertions.Check` 第25行用
`Activator.CreateInstance(typeof(EveNativeStaticResult), BindingFlags.Instance | BindingFlags.NonPublic,
null, [result.InstanceAdmission, result.GraphAdmission, result.Explanation?.Evaluation], CultureInfo.InvariantCulture)`。
缺少三参数真实签名时抛MissingMethodException。无需更改输出测试、协议、反射调用或门槛。

修复为旧签名委托新增完整构造器，新参数不声明可选值；旧路径Application=null，
旧应用构造StateDiagnostics为空列表；普通路径传原对象/完整列表。这不改变公开Kernel API。

原失败：`evidence/dotnet-498ed7682752/result.json`，1329执行、1278通过、51失败、0未执行，
202.669秒未超时且输入未变。51项TRX首行均为同一EveNativeStaticResult构造器MissingMethodException。
此前定向118项不覆盖既有输出反射；不能以其绿色结果替代完整回归。
失败日志/TRX、首次审计还原失败、测试编译错误和合成控制两失败均保留，不追认通过。

主控消息633/635及T900/ordinary-constructor-compatibility.md明确授权一次精确兼容修复，
仅涉及两个Host结果文件及EveOrdinaryEffectModels.cs，旧签名委托传null，新签名无可选默认值。
初始化/规则/原测试期望不改；先原解释输出与T129定向，再预约完整三套，不重建封存参考资产。
