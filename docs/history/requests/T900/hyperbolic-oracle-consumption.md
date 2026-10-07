# T105：Asinh 与 Log1p 精确消费补包

状态：T111 已主控接受，可由新鲜 T105 消费；旧 T105 token 不按旧契约 resume。
源提交 e39c86f108f11ee05f8ddc41ba467e0ec3dd3749，两个入口均为 internal。
原数学消费请求的十份源码身份保持，本补包仅追加以下两份原字节。
路径相对 src/NEngine.Kernel/Determinism/；许可、括号、运算次序和常数不得修改。

| 文件 | bytes | blob | SHA256 |
|---|---:|---|---|
| Hyperbolic/DetMath.Asinh.cs | 1529 | 8fa2572c15c9ad2af3e186aa778b76df92a0fea1 | 9df3716d716bd6741f845d3471d251dabddebc0342ce43a9a5d692ed6887b213 |
| Hyperbolic/DetMath.Log1p.cs | 4023 | c6000bb7f9789a336313a7d312ad49d392c11978 | 46ab1978cb4766380d0ac6725c5d4396df35b3f237218396278a19a5525454af |

## 固定续作与阅读

新鲜执行者只接续本人固定旧提交 8bf8661d575f76ca14eff54f57fd56ac13edf694 的十四个允许文件。
逐个从 Git 固定提交原字节取回，不合并旧分支或其他执行者提交，不改新主线基础数学源。
旧十四文件正文共 64308 字节，预算上限 65000；旧树/原版/补丁/失败回执不动。
原批准 TargetLocking.cs 第 15～20 行六行、最多 1500 字节，可只读该固定局部式；
不扩读整个旧引擎。卡内 packet 加固定旧文件和该局部式总计必须 ≤300000 字节。

## 替换与资格

将冻结 TargetLocking.cs:19 单参数 Math.Asinh 接收者机械替换为完整限定的 DetMath.Asinh，
记录实际语法位置、前后 SHA 与 count；除接收者外字节不变。
追加两份数学源码原字节，保留来源 commit/blob/bytes/SHA 和许可，不增加 Kernel DLL 依赖。
不再允许旧 Asinh 残留例外；其他不支持调用/重载必须明确拒绝，不能近似替换或隐藏。
完整 inventory 必須无 blocking_remaining；实际源集合与输出集合全部核验。
清单可表达数学替换完整和候选资格，但 usableAsDifferentialReference 不是验收证据。
实际数学参考可用须同时有零残留、完整身份、T105 主线接受及四 suite 的 current 证据；
只允许后续固定范围的隔离数学补丁参考，不代表完整 EVE 行为或跨机器已经等价。

## 数值与交接

实际加载构建的 patched assembly 测 Asinh/Log1p，沿用 HyperbolicTests 的七类固定输入：
正负零、子正常值、非有限和 NaN 载荷原位；分段邻值、4096 固定 Asinh 和 27 Decimal 参考
保持原范围、数量、种子与 ≤1 ULP；奇对称原位比较。不能以 Kernel 方法替代 patched 调用。
保留旧数学和双轨消费者的全部样本、精度、特殊位/错误优先级断言及 Pow 有限下溢分类。
改旧残留测试为真实机械替换及无残留断言，不将失败改为跳过或警告。
预构建资产后运行卡内四 suite；重复 apply/build 的清单原字节必须稳定。
主控独立审查、串行集成与当前主线四 suite 都通过后才 accept；默认消费者仍用原版。
Tan、完整 EVE、Linux/跨机器、100 舰性能及产品能力均未验收；纵切/注册门控保持关闭。

## 固定十四文件

以下仅用共享 Git object 从旧提交读取，任务图 read 中的旧树路径只用于定位，
不要求新工作树存在嵌套 .worktrees；不能用可变旧树内容替代 Git blob 核对。
普通 packet 不计 ignored 补充包，主正文上限 230000，加 65000 和 1500 后 ≤296500 字节。
固定十四文件实际合计 64308 字节，主控与执行者均须核对；不能扩读旧回执或目录中的其他文件。

- docs/requests/T105/OracleSyntax.cs
- docs/requests/T105/PowUnderflow.cs
- docs/requests/T105/handoff-timing.md
- docs/requests/T105/oracle_patch.py
- docs/requests/T105/pow-underflow.md
- docs/requests/T105/pow-underflow.ps1
- docs/requests/T105/remaining-math.md
- docs/specs/oracle-patch.md
- tests/NEngine.Integration.Tests/OraclePatch/OraclePatchFixture.cs
- tests/NEngine.Integration.Tests/OraclePatch/OraclePatchTests.cs
- tests/NEngine.Integration.Tests/OraclePatch/PatchedInverseTests.cs
- tests/NEngine.Integration.Tests/OraclePatch/PatchedMathTests.cs
- tools/build-patched-oracle.ps1
- tools/oracle-patch.ps1
