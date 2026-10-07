# T121 有界验证条件

原180/180/60秒固定 build/dotnet/handoff，SDK10.0.401、原锁/源/TLS/audit/警告规则不变。
共享原生 NuGet HTTP 缓存由主控消息402刷新，四项实际 UTC2026-10-03T16:46:28。
工作树包缓存和共享 HTTP 路径由真实 shell 核实，执行者不手改共享响应或时间。

`evidence/dotnet-072024a5b673/result.json` 保留首个完整失败，176.89秒、958实际执行，
956通过/2失败/0未执行，未超时且输入未变。失败仅为本卡两个新增溢出测试原第96行的
`Assert.NotNull(apply.RelatedKey)`；原 Apply 的 RelatedSlot 与 RelatedKey 均为空，
该假设与可空原事件契约不符。真实 ±MaxValue Apply、原 NON_FINITE/ArithmeticFault、
完整投影断言已经执行；旧 helper、原断言与冻结期望均未修改。

最小复现：保留该失败提交前的新增测试，将最后正确的两个 Null 断言暂用失败日志所载
NotNull 断言，即由合法有限 ±Double.MaxValue 的同号加法，两例在真实 Host 解释入口稳定失败。
主控消息406核定精确 Null(RelatedSlot)/Null(RelatedKey)，保留 Modifier 非空、数值故障、
正负 Infinity Bits/Class 和完整原字段断言；JSON relatedKey 显式 null 也有实际断言。
只执行一次有因的固定串行复验，不提高预算、不改生产或参考资产。

参考资产由 `./ne.ps1 oracle` 和 `tools/build-patched-oracle.ps1` 在数字前完整封存。
原版530源，补丁542源/19文件/39替换/12数学复制/零阻塞。原检查及
`tools/oracle-patch.ps1 check -RequireOutputs` 只读核验完整产物。
`sealed-assets.ps1 Record` 在数字前记录1081项原源/清单/输出文件集合、尺寸、SHA256；
`Compare` 只读核对，拒绝资产增删/变化，不覆盖基线，证据位于 `.tools/T121-sealed-assets.json`。
数字之后不生成、修复或重新封存参考。原预封存日志和全部新旧回执均留原工作树，
不纳入源码提交，current 由主控/board实际识别，执行者不自动accept。
