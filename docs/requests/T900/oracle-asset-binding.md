# T105 隔离 oracle 的证据资产绑定

状态：有界实现及独立审查通过，十三项局部实际回归通过；完整工程证据以 board current 为准。
独立实施审查约 20161/25000 字节；目录声明和 producer 排除规则已核验，无剩余具体阻断。
未生成并完整核验补丁产物前，T105 不得接受。
固定旧提交 8bf8661d575f76ca14eff54f57fd56ac13edf694 仍是红色部分交付，原树和失败回执保留。
独立静态审查正文 49796/50000 字节：没有新发现的具体补丁工具缺陷，
但 Asinh 残留及 ignored patched 资产未绑定都阻止接受。

## 缺口与最小边界

dotnet 的原定义仅绑定原版 oracle；独立身份证据不能证明重建后的 patched 已被数值测试。
主线按 numeric-oracle-binding.md 追加 dotnet 可选资产输入，直接绑定实际消费字节。
可选缺失指纹不要求提前生成或接受 patched；无消费者的基础 checkout 不产生 ready 循环。
仅 T105 必需 patched-oracle 身份 suite；build/handoff 定义及各预算保持，
dotnet 只追加资产输入，命令、180 秒、测试数门槛与断言不变。执行者冻结定义和原回执保留。

允许修改 scripts/workboard/model.py、scripts/workboard/evidence.py，
新增 tests/tooling/test_asset_inputs.py；只增加显式资产输入的指纹语义与实际回归。
任务契约修改限定 docs/plan/tasks.json、docs/tasks/T105.md 和本任务专属 T900 请求。
数字消费绑定的追加配置与局部反例范围由 numeric-oracle-binding.md 单独限定。
T105 原允许写路径不扩大；共享 API、原版 oracle、断言、精度、差分豁免和迁移门控不变。

## 资产与时序

身份 suite 必须绑定两个 PowerShell 工具、实际 Python/Roslyn helper、批准数学源、
原版清单/归档/源码/产物、patched 清单及其全部 source_files 和 outputs。
完整源集合的排除规则与 producer source_bytes 相同；输出集合没有 bin/obj/cache 名称豁免。
未声明的新增输出、删除、修改和嵌套目录污染也必须让下一次 inspect/catalog 过期。
显式资产集合参与单次 catalog 的完整键，不可跨查询缓存；run_suite 前后每次 fresh。
suite 的 asset_inputs 使用两项显式声明：
oracle/patched/src/ 排除目录名 bin、obj；oracle/patched/bin/ 不排除任何目录。
每项固定为 path 和 exclude_dirs；path 必须为末尾带 / 的规范相对目录，
不能只记录一个目录标记而漏枚举。排除名称匹配相对路径的全部组成，与 pinned producer 相同。
未生成资产不阻止读取任务图或无关基础卡派工。
缺失根目录有稳定 MISSING 身份，存在的目录记 DIRECTORY；不接受空产物来替代真实文件。

先构建并封存两个独立资产，再 verify dotnet 和 patched-oracle。
patched-oracle 用现有完整 check -RequireOutputs 验证，验证期间不得重建它正在绑定的资产；
检查前后均核完整集合及身份，board 前后指纹必须相同。
source_files/outputs 的实际清单决定路径和计数，不能用预估 542/39 代替实际清点。
数值测试通过只证明固定 Windows 数学消费范围，不证明完整 EVE 或跨机器等价。

## 必须实际验证

真实临时 Git 工作树中验证 ignored 清单/源/DLL 的增删改后证据失效，
包括嵌套 bin/obj/__pycache__ 输出污染；保留原普通源码和机读夹具指纹语义。
不同资产声明即使普通 inputs 相同也不能共享错误指纹；下一查询必须重新计算。
验证过程中产生或改变资产必须 inputs_unchanged=false；缺必需文件的 checker 必须失败。
完整 tooling/build/dotnet/handoff 按原预算通过后，才恢复既有八卡接受并派发新鲜 T105。
