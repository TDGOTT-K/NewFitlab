# T135 来源与施工边界

任务身份T135 / worker-T135 / epoch1，基线a2bbde9a8dda384cdbb1d7aa035a22f7a8db6e76，
工作树D:/AI/Workspaces/NewFitlab/.worktrees/T135-1，分支codex/t135-1。
AGENTS、T135卡与tasks.json允许路径取交集；不修改台账、门控、原参考或其他Host/Graph实现。
初始packet为113404/180000字节文本，机器材料6226702字节、35项齐全。

必读包涵盖三份T900绑定/marker/构造合同、当前普通/安装/参考规格、实例与应用/Host源码、
InstallationFixture/InstallationMarkerTests、EffectFixture、FrozenFitReference及Ordinary断言/工作流。
LEDGER相关条目为ordinary_effect_application、native_declared_state_validation、ordinary_static_workflow、
ordinary_installation_markers；当前T129/T133主线已accept，T134独立且无本卡API依赖。
客户协作规范与START、历史交接/工程要求入口仅用于恢复分工，以当前卡及主控决定为准。

直接有界补读：

- OrdinaryBoundaryTests：授权FullGraphFault输入修正及原状态/错误优先断言。
- 主控664授权的OrdinaryFaultTests角色公式方法及PilotDamageFixture：定位原默认槽0冲突，
  只在Host测试内声明原两模块slotIndex=0/1，原FormulaDomain与101来源断言保持。
- ApplicationFixture、ApplicationStateTests、StateAssertions：真实数据准入、状态/效果多错误控制与来源。
- 集成测试csproj、ne.ps1、oracle_manifest.py、oracle-patch.ps1、T127/ReferenceSeal.ps1：
  固定SDK、锁定还原、原参考check与完整封存，不修改工具或重建参考。
- T129/reading-scope及T133/sources：直接测试依赖和参考入口定位；未消费旧T126候选。

主控656授权复制main已封存raw/patched至缺失目标，657确认实际环境与launch匹配。
原check确认raw530源、SDK10.0.401；patched RequireOutputs确认542源、19文件、39替换、
12数学源、零blocking。数字前T127原工具封存1081项至本树`.tools/T127-reference-seal.json`；
数字后只Check，不重建。原冻结诊断期望经EffectFixture独立store调用公开Analyze获得。
缺typeDogma只核typed失败；不存在的effect来源由准入类型保证，不手造Admitted对象。

共享消息655已用inbox读回，656/657决定已读；问题与完整窗口预约由board消息处理。
实际工具PowerShell的NUGET_PACKAGES为本树.tools/nuget-packages，NUGET_HTTP_CACHE_PATH为
D:/AI/Workspaces/NewFitlab/.git/workboard-dependency-http，固定锁/源/TLS/audit保持。
生成回执、日志/TRX、封存及原launch完整身份留本树，不纳入源码提交。
