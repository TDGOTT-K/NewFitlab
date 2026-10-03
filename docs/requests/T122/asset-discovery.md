# T122 资产发现的响应内快照

`AssetDiscovery` 由一次明确只读操作的 `with` 块持有，绑定解析后的工作树根。
仅保存 Git 名称清单与精确 machine_read/card 声明的发现名称；退出后不可使用或重新开启。
换根直接拒绝，换声明重新发现并执行原准入。required=True 仍检查缺失目录与文件，
不会把 packet 的 required=False 当成接受资格。链接、重解析、平台身份、路径限制和阅读预算保持。
每次使用已发现名称仍重新检查声明目标与名称路径的链接、重解析、逃逸和目标类型，
并重核实际 card 身份；名称复用不把已通过的路径检查当成后续使用的准入结果。
目录声明中的跟踪名称已变为目录时，required=False沿原默认语义报告MISSING；
声明目标本身的类型约束保持，required=True仍拒绝该跟踪名称。主控停止后监督对齐不冒充worker套件。

check_handoff 在 load_plan、catalog、全部 packet 与 coordinator 间传递同一快照。
coordinator 和 catalog 的独立调用各自创建局部快照；独立 fingerprint、packet、accepted
默认重新读取。accepted 保持 fetchall 后计算指纹，不在文件读取期间持有 SQLite SELECT 读锁。
claim、launch 和 accept 没有快照入口，按当前依赖、门控、互斥、执行授权与文件状态核验。

快照不保存内容哈希或接受结果，SHA256 仍读取实际字节；catalog 只保留原有当前输入指纹 memo，
每份回执仍检查套件、checks、source 和每个产物。新响应重新发现目录与配置，不依赖 mtime。
验收使用真实临时 Git、SQLite、ignored machine 和真实链接/重解析点；调用观测只包裹实际发现。
这项修复不改变游戏数值、内核 API、冻结资产或产品门控，也不证明完整产品验收。
