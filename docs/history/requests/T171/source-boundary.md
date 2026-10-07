# T171 来源与定向复现边界

基线为 codex/t171-1 的 c9550279e640b6355679f5b914d54891923b8915。
本代材料以 board packet T171 的 228798 字节正文与 6223867 字节机器材料为准。
认领为 worker-T171/epoch3；固定 request 在共同 Git 目录 workboard-runs/T171-3/request.json。
T169/T170 的 accepted_artifacts HEAD 均为 9fed045759d9924f07e77b9b4c6ac6f67335486d；
全部实际消费对象以本代 request.dependency_pins 为准，不修改 pin 或读取在途树。
操作规则采用本树 .tools/workflow/T171-3/WORKFLOW.md；执行命令统一用当前主控 board.py
及 --root 指向本树。不读其他在途 worker，不改任务、依赖 pin、账本或门控。

直接辅助来源扩展限定为 request.resume_dependency_extensions 的 15 个 owner、22 个文件：
T169 的 WeaponTailHostLayout；T170 的 OutputModelAssertions/OutputPipeline/OutputSchema/
OutputNumericTests；T168 的 MixedTailRuntime；T103 的原 rifter/caracal 两 request；
T167 的 WeaponTailFixture/WeaponTailAssertions；T158 的 FinalWeaponAssertions/FinalWeaponFixture；
T130 的 ApplicationFixture；T156 的 WeaponSourceFixture；T138 的 QualificationFixture；
T161 的 MissileFlightFixture；T144 的 NumericFixture；T143 的 ChargeStructureFixture/ChargeControls；
T115 的 EffectFixture；T120 的 ExplanationAssertions；T137 的 CalibrationCapture。
完整相对路径、mode/blob 与 owner HEAD 均保存在原 request，不用短名替代机器绑定。
生成证据 artifacts/T171/epoch3/verify-source-pins.ps1 只读核这 20 个源码与两原请求在
owner HEAD、原 base、原提交8863596、本代 base、当前 HEAD/main 的 Git 对象一致，
并核实际文件 blob 与固定 pin 相同；脚本与回执留树不纳源码提交，不重建参考。
旧 workboard-runs/T171-1 的 request/exit/prompt 与原候选886359685d6e553ec079613b23ae2f96c565c6ff
保持历史身份，不把恢复、扩展 pin 或当前开发检查追认为旧回执通过。

有界补读用于独立断言的源码是 Host/Static/Ordinary/WeaponTails 下 HostTests/FailureTests/
Outcome/Layout，Host/Static/Ordinary/Output 下 Rejection/UserBoundary/Numeric/TailBoundary/
Reference/Schema/ModelAssertions/Pipeline，以及 NativeFitting/WeaponTailQualification 的
WeaponTailFixture/WeaponTailAssertions、FinalWeaponQualification/FinalWeaponAssertions。
均只读；原 OutputModelAssertions 的固定完整字段表用于两真实普通 Host 结果，
WeaponTailAssertions 与 FinalWeaponAssertions 用原获批观察核共同冻结语义及来源/原64位。
这些补读不授权更改上游规则、旧测试/helper、参考捕获、项目或锁文件。

唯一六例参考为 MixedTailReference/Approved/.bundle，其完整 manifest SHA 为
f66b3e8d1ad5844e4688b5540a33fc72d93e499d7e01bce031e0f96a23a29786。
MixedTailBundle.Verify 核完整成员、批准与历史 PE/PDB/source 身份；原消费者保留给主控组合验收。
不重捕获、不重建冻结资产、不比较不成立的旧 CLI 格式或全图布局等价。

本代开发检查使用 dev-build Host/CLI 与 dev-test Integration 的 Files.Ordinary/Cli.Ordinary
非空过滤。旧相关388项回执保留而不重复执行；正式组合验收由主控负责。回执在 artifacts/probes，
失败、超时及源码变化如实保留，不追认为验收。正式 build/dotnet/handoff 由主控稳定组合执行。
真实 CLI 通过原 FileFixture.Process 从 DOTNET_ROOT 启动 Release DLL，无每例 build/run/restore。
输入先 Snapshot 后完整字节/集合核验；真实 link 创建失败不跳过。
