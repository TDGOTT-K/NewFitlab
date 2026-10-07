# T127 公开参考与 Native 消费边界

当前执行合同由主控消息512确认：T127验参考资格、共同投影及已存在StaticSnapshot消费者，
交付严格Native比较器；不要求本卡越权实现自动效果。消息519要求完整数字与T128错峰。
可用范围和所有固定输入/字段在 `docs/specs/native-reference-contract.md`。

## 最小复现

在本工作树固定SDK/原锁文件环境执行：

```powershell
./ne.ps1 test 'FullyQualifiedName~ReferenceQualificationTests'
```

`ExistingExplicitConsumerReportsRealAdapterBoundary` 将完整公开 ExportGraph.Modifiers 中
首次出现的(SourceId,EffectId)依序作为既有Native显式入口选择；Rifter位置35的effect16和
Caracal位置17的skill.3321/effect660真实返回RequiresAdapter。测试同时断言准确source、位置、
path和其余诊断。不是对原输入Compile失败的模拟，也不是完整Native成功。

最小缺口与替代：完整图还有dispatch外的online资源边及命令式技能边；当前声明展开入口不能
仅凭这些effectId生成它们。本卡不实现或裁掉它们，完整图逐位验证用已有StaticSnapshot消费者。
T129消费真实自动结果时必须使用完整边比较器；不能用参考导出的图冒充新自动构图结果。
首缺口已通过共享消息516/517提供主控与T128。

## 原失败证据

- `.tools/T127-projection-trx/23779_TDGOTT_2026-10-04_05_12_10_net10.0.trx` 保留
  20项中的6个失败：5个错误假定Native全图成功，1个把完整定义数量错误写为660。
  正式资格14项在该次全部通过；完整Store实际1126定义，与178/179个Compact定义分别核查。
  512明确修正本卡消费者合同后，以精确真实拒绝断言替代错误成功假设；不追认原6失败通过。
- 首个临时探针编译错误 `CS0117 Wire.Serialize` 留在连接events工具日志；使用真实
  `JsonSerializer.Serialize(..., Wire.Json)`修正。没有关闭分析器、锁文件审计或放宽数值。
- 两次资格原输出保留 `.tools/T127-probe/*/qualification.json`，TRX分别在
  `.tools/T127-qualification-trx/`、`.tools/T127-batch-qualification-trx/`。
  正式逐位结果由固定board证据决定，临时资格探针不冒充最终验收。

参考预封存 `.tools/T127-reference-seal.json` 覆盖1081文件；数字后只核身份，不重建。
所有生成回执、TRX、日志及失败留工作树，不纳入源码提交。源码和规格的变更不改变原失败事实。
