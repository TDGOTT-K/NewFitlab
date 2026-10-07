# 数值证据与实际 oracle 资产的同一性

状态：有界实现及独立审查通过；执行者冻结契约及原回执保持。
独立调查正文 11469/12000 字节，确认现有独立身份 suite 不能联结实际数值测试所消费的 DLL。
独立实施审查正文 13173/25000 字节，无具体阻断；局部 16 项反例与完整 tooling 101 项通过。
最终接受仍以加强定义下当前主线数值及身份证据为准。

## 问题与决定

dotnet 测试资产 A 后，合法重建并封存资产 B，再通过 patched-oracle 身份检查，
只能证明 B 的身份有效。未绑定 patched 的旧数字回执仍可 current，不能证明 B 被测试过。
给 global dotnet 增加可选资产输入，使源码、清单、DLL 或完整集合变化直接令数字回执过期。
保留独立 patched-oracle 完整身份检查；它和数值测试分别证明身份及被测行为。

允许修改仅 docs/plan/tasks.json 的 dotnet suite、
tests/tooling/test_asset_inputs.py、本请求和 oracle-asset-binding.md。
不修改通用 fingerprint、执行者冻结 task/suite 快照、命令、180 秒、
min_tests=128、min_projects=3、断言、精度、oracle 行为及迁移/注册门控。

## 输入与时序

普通输入追加 patched 清单、两个 PowerShell 工具、实际 Python/Roslyn helper。
asset_inputs 为 oracle/patched/src/ 排除 bin/obj 路径段，
oracle/patched/bin/ 不排除任何目录；与已验证 producer/身份 suite 的完整策略相同。
批准数学源码已由 src/ 覆盖；原版来源输入保持。

未生成资产仅记稳定 MISSING 身份。声明输入不等于生成或接受前置条件，
没有 T105 消费代码的基础 checkout 可以测试，不自动造成 ready 依赖循环。
有实际 T105 消费代码的主线必须先独立生成并封存 raw/patched，再 verify dotnet。
数字检查期间不得重建被绑定资产；重复构建仅在独立临时副本进行。

执行者已返回固定提交 90e2c05b45b4d7288f9bc8e89a22a131c9ffd625。
主控保留其原四 suite 回执，按原冻结范围审查，不要求它回写主线新契约或重启执行会话。
集成后按加强的主线定义重新取得数字及身份证据，才 accept。

## 必须验证

在真实临时 Git 库使用实际配置的数字输入：测试 A 后重新封存有效 B，
新身份回执 current，但旧数字回执必须过期；逐项变更清单、源、DLL、helper、
嵌套输出都令数字回执过期；缺失资产可稳定记录，后续生成必须使旧回执失效。
测试只替换临时进程命令，不运行或放宽生产 dotnet 的测试要求。

局部反例及完整 tooling 按 120 秒通过，主线串行 build/dotnet/patched-oracle/handoff
按 180/180/60/60 秒通过且输入 current；未改变的 oracle 证据只在仍 current 时复用。
接受 T105 和恢复九张基础卡接受均需精确集成映射及当前主线证据。
该结果仅为固定 Windows 隔离数学参考，不折算 EVE 产品、Linux 或跨机器验收。
