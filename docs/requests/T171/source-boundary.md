# T171 来源与定向复现边界

基线为 codex/t171-1 的 9fed045759d9924f07e77b9b4c6ac6f67335486d。
初始材料以 board packet T171 的 225732 字节正文与 6223867 字节机器材料为准。
本代 request.dependency_pins 的 T169 candidate HEAD 为 58a0acb9d1f93c48b1c7079eaf295ec926cb5a11，
T170 candidate HEAD 为 91ff694a2a290b0565d0d619e888e621a64bee39，原 pin 不改。
操作规则采用本树 .tools/workflow/T171-1/WORKFLOW.md；执行命令统一用当前主控 board.py
及 --root 指向本树。不读其他在途 worker，不改任务、依赖 pin、账本或门控。

有界补读用于独立断言的源码是 Host/Static/Ordinary/WeaponTails 下 HostTests/FailureTests/
Outcome/Layout，Host/Static/Ordinary/Output 下 Rejection/UserBoundary/Numeric/TailBoundary/
Reference/Schema/ModelAssertions/Pipeline，以及 NativeFitting/WeaponTailQualification 的
WeaponTailFixture/WeaponTailAssertions、FinalWeaponQualification/FinalWeaponAssertions。
均只读；原 OutputModelAssertions 的固定完整字段表用于两真实普通 Host 结果，
WeaponTailAssertions 与 FinalWeaponAssertions 用原获批观察核共同冻结语义及来源/原64位。
这些补读不授权更改上游规则、旧测试/helper、参考捕获、项目或锁文件。

唯一六例参考为 MixedTailReference/Approved/.bundle，其完整 manifest SHA 为
f66b3e8d1ad5844e4688b5540a33fc72d93e499d7e01bce031e0f96a23a29786。
MixedTailBundle.Verify 核完整成员、批准与历史 PE/PDB/source 身份；原消费者仍由定向过滤执行。
不重捕获、不重建冻结资产、不比较不成立的旧 CLI 格式或全图布局等价。

开发检查使用 dev-build Host/CLI，dev-test Integration 的 Files.Ordinary/Cli.Ordinary 与
旧 Files/Cli、Ordinary.Output/WeaponTails、MixedTailReference 过滤。回执在 artifacts/probes，
失败、超时及源码变化如实保留，不追认为验收。正式 build/dotnet/handoff 由主控稳定组合执行。
真实 CLI 通过原 FileFixture.Process 从 DOTNET_ROOT 启动 Release DLL，无每例 build/run/restore。
输入先 Snapshot 后完整字节/集合核验；真实 link 创建失败不跳过。
