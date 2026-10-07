# T900：原生计算解释的只读文件与CLI接入

状态：T121实际4997743精确集成0192333，main958/958及原固定build/handoff通过并accept。
后继T123实际接口及独立预核已核定，按下述有界契约登记、packet与依赖证明后派发。
授权来自static-workflow-scope的只读计算/解释/CLI消费，不解除任何机制或产品门控。

## 实际接口与最小范围

新增EveNativeStaticFiles.ExplainInitialEvaluation(manifestPath,dataRoot,bindingPath,
requestPath,queriesPath)，五string参数，复用现有封闭EveNativeStaticFileResult。
CLI新增native-static-explain，仍只有Host项目引用；五个必填选项与T119完全相同。
Host只调用一次EveNativeStaticExplanation.ExplainInitialEvaluation及一次T121 Serialize，
不先Evaluate、重放、再次构图、推导数值、修改T118/T120/T121或旧测试helper。

允许三个现有接入文件：Host/Static/Files/EveNativeStaticFiles.cs、CLI/Program.cs和
CLI/NativeStatic/NativeStaticCommand.cs；必要小helper仅Host/Static/Files/Explanation/。
新增两组Explanation测试目录、native-explanation-files规格及T123专属requests。
不改现有Files三个加载/协议/错误helper、Admission/Kernel/Dogma/API、项目/包/冻结/台账。

普通Run与新Explain共用一次冷加载及外部准入边界，不能复制五路径解析/检查流程。
可用私有共同核心区分求值/解释，不新造通用执行框架；原加载顺序与错误优先级保持：
binding→manifest路径→全部原数据→T113→配装原请求→queries→对应服务→对应输出。
完整独立binding、原字节、全量数据、规范路径/真实reparse拒绝、严格控制JSON沿T119。
内部服务/数值仍在外部文件异常捕获之外；不扩大catch或把错误映射成成功。

## 输出与退出

退出0：实际State=Evaluated且Explanation.Evaluation每根Success；空根保持原All语义。
退出1：其他实际解释结果，含输入/图拒绝、partial/fault/Unsupported；直接T121完整JSON。
两者均保持原状态、五Pending及事件/槽/真实读取，预计算后缀不能变读取或成功根。
退出2/3/4仍分别为原参数/协议、文件/路径和Data拒绝，原file-error-v1完整字节/位置/来源。
stdout原样写Host字节，无BOM、附加包装、日志或换行；不写输入或自动补选择/默认。
native-static和foundation-demo保持原行为；顶层未知命令提示可列入新命令，其他错误保持。
这不是保存、MCP服务器、网络协议、兼容迁移或完整静态产品资格。

## 正式放行与验收

T123依赖T121的当前mainaccept；对T119的原提交/产物与当前证据精确恢复必要接受证明，
不因旧accept失效而重派施工。正式task图按实际T121 API及有界材料登记，launch核当前证明。
主控/独立有界预核实接入成员/权限/读取包，不能用声明代替T121正式产物。
实际预核无接口阻断；正式读包含原FileInputs/FileProtocol/FileErrors与路径/协议/数据测试，
以及两CLI控制、FileFixture和T121完整输出断言。新路径/link辅助代码仅在本人新测试目录。
退出2/3/4错误须逐byte与原Run一致，参数field/detail保持，不以仅exit相同代替协议兼容。
初始275614B读包超过240000B，失败回执保留；移除不修改的T118内部投影与其旧断言、
底层数据metadata/实例模型及数据规格的重复深读。完整T118输出规格、T121投影及断言、
Service/Explanation/Graph冻结helper、原Files全部helper和路径/协议/数据/CLI控制仍必读。
只消费已接受外部入口，不修改被移除材料；正式packet保持原240000B，不增加预算。

真实Release CLI进程与同一Host解释服务及T121字节逐字段/原位比较；Rifter/Caracal及
实例/选择/根重排，冻结果与实际Apply经现有独立helper验证，完整JSON不只核最终值。
代表性真实进程覆盖0～4、参数/文件/协议/数据优先级、±0/缺值/默认/未知、fault成功
前缀与未读取后缀、Unsupported、输入/图拒绝、空根/无选择、真实非有限及字节无写回。
全部文件/协议/路径反例在Host共同路径核；至少真实新CLI链接拒绝及含空格/非ASCII路径。
不修改旧断言或复制T121数值投影；实际CLI由DOTNET_ROOT启动已构建DLL，不每例build/restore。
复用夹具/Store减少重复成本，不删断言；原build→dotnet→handoff 180/180/60秒，最多两轮有因修复。
正式返回、单包及独立审查、精确串行集成、main必要current验证后accept。
