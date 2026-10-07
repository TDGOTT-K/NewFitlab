# 工作流中断与进程树恢复

T154在现有workflow-throughput上修两项可复现的恢复缺口，不改变验证内容或预算。
与T153产品应用写路径独立，无API/产物依赖，可并行施工；主控依次审查/集成。

launch已写request后，preflight被KeyboardInterrupt或manifest KeyError打断时，当前仅捕ValueError，
可能留下running且details={}、没有非模型exit的认领。模型启动前持久化实际请求身份，
任何预检取消/异常保存原异常类型/原因、preflight失败、blocked及model_started=false退出回执，
保留worktree/原request可恢复。取消仍传播取消语义，不静默当成功或启动模型；旧运行不改写。
只修模型启动前预检最短链，不扩展成全局重试/错误吞噬/新的常驻管理器。

execute及ValidationSlot目前只核直接child PID。直接pwsh退出而dotnet后代仍活跃时，
不能据根进程退出释放同树/重验证资源。Windows须把整个验证子树纳入生命周期控制，
正常返回、超时、取消及管理进程被结束均不遗漏活跃后代。可用原生Job Object等最简单
可靠方案，启动绑定避免子进程抢先逃逸，错误时保留真实失败，禁止假定清理已成功。
保持跨树light可并行、同树串行、heavy全仓互斥、真实等待资源与上限，不改套件/超时。
不因PID复用或权限拒绝把活进程宣告结束；现有原phan恢复断言保持。

验收必须含真实跨进程Windows回归：父早退而孙进程还工作仍占资源；超时/取消清全子树；
管理进程退出不留下后代/下一执行不与旧工作并写；预检取消和畸形manifest无模型启动、
原类型/失败/身份/工作树可见且可按原流程恢复。不能只mock进程或跳过当前OS断言。
现有真实资源/零TRX/零跳过/预检污染反例全部保留；不关闭audit或重建参考。

允许scripts/workboard/dispatch.py、environment.py、processes.py、resources.py和新增局部
进程生命周期helper；测试仅新Workflow恢复测试及两现有workflow_environment/resources文件，
文档仅WORKFLOW和requests/T154。不改模型/业务/API/源码/数值/套件定义/门控/卡/台账。
这是T900有界工具修正授权，不是扩大普通执行者架构职责；新公共工具接口先在requests写最小方案。
按WORKFLOW开发，固定tooling300/build180/dotnet600/handoff60均完整真实current才返回。
原失败及参考资产保留，最多两轮有因修复；完整verify自动排队，不要求人工数字窗口。
