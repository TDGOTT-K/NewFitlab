# T900：Host服务非有限值边界的冻结差分接法

状态：T117局部工程请求已审定；不改变T113～T116、数值规则、冻结源或旧测试。
路径限T117允许的tests/NEngine.Integration.Tests/Host/Static/及docs/requests/T117/。

## 实际问题与证据

T117的dotnet-c31c8a833e52新增非有限边界：op2相加，ship37和module.a114均为double.MaxValue，
选择(module.a,9000)，有序根ship114、missing37、ship37、ship596、module.a182。
共享NativeGraphOracle.Compare的NonFinite期望码为ATTRIBUTE_NONFINITE，冻结实际码为NON_FINITE；
本次失败出现在旧测试helper的字符串断言，不能推断新算术或服务值出现差分。
完整失败suite/TRX和最小复现留T117原树，本次suite结束前不修改输入或并行重试。
T116原有测试未建立该非有限码边界的覆盖，不把其通过数宣称新增边界通过。

## 有界决定

允许T117在自己的ServiceAssertions及必要拆分helper中独立完成服务差分。
继续用同一实际Plan及独立Store执行冻结Operation→Resolve→Bind/Assemble，
完整逐字段比较定义/实例/原值位/来源、有序边、semantic诊断和独立身份编码，
再直接以冻结DogmaEvaluator对同一有序根计算，逐64位比较服务Evaluation、
成功前缀、首发故障索引、原位及后续状态；NonFinite精确比较冻结实际NON_FINITE。
不调用已知错误码映射再吞异常，不删除该测试、不容许两种码、不改容差或数值期望。
其他故障也保持实际冻结码和原位置；Unsupported与算术失败仍分开，不吞预筛状态。
不能从新Expansion或服务值抄期望，不以底层结果自比较代替独立冻结对照。

原Graph helper及T116提交产物保持其既有边界；不让普通执行者修改共享路径或接受映射。
这是测试消费接法修正，不是旧机制行为修正，也不提升完整产品或五Pending。
按最多两轮有因修复计数，本次为第二轮；固定build→dotnet→handoff完整重验，
再失败保留证据并报最小blocker，不无限重试。主控正式返回后逐包核实现与断言。

## 已报机械门控阻塞的局部恢复

308/309已按两轮规则停止并报最小blocker；build-e996b8316c8b真实退出1/1.548s，
仅ServiceAssertions.cs第263行125字符，未进入restore或测试。本次没有新数值差分。
主控已读原日志、回执及准确源行，确认固定suite结束，无本树构建/测试进程仍运行。
准许一项独立机械恢复：将同一行两个Assert.Equal拆成两行，保持两个完整断言及所有语义。
随后先单独执行check_source.py并核真实退出码0，失败立即停止，不能链入build。
门控通过后允许一次固定build→dotnet→handoff串行；再失败保留并返回，不循环修复。
此为主控处理已上报局部阻塞，不追认失败为通过，不降低行长、数量、容差或suite预算。
