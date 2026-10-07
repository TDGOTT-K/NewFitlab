# 阅读包区分模型正文与机器夹具

状态：批准必要协作工具修复，回应 T103 消息 136 的真实 3.26MB 原生图夹具。
生成资产不进入模型正文，但其字节/哈希仍绑定验证与接受；不能靠压缩、改名或删图绕预算。

## 允许路径与局部接口

- scripts/workboard/model.py 的 packet 与只读资产展开/验证。
- scripts/workboard/store.py 的接受指纹输入；仅补 machine_read，不修改认领/门控语义。
- tests/tooling/test_machine_packets.py。
- docs/plan/tasks.json、docs/tasks/T103.md 的精确机器材料与阅读说明。

task 增加可选 machine_read 列表。packet 仍按 read/card 展开，明确从正文排除被声明的机器资产，
返回 machine_files、machine_bytes；它们不能被当作源码/规范的阅读豁免。
计划/派工阅读包允许声明的夹具尚未生成；存在的资产仍计量，缺失声明明确报告。
缺失项用 missing_machine_files/missing_machine_dirs 返回，不把缺失文件算入 machine_bytes。
接受指纹必须要求全部声明资产存在，不能用计划阶段的缺失容许绕过验收。
仅 tests/fixtures/ 或 tests 下 Fixtures 目录中的 .json/.jsonl/.bin 夹具可声明；
拒绝 .cs/.py/.ps1/.md、docs 契约/规范以及 workspace 外路径。
接收指纹加入 machine_read；固定 build/dotnet 输入仍完整散列测试资产，不改变精度/执行门槛。
已保存计划的明确机器声明也加入覆盖其父目录的 suite 指纹，含被忽略的 bin/obj 夹具。
普通未声明构建产物继续排除；不得在资产变化后重用旧绿色证据恢复有效验收。

## 必须验证的反例

实际测试非空 MB 级机器资产可计量且正文预算仍生效；未声明大文件仍拒绝。
源码/文档伪装成机器材料必须拒绝；资产修改、删除、增加仍使接受或证据失效。
默认任务无 machine_read 时原行为保留；单文件/行长、套件与测试数量要求不变。
计划卡缺失资产时仍可生成 packet/dispatch；相同缺失状态不能 accept，须有实际回归。
覆盖父目录的真实 suite 在忽略夹具增删改后失效；路径按平台实际身份匹配，
拒绝链接、Windows 尾点/空格别名和任务卡豁免，不扩大 POSIX 大小写邻目录的机器范围。
独立工具审查及 tooling/build/dotnet/handoff current 后才启用新契约。

## 活跃执行处理

T103 原执行保留全部真实图、原通过/失败回执，完成目前固定检查后正常提交返回。
不覆盖活跃工具源码或临时改其允许范围。若真实图/适配语义已经完成，主控独立评审原提交，
在新工具主线运行全部固定 suite，原产物 blob/模式与集成逐份相同，才能接受；
原 worker 的工具失败不作通过证据。语义仍缺时 recover 并新基线续作同卡允许产物。
原执行回执保留；不能用 changed-contract resume 或手动跳过 scope。
T103 专属 requests 中的旧 packet 失败描述仅适用冻结原执行基线；当前主线按本契约复验。
T105/T102 启动待工具与验收当前；不增加虚构启动计数、不解除机制迁移门控。
