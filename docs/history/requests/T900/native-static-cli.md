# T900：原生静态只读CLI消费接法

状态：T118已完整评审、精确集成cc33f3d，main764/764及build/handoff通过并正常accept。
按实际Serialize(result)入口核定T119有界Host冷文件工作流及薄CLI；只读预核不代替本卡验收。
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
生产施工仅按T119卡允许路径，既有T113～T118及其测试helper不改。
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
正式退出码及协议错误字段见下文；这是当前只读调用接口，不是保存或网络兼容承诺。
主控单包评审、精确集成、当前main验证并accept；CLI单卡不等于完整MCP/UI或产品发布。

## T119核定接口与协议

新增NEngine.Host.Static.Files.EveNativeStaticFiles.Run(manifestPath,dataRoot,bindingPath,
requestPath,queriesPath)，五个string参数，返回封闭EveNativeStaticFileResult，
只读ExitCode:int、Output:byte[]；每调用有独立输出。仅Host编排T113→T117→T118。
另公开RejectArguments(field,detail)返回同类参数错误结果，CLI不另写JSON投影。
CLI命令native-static，五个选项--manifest/--data-root/--binding/--request/--queries均必填一次，
值为明确路径；未知/重复/缺失/空参数拒绝，不接受其他选项或推断默认值，保留foundation-demo。
stdout原样写Output字节，不添加日志/BOM/换行；预期返回恰一份JSON。stderr可提示用法。

binding控制文档为五字段camelCase对象：format/sourceCommit/buildNumber/
officialArchiveSha256/manifestSha256。字符串与Int32类型严格，必填，重复/未知字段拒绝，
不根据manifest重算expectedBinding。真实固定身份/完整性仍由T113决定。
queries控制文档为{selections:[{sourceId,effectId}],
queries:[{itemId,attributeId,allowDeclaredDefault}]}，所有字段必填，数组允许空、保留原序和重复项；
字符串/Int32/bool严格，未知/重复字段拒绝。范围/语义/预算由既有T116决定，不自动补项。
配装请求仅读取原字节交T117，不在文件工作流重写其结构、错误优先级或兼容规则。

顺序为binding读取/解析→manifest读取/仅提取files[].path→完整数据文件读取→T113准入→
配装请求读取→queries读取/解析→T117→T118。manifest原字节不修改；提取仅服务IO，
不复制固定布局、hash、引用或来源规则。不能提取路径的JSON/结构错误为Protocol阶段，
可提取的manifest仍由T113完整验证，不能把数据准入错误改成泛化文件错误。
文件根/路径GetFullPath正常化后，每个manifest路径须为规范相对/分隔符路径；
拒绝绝对、驱动器/ADS、反斜线、空/.或..段、尾随空格/点及根外路径。
拒绝数据根自身和其内通向文件的reparse/link节点，先检查再读取，包含真实junction验收；
本接口处理调用期间稳定的本地输入，不宣称防恶意并发替换的OS沙箱边界。

退出0仅当State=Evaluated且每根Status=Success；退出1为其他实际服务结果（含部分/fault/
Unsupported），两者均直接T118.Serialize输出，不额外包装或推断五Pending资格。
退出2为参数/控制协议，退出3为预期文件/路径加载拒绝，退出4为真实T113数据准入拒绝。
服务前格式native-static-file-error-v1，顶层format/stage/error，stage为Argument/Protocol/File/Data。
error固定category/path/line/bytePosition/field/id/detail/otherSource；没有取得的字段显式null。
Data逐成员保存原Category/Path/Line/Field/Id/Detail/OtherSource，bytePosition=null；
OtherSource保留原File全部身份、Line、RawLine、Raw；不伪造服务阶段或输入hash。
JsonException.Path放error.field，文档文件路径放error.path；实际0基LineNumber/
BytePositionInLine直接保留，不与T113原1基line归一，不自造位置。
Argument阶段category=Argument；Protocol为Json/Schema/DuplicateField；File为Path/Io，
Data为原枚举名字。规格和测试须固定这些值，不任意填写相近状态字符串。
仅准确文件读取/路径解析与控制JSON解析边界处理预期异常，不catch服务/数值/任意Exception。

独立回执审查确认T118七文件全部历史/哈希、三current回执及TRX764/764，输出34/34，
原六失败留存；本核定基于正式主线输出，不凭执行树helper或旧聊天建立接口。
独立单包契约审查确认五路径入口、实际Success成员、完整OtherSource及现有DLL/SDK接法，
路径/真实进程/无写回验收和卡/任务图权限一致，无公共接口缺口；不替代T119产物评审。
