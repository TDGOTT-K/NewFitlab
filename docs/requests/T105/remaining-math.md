# 补丁 oracle 的未覆盖数学调用

冻结身份：`d45e7547f6daba2a9d94707ac30d85b2e60b59c8`；归档 SHA256：
`83ae3c32fcb3df2ded2993e681d3ee59be80f9218dd8e9b74da14f0851a94e3a`。

SDK 10.0.401 的 Roslyn 机器语法清点发现 `TargetLocking.cs:19` 存在一处
`Math.Asinh`，参数数目为 1；已接受的十份 DetMath 源码没有此入口。
主控消息 153 批准只读第 15～20 行、上限 1500 UTF-8 字节；
该片段确认 Asinh 消费处于锁定时间数学式，没有为其编造替代公式或新增 Kernel API。

主控决定 153：替换其余已实现且签名兼容的调用，暂保留该调用原字节；
在补丁 manifest 的 `blocking_remaining` 记录路径、行、方法及参数数目，
`usableAsDifferentialReference=false`。继续独立数值与 provenance 验收；
覆盖此调用的全引擎确定性差分仍阻塞，不把 ULP 数学验证冒充其通过。

本卡完整补丁参考接受必须等待主控另起的 T111 内部 Asinh/必要 Log1p 验收。
后续只能按主控给出的精确 commit/blob/SHA 消费只读补包；
执行者不合并其他人的代码，不更改基线、内核 API 或允许路径。
决定依据为主线 `docs/requests/T900/hyperbolic-math-gap.md` 及共享消息 153。
