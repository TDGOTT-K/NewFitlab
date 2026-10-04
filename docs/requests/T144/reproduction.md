# T144复现与来源边界

普通Host在Prepare消费真实CreateWithGroups；其余单实例、原安装/展开、一次图、Consume、
单state或初始Replay及CompleteUser发布链不变。未接弹药，五Pending及完整资格门控保持。

## 输入及比较

- 原T137的35控制及T139的16控制、冻结JSON和严格64位比较器保持不变。
- GroupHostReferenceTests逐个控制分别调用EvaluateOrdinary和直接ExplainOrdinaryInitialEvaluation；
  先重跑原公开Analyze并核完整冻结返回、输入/subset身份，后核Host有限共同投影和原来源。
- 十五可达控制七发布、八规则拒绝；gyro-active保持完整状态拒绝且无规划/图/读取。
- GroupHostFailureTests沿原T141最小故障输入，经真实Host核硬点/group早fault或unsupported、
  后资源单位错及资源值错的实际读取前缀、诊断、原用户准备错误、未发布索引与空资源/warning。
- GroupHostBindingTests核直接解释、重叠根共槽、每槽一组Replay事件、交错请求和原对象；
  warning派生控制先运行公开Analyze，完整返回与来源记录存.tools/T144-local-reference。
  GroupLocalEvidence核真实加载Core与raw SHA、原manifest各文件SHA，不把来源计划称为执行trace。
- 既有Numeric预算/129链/构造/显式入口及Ordinary故障/十二合法全图全根控制原样运行；
  四Numeric授权文件只演进Scope、实际根序、六诊断/五资源和缺失合成metadata。

## 有界补读

主材料为board packet T144所列包及ordinary-group-host-binding合同。直接依赖补读：

| 路径 | 用途 |
|---|---|
| tests/NEngine.Integration.Tests/NativeFitting/StateValidation/StateAssertions.cs | 复用完整状态来源和只读断言 |
| tests/NEngine.Integration.Tests/NativeFitting/OrdinaryQualification/QualificationFixture.cs | 复用原64位序列化、严格比较及受控数据修改 |
| tests/NEngine.Integration.Tests/Host/Static/ServiceAssertions.cs | 复用用户结果逐位、索引与引用比较 |
| docs/requests/T139/reproduction.md | 定位原参考check与首次Seal顺序 |
| ne.ps1 | 确认固定SDK、锁定还原及定向TRX入口 |

没有新增机制族、共享API或冻结源码推测规则；实际语义由既有消费者和未改公开参考断言。

## 命令与证据位置

参考资产由主控完整无覆盖复制。本树原raw/patched check成功后、首次数字测试之前执行
ReferenceSeal -Mode Seal，封存1081文件；后续只Check，不能重建、补封存或覆盖旧输出。

    python tools/oracle_manifest.py check
    pwsh -NoProfile -File tools/oracle-patch.ps1 -Action check -RequireOutputs
    pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
    pwsh -NoProfile -File ne.ps1 test 'FullyQualifiedName~Host.Static.Ordinary'
    python scripts/board.py verify build
    python scripts/board.py verify dotnet
    python scripts/board.py verify handoff
    pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check

完整180/600/60窗口由主控消息授权；NUGET_PACKAGES为本树.tools/nuget-packages，
NUGET_HTTP_CACHE_PATH为共享Git的workboard-dependency-http。SDK/锁/源/audit不改。
定向日志/TRX在.tools/T144-targeted1与targeted2及同名.log；本地派生参考在
.tools/T144-local-reference。board生成证据留evidence原目录，不纳入源码提交；
具体提交、证据有效性及主控消息序号以共享handoff回执为准。
