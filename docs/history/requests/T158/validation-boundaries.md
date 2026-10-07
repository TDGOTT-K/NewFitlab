# T158验证边界与补读来源

施工合同为T900/ordinary-final-weapon-qualification，执行入口采用epoch3 WORKFLOW。
共享开工消息1113已读回；主控1111、恢复1112与决定1116已读取。依赖按原request pins消费，
不修改任务台账、卡、公共门控、冻结资产或内核API；开发检查不是正式接受。

除packet外有界补读：EffectFixture、ChargeStructureFixture、WeaponSourceFixture、ApplicationFixture、
NumericFixture、QualificationBindingTests、ExplanationAssertions、OrdinaryAssertions、NativeGraphOracle、
PilotDamageTests、native-pilot-missile-damage/native-imperative-missile-skills及EveOnlineResourceEdges。
用于合成夹具的原应用前提、旧构造/封闭控制及真实修饰来源，不扩新机制。
五observed/identity只在原FinalWeaponReference目录机器解析；未移位、复制或写入正文。

CheckReferences.ps1逐路径核本树1081原raw/patched资产与epoch3成功preflight的SHA256；
不重建或重封存原参考。board probe另核原环境参考集合，原失败与开发回执留artifacts/probes，
不纳入源码提交。

独立测试的最小失败复现命令均为当前主控入口加--root本树：

- dev-build tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj：996c5fc3回执记录
  新辅助错误引用不存在的ExplanationSlot.Modifiers；实际来源从原解释事件绑定核验。
- dev-test同项目，filter=FullyQualifiedName~FinalWeaponQualification|FullyQualifiedName~FinalWeaponHostTests：
  1019000b回执20实际/16过/4失败；原因是新辅助误用ReductionExponent字段名。
  原参考字段未变，测试现消费真实ReductionExponent。
- 7fafb4bf的174实际/120过/54失败含新fixture缺参数显式值，及新来源辅助错误排除公开Formula步骤。
  参数通过本目录补全原显式值，修饰步骤包含完整公式与原字段/64位，不删真实来源。
- 29ac9c94记录新辅助缺NEngine.Dogma类型导入，真实零测试，不当作开发通过。
- 48e66c45记录61实际/20过/41失败：五参考消费者/Host全部20通过，合成fixture缺应用前提。
  b283f926记录41实际/1过/40失败，定位原ONLINE_RESOURCE_EFFECT_MISSING。
  raw Scope1夹具本来只测冷来源；本目录补合法active默认效果类别、角色212及真实effect16，
  不修改公共helper或生产应用，不绕过成功应用、真实Scope1及同对象规划。
- 740a25a6记录source检查四处新增长行；修正换行，400行/120字符规则不变。
  0cc0365e与57b0bb34保新增PrefixTests中同一121字符行的原失败；最终分别换行两条独立断言。
- 9592dea9的41实际/20过/21失败：新测试以默认禁止发布的用户48根断言NotEvaluated，
  实际准入为DefaultNotAllowed；该控制现显式AllowDeclaredDefault=true，保证两用户根合法后
  继续严格断言消费者拒绝不发布，不改变任何旧用户准备期望。
- 4090a3f8的187实际/181过/6失败只在后pair停止控制：新断言误把旧group前缀读取第三模块
  也当成武器读取；现保完整旧前缀，按独立first weapon offset核真正武器后缀未读第三pair。
  数字read前缀/总Count、资源/warning与首完整pair断言不变。

本地周期零/负/下溢与乘积/总和溢出仅验证原session和共享算术的不变量，不声称新的公开入口等价，
不冻结新期望。Scope2只完成final子资格；完整逐pair flight/reload/crystal/DPS、全局首错、
完整安装/资源/兼容/adapter、性能/跨平台、五Pending、战斗纵切与产品门控保持。
