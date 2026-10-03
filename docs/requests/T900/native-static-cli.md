# T900：原生静态只读CLI消费接法

状态：有界预核；T118正在独立执行，尚未接受，不派发CLI、不猜其实现helper。
授权来自static-workflow-scope与native-static-clients，仅只读计算及真实进程输出。
已核CLI只有foundation-demo且仅项目引用Host；MCP只有占位，不搭建服务器或改变能力声明。

## 目标与输入边界

后继卡以实际CLI进程读取明确输入，经过T113完整数据准入、T117服务及已接受T118输出。
保留foundation-demo；新增命令的参数与Host消费接口在T118接受后按实际API核定。
必须明确提供manifest路径、文件根、独立expectedBinding、配装原请求和有序选择/查询文档。
不从manifest自动生成信任它自己的预期binding，不把请求中的build当成完整预期身份。
不自动补默认effects/roots，不扫描旧库、Git或联网换数据，不调用旧DLL或snapshot代替产品构图。

expectedBinding包含T113实际Format/SourceCommit/BuildNumber/OfficialArchiveSha256/ManifestSha256；
后端固定来源身份和完整31文件/每文件原字节完整性仍由原Admission检查，客户端不重写规则。
文件根承载manifest中的原相对路径；路径不得逃出调用方明确的根，不能用绝对路径或父目录片段
绕过该根。路径解析与缺文件是冷端加载错误，不是可忽略数据或空表。
manifest原字节及每个文件原字节传入后端，不能重编码、重排文件内容或只装载查询涉及子集。
需要额外共享加载契约时由主控另列最小请求；不在普通卡中擅改T113～T118。

## 结果与错误

已到服务的结果必须直接消费T118实际输出，不为CLI再写数值、位模式或来源投影。
输入/选择/构图拒绝以及查询部分状态依原字段保留；Evaluated不代表完整配装有效。
五Pending不因CLI接入转为通过，static来源不能冒称真实执行trace。
参数/文件/协议解析错误和T113数据拒绝需独立可辨识且保留真实位置/字段/类别及来源；
不能伪造一个服务结果、缺失值补零、catch任意异常后输出成功或把错误写成普通结果。
进程stdout应是单份完整可解析JSON，诊断不混入其中；退出码及错误格式在正式卡中固定。
CLI项目仍仅引用Host；薄客户端可以传输其公开接口的typed参数，不能直接另建规则执行流程。
共享冷端编排/输入结构解析的归属按实际接法核定，保持Host复用边界，不新增项目或依赖方向。

## 有界核查与后继验收

只读现有Program/csproj、MCP占位及DependencyTests，T113数据实际公开模型/准入/manifest接法，
T117实际服务与规格；T118接受后仅读其正式入口、必要输出helper和规格。
不通读EngineSession、战斗、旧EveFitting或完整冻结源。
此请求不授权生产源码编辑；正式任务将限定CLI命令、必要Host冷客户端目录、相应测试及规格。
独立只读预核确认现有项目方向与实际T113/T117成员；推荐新增Host/Static/Files/冷文件工作流，
CLI仅解析参数、传输五个明确路径、原样写输出及退出，不直接在客户端重组Admission链路。
既有manifest文件列表读取器是internal，不为加载而修改T113；仅提取路径服务IO，原准入保持。
仅GetFullPath/根前缀不能阻止junction/symlink逃根；正式卡须拒绝根内子路径的reparse/link节点
或证明等价实际解析约束，包含真实链接控制验收，不以路径字符串测试冒充该边界。
预核限实际接口/范围与接法，不代替T118正式返回、输出实现审查或后继产物验收。

正式卡必须实际启动构建后的CLI，使用真实Rifter/Caracal、明确选择与根，
解析stdout逐字段/原位对照同一服务输出及独立冻结断言；不能仅测内部handler。
覆盖独立binding失配、manifest/文件损坏与缺失、输入拒绝、选择拒绝、部分/fault/Unsupported、
路径/参数错误、原顺序、单位/全来源/五Pending、±0和未知值；验证文件不被写回。
固定build→dotnet→handoff，遵守原180/180/60秒及零警告/失败/跳过，预算不足时缩小任务设计，
不扩大套件预算或删除既有断言。保留原失败，不为凑并发派发尚无已接受依赖的客户端。
进程测试直接以ne.ps1设置的DOTNET_ROOT启动已构建CLI DLL，不在每个测试中dotnet run/build/restore。
正式退出码及协议错误字段在核T118实际输出后定稿；不把预核建议当成已发布外部协议。
主控单包评审、精确集成、当前main验证并accept；CLI单卡不等于完整MCP/UI或产品发布。
