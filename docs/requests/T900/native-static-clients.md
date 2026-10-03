# T900：原生静态服务的客户端消费

状态：有界接法核查；依赖T117实际主线接受，不派发、不猜未接受服务成员。
授权来自static-workflow-scope的同快照结果解释及CLI/MCP复用；不改变保存、兼容或部署政策。

## 目标与核查范围

让已有客户端入口消费同一份只读Host服务结果，保留原请求顺序、错误与部分状态、
原64位数值、数据/输入/图身份及来源。客户端不自行实现规则、不默认补选效果或查询根。
当前只核现有入口与依赖，待T117接受后确定一张可验收的最小消费卡。
不搭建网络服务器、UI、编辑保存、自动完整效果选择或实际执行trace。

有界阅读：src/NEngine.Cli/Program.cs、src/NEngine.Cli/NEngine.Cli.csproj、
src/NEngine.Mcp/Capabilities.cs、src/NEngine.Mcp/NEngine.Mcp.csproj；
T117接受后仅其实际服务/结果与规格，以及T113数据准入的必要公开接法。
不通读EngineSession、战斗、旧EveFitting或完整冻结源。

## 决定与验收门控

候选实现路径及固定任务包在确认上述实际接法后另列；此请求不允许修改客户端生产代码。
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
服务接受后再核定输入参数、结果输出及实际进程验收；本请求尚未确定新外部文件格式。
