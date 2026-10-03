# T131 来源与可达范围

执行基线 ac5cb8d2d91fcc207071111161870c89f83f9471；限定材料以该树 T131 packet 为准。
已读 AGENTS、ACCEPTANCE、COORDINATION、next-wave、T900 imperative-missile-skill-contract，
T130实际应用/dispatch/model/resource入口及四份native声明/图/资源/参考规格。
LEDGER 的 ordinary_effect_application/native_online_resource_edges/native_frozen_reference 是依赖范围。

冻结 d45e7547f6daba2a9d94707ac30d85b2e60b59c8：

- EveFitting.cs，已封存 native-application-sources/eve-fitting.txt 的447–692/1033窗口，
  特别是660–669技能条件/映射/直接owner选择；完整源 SHA256
  e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16。
- DogmaGraph.cs:232–260，DogmaScope 的上下文检查、owner/requiredSkill范围及ordinal排序；
  SHA256 4e46675756f66e809feb691443eacdb69d9492d9fa32fc6154fa0c142bed07c9。
  两份SHA已在本树原oracle导出上实际计算，与合同一致。

有界补读：EveFitInstanceBuilder.cs:1–80及技能280赋值位置、EffectFixture.cs、ApplicationFixture.cs、
OnlineResourceEdgeTests.cs、ModifiedResourceSourceTests.cs、ReferenceSeal.ps1及原/补丁构建入口。
这些是当前准入/控制/完整参考/封存的直接依赖；未新增机制族或读取旧T126实现。
初始包172132字节，来源补读限这些直接依赖；机器fixture仅用于现有准入与控制封存。

OwnerId 在 EveFitInstancePlan.cs 中固定为pilot；Builder先构造pilot，公开输入不可构造多owner
或缺owner。主控决定574确认：保共同helper的owner相等条件，控制用真实准入的同owner跨类别、
不同requiredSkill与空目标；不手造Admitted、不改变API，不宣称多owner已验收。

参考使用未修改原oracle公开Analyze/Compile/ExportGraph，不改冻结期望。raw/patched 在数字前
用既有ReferenceSeal封存1081文件，回执留.tools/T127-reference-seal.json；数字后只核对不重建。
环境失败原日志保留：.tools/T131-patched.log（子进程safe.directory，零测试）、
.tools/T131-targeted.log（14项目NU1900，零测试）。前者仅进程追加精确信任恢复；
后者按主控578/579正常账户原生NuGet锁定还原刷新，未改源/锁/审计/TLS/警告门槛。

追加阅读/权限按主控586/592/595/596的当前pilot-missile-damage-contract及主线T131卡/机器图，
只读恢复新范围，不改执行树治理文件或原launch/task_spec。冻结EveFitting339–356、740–749，
同SHA；新增直接依赖GraphAdmission/GraphIdentity/GraphValidation/DogmaModel/Query.Explain及
公式回放模型，复用既有Slot正值公式。完整ReferenceProjection仍逐字段/全部根比较。
旧树scope新增路径失败留.tools/T131-stale-scope.json，当前权限由主控另核，不追认旧授权。
