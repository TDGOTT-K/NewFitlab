# 冻结锁定时长的 Asinh 数学缺口

状态：主控按 T105 请求152核实，批准补齐纯数学基础；不是规则或产品取舍。
固定 d45 的 TargetLocking.cs 15～20 行、最多1500字节可补读；不通读整文件。
消费式为 40000/(scan*Pow(Asinh(signature),2))*multiplier；保留原资格和故障边界。
原批准八类函数/十文件不含 Asinh，不能以保留平台调用宣称完整确定性补丁参考可用。

## 有界处理

T105 继续当前机械替换、原版/补丁身份及数值/幂等/拒错源验证，暂将此调用列为
blocking_remaining，usableAsDifferentialReference=false；不删除调用或发明近似替代。
T111 单独补 Kernel 内部 Asinh 和必要的 Log1p；不修改 Kernel 公开 API 快照或原版 oracle。
T105 的写范围与冻结基线不变。新数学源通过后，主控按精确 commit/blob/SHA 发布小型
消费补包；届时只允许读取批准原字节源，不合并别的任务或从可变 main 随意复制。
补包完成和剩余调用清单为空前，T105 不能作为完整补丁 oracle 参考接受。

## 允许路径与验收

主控允许 docs/tasks/T111.md、docs/plan/tasks.json 和本请求；执行产物仅为
src/NEngine.Kernel/Determinism/Hyperbolic/、tests/NEngine.Kernel.Tests/Determinism/HyperbolicTests.cs、
docs/specs/detmath-hyperbolic.md、docs/requests/T111/。
采用可审计的 fdlibm/OpenLibm 来源、许可和固定哈希；不调用平台 Asinh/Log1p/Log 超越函数。
有符号零、非有限与边界按原位；有限固定样本≤1ULP，不能放宽精度或跳过测试。
此为数学移植验证，不等于 EVE 机制、Linux/跨机器或产品验收；迁移/注册门控不变。
