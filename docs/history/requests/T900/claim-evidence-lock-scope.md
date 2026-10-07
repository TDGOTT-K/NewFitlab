# 认领事务的证据读取范围

真实T137/T136派工及正常消息写入出现SQLite database is locked，原错误和运行日志保留。
根因是claim在BEGIN IMMEDIATE内执行全量ready→accepted，扫描268历史回执、33验收条目及
全部产物/输入指纹；无依赖T137也做全扫描，T136实际上仅需要T134的三份proof。

主控按T900限定修复store.py/evidence.py及独立tooling回归。认领只核候选自己与直接depends的
验收条目及精确proof IDs，复用相同实际源/产物hash、套件定义、checks与必须套件校验；
无验收行且无依赖的执行候选不加载历史catalog。含preparation依赖时保原LEDGER fallback。
本操作共享AssetDiscovery，不做跨操作hash缓存或stat-only预检，不把旧snapshot当当前证据。

相关验证仍在写事务内。ready收到完整tasks及全部claims，路径互斥、过期占用、门控、历史/
accepted不可重派、执行开关、上限与epoch更新保持原子；不能用缩小任务表隐藏其他活跃写路径。
默认accepted/catalog/ready状态报告行为不变。仅减少不相关证据读取，不延长锁timeout或降标准。

定向回归验无关历史不读、精确proof及全部artifact、源码/ignored同mtime字节变更、缺回执/日志/
套件变化/缺必须证明、无关活跃路径冲突和真实并发竞争；原工具回归完整保持。
用tooling/handoff留证据，工具输入改变后旧main数字证据过期，后续主线集成必须build/dotnet复验。
测实际相关路径锁耗时后才评价效果；本修复不保证任意大依赖的锁争用已经完全消除。

当前实际锁域检查：无依赖T137为0.074秒，仅T134依赖的T136为4.762秒。两者仍读取真正
相关内容hash，未使用stat-only或跨操作缓存。测量见evidence/claim-lock-scope-measurement。
新增8项回归后完整工具136项独立诊断158.903秒、全通过零跳过；原120秒回执
tooling-2a1096a4fec9实际超时，保持失败。后续固定工具套件提前审定180秒，给当前完整规模
有限余量；原128项基线111.165秒。只有新180秒固定回执才可验收，不追认旧失败。
全部断言、内容/来源/忽略资产/并发/真实返回检查不变；数字dotnet300秒与产品tick硬约束不变。
