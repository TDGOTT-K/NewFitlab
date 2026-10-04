# T133 来源与执行边界

初始材料以`board packet T133`为准，117128字节文本、6226702字节机器夹具。
已读AGENTS、任务卡、installation-marker-contract、ACCEPTANCE/COORDINATION/next-wave、
两份native参考/online规格、实例/输入/静态数据模型、state验证、online边及卡内四份夹具源码。
LEDGER核native_instances、native_frozen_reference、ordinary_installation_reference与五Pending条目。
首次协作背景从START及三份doc入口定向恢复，不沿用历史分工。

直接补读：StateValidation/StateControlTests.cs、StateAssertions.cs（真实准入与公开参考模式）；
集成测试csproj、ne.ps1、原/补丁oracle构建/check入口、T127/ReferenceSeal.ps1（资产与固定SDK）。
另核Input/EveFitInstanceAdmission及Instances/EveFitInstanceBuilder前115行：模块原序、前缀、
类别准入与DeclaredState的slot传递；检查器直接消费既有类型保证，不重复准入。
冻结公开FitIssue字段定位到Fitting/Contracts.cs；只读EveFitting.cs169–171/721–734安装窗口。
冻结提交d45e7547f6daba2a9d94707ac30d85b2e60b59c8，EveFitting.cs SHA256：
e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16。
源码窗口从主线已封存raw读取并核实际SHA；无T126候选读取或复用。

公开参考资格来自evidence/installation-marker-preflight/round1/results.json与verification.json，
并定向核rig-qualification-preflight/round1各Outcome的Errors/PrerequisitesRaised。
两rig分别为Rifter31680/Caracal34268；34268装Rifter的RIG_SIZE保留为未涵盖资格断言。
测试复用EffectFixture创建独立store/真实准入，不调用共享SetEffects，也不造Admitted对象。
四槽中mid使用原377及原技能3425/3413/3402声明；这三项typeDogma为限定机器夹具的定向补读。
Caracal原输入只有五发射器，不用它假定已含mid；定向原失败及修复TRX分别留
`.tools/T133-targeted/`、`.tools/T133-targeted-fix1/`，最小命令为
`pwsh -File ne.ps1 test 'FullyQualifiedName~InstallationValidation'`。

主控决定614限定独立产物；621允许复制main完整封存raw/patched至缺失oracle目录，
先原check与patched check -RequireOutputs、ReferenceSeal封存，再数字检查，不重建输出。
生成证据及参考资产留工作树，不纳入源码提交；完整套件运行前通过board预约。

真实launch身份为task=T133、owner=worker-T133、epoch=1；工作树
D:/AI/Workspaces/NewFitlab/.worktrees/T133-1，分支codex/t133-1，
起点cebb57eb0e7f4b27d118bfa3d1132be5fbceac23。共享环境消息613已通过inbox读回，
主控614确认往返；未另认领、改台账、派工或集成。
