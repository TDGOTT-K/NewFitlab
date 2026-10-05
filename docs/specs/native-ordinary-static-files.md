# 普通配装的只读文件与 CLI

`EveNativeStaticFiles.RunOrdinary` 和 `ExplainOrdinaryInitialEvaluation` 接收五个 string 路径，
顺序为 manifestPath/dataRoot/bindingPath/requestPath/queriesPath，返回原 EveNativeStaticFileResult。
CLI 命令为 native-static-ordinary 和 native-static-ordinary-explain，五选项
--manifest/--data-root/--binding/--request/--queries 必填、恰一次、路径非空。
未知/重复/缺值/缺选项沿原参数 field/detail；顶层未知命令提示包含四个静态命令及 foundation-demo。

四个文件入口共享一次参数检查与冷加载：独立 binding → manifest 路径 → 全部原数据文件 →
T113 准入 → request 原字节 → queries 原字节及结构解析。request 结构留给 Host，因此控制结构
错误先于 request 结构错误；前置文件及 Data 错误仍优先。不扫描、联网、截子集、重编码或写回。
数据根自身与通路每节点的真实 reparse/link 拒绝、规范相对路径/ADS/设备别名限制保持原 FileInputs。
调用期间输入必须稳定；这不是抵抗恶意并发路径替换的文件沙箱。

普通控制顶层严格只有必填一次 queries 数组。每项严格包含必填且唯一的 itemId:string、
attributeId:Int32、allowDeclaredDefault:bool。未知/重复/null/类型错误/整数溢出均沿原协议拒绝。
selections 即使 [] 也为 Schema/$.selections；重复 queries 为 DuplicateField/$.queries。
元素错误定位实际 $.queries[i].成员；null 元素定位整行。普通与显式共用原数组元素解析，
显式仍要求 selections+queries，保先读 selection 的错误顺序。空根/重复/负或零 ID/空 item/预算
交原 Host，不排序、去重、trim、补根、补效果或补 default 授权。

文件异常窄 catch 结束后，普通数值仅一次 EvaluateOrdinary 与一次 EveOrdinaryStaticOutput.Serialize；
解释仅一次 ExplainOrdinaryInitialEvaluation 与一次 EveOrdinaryStaticExplanationOutput.Serialize。
解释不先 Evaluate，不重新准入、构图或求规则值；内部异常不转换为文件错误。
默认 Scope4、完整普通诊断/阶段/来源/null/64 位及稀疏解释沿 T169/T170 原结果保持。

| 退出码 | stdout |
| --- | --- |
| 0 | 实际 State=Evaluated 且每个用户根 Success，对应 T170 完整字节 |
| 1 | 其它实际 Host 结果，同一 T170 完整字节 |
| 2 | 原 Argument/Protocol file-error-v1 |
| 3 | 原 File/Path/Io file-error-v1 |
| 4 | 原 T113 Data file-error-v1 |

先检查 State，再读取可空 Evaluation；解释取 Explanation.Evaluation。沿原 All 语义，
不额外把空根改成成功；warnings 不单独改变退出，不从有限资格推断完整 valid。
错误保持原字段、Data 1 基行号、JSON 0 基坐标、OtherSource 的完整 file/line/rawLine/raw。
stdout 原样写 Output，无 BOM/包装/日志/附加换行，正常 stderr 为空；每调用独立拥有输出 byte[]。
原显式两个命令与 foundation-demo 保持。

新 Files.Ordinary 与 Cli.Ordinary 断言逐字节比较普通 Host+T170，并沿获批 T168 六例独立核
四成功/两首错、pair 顺序、前 flight/reload 早停、最终56选/跳、来源/位值及实际稀疏读取。
旧控制协议与显式冻结断言不修改。前服务共用错误逐字节比旧 Run，两普通模式相同；
queries-only 与显式 shape 的有意差别不称为同形兼容。真实 process 使用固定 DOTNET_ROOT
启动已构建 Release DLL，涵盖退出0–4、参数拒绝、selections 拒绝、真实链接及空格/非 ASCII 路径。

仅本地只读计算与初始解释。开发检查不是正式接受；上游固定 candidate 只允许一层消费。
五 Pending、完整资格/兼容/adapter/lazy、保存/提交/部署、MCP/UI、性能/跨平台、战斗/注册及
T201–T205/T110 的产品门控保持。
