# T900：原生静态服务的客户端消费

状态：T117已实际主线接受；T118输出接法已核定于native-static-output请求，按卡派发。
授权来自static-workflow-scope的同快照结果解释及CLI/MCP复用；不改变保存、兼容或部署政策。

## 目标与核查范围

让已有客户端入口消费同一份只读Host服务结果，保留原请求顺序、错误与部分状态、
原64位数值、数据/输入/图身份及来源。客户端不自行实现规则、不默认补选效果或查询根。
T118固定最小输出投影，文件加载和真实CLI进程入口在其接受后独立拆卡。
不搭建网络服务器、UI、编辑保存、自动完整效果选择或实际执行trace。

有界阅读：src/NEngine.Cli/Program.cs、src/NEngine.Cli/NEngine.Cli.csproj、
src/NEngine.Mcp/Capabilities.cs、src/NEngine.Mcp/NEngine.Mcp.csproj；
T117实际服务/结果与规格，以及T113数据准入的必要公开接法。
不通读EngineSession、战斗、旧EveFitting或完整冻结源。

## 决定与验收门控

T118允许路径及固定任务包见卡与native-static-output请求；此请求不允许修改CLI/MCP生产代码。
既有MCP若只有能力声明，不能声称完整MCP传输可用，不能为凑并发增加重复规则层。
输入拒绝、图拒绝、成功前缀、数值故障、Unsupported及五Pending必须完整传达。
序列化不得把缺值写成零、非成功状态写成成功，或丢失负零/64位值的核对能力。
真实请求需经服务字节入口，与实际底层结果及独立冻结对照一致；CLI如有进程入口需实际执行。
主控核单包、精确集成、当前主线固定验证后才接受；所有原迁移与正式注册门控保持。

## 已核入口现状

现有CLI的Program只支持foundation-demo，已引用Host；MCP只有Capabilities占位，
ProductToolsAvailable=false，没有协议服务器或产品工具。后继优先核只读CLI消费，
不把修改MCP能力布尔值当成新增服务，也不同时派发两个尚无共同输出契约的客户端。
T113数据入口实际为Compile(manifest原字节、EveStaticDataFile有序集合、expectedBinding)，
返回EveStaticDataResult；T117使用真正已准入Data，客户端须先保留真实数据准入边界。
文件读取与参数解析是客户端冷端工作，不改变T113固定来源/完整性要求、不从manifest自动
信任自己声明的预期身份，不让客户端为了方便跳过manifest或缺失源文件。
输入参数与实际进程验收另卡核定；结果输出按native-static-output请求，不定义持久文件格式。

## 消费任务拆分

CLI消费先固定服务结果的只读输出投影，再接文件加载/参数与真实进程入口；
两卡共用同一输出，避免CLI/MCP/UI各自解释故障、来源或double位模式。
T118仅输出层，按已核定实际API与输出契约实施，不发布网络协议或改变输入文档。
64位ValueBits输出固定16位小写十六进制，保证JSON消费者能精确核对符号零与全部位；
nullable double的显示数值同时保留，不由十六进制重新计算规则。
输出只能包含底层实际状态与静态来源，不能把modifier来源冒称实际执行trace。
数据文件加载、预期manifest身份和真实CLI进程作为后继独立任务，不伪造现有MCP能力。
