# 普通配装只读文件与真实 CLI 出口

仅本地只读计算与初始解释。消费 T169 固定默认 Scope4 Host、T170 完整普通输出，
不复制计算、准入、加载或投影。候选只允许下一层开发，不代表正式接受或完整产品。
五 Pending、保存、部署、MCP/UI、兼容政策、战斗及正式注册门控保持。

## 入口与五路径

EveNativeStaticFiles 新增 RunOrdinary 与 ExplainOrdinaryInitialEvaluation，参数均为五 string，
顺序 manifestPath/dataRoot/bindingPath/requestPath/queriesPath，返回原 EveNativeStaticFileResult。
CLI 新增 native-static-ordinary、native-static-ordinary-explain；原 native-static、
native-static-explain、foundation-demo 保持原行为和完整显式 v1 字节。

五选项 --manifest/--data-root/--binding/--request/--queries 各必填且恰一次，值为明确非空路径。
原 Unknown option./Duplicate option./Missing explicit path./Missing required option.及 field 保持；
顶层未知命令提示只增新命令名称。CLI 仍只引用 Host，无新项目、包、领域 DTO 或通用执行框架。

## 共同冷加载与边界

共享一次参数核验、binding 读取/解析→manifest 路径提取→全部原文件→T113→request 原字节→
queries 原字节及结构解析。不得扫描、联网、截子集、重编码输入或从 manifest 推导 expectedBinding。
FileInputs/FileErrors 不改，完整原身份/OtherSource/null、读取优先和真实 reparse/link 拒绝保持。
外部 FileInputException 窄 catch 结束后，才一次普通 Host 入口和一次对应 T170 Serialize。
解释不先 Evaluate；不重新准入、编图、消费 session、求业务值或排序/重组输出。
内部服务异常不进入文件 catch；调用期间稳定本地输入边界不扩大为抗恶意并发替换沙箱。

request 仅读原字节，结构解析仍由 Host 完成，因此损坏 queries 先于 request 结构错误；
binding、manifest、完整数据与 T113 错误仍先于 request/queries。Host 内实例→charge→application→
planning→graph→qualification→用户结果顺序完全沿原入口。

## 严格 queries-only 控制

顶层只允许必填一次 queries 数组，元素仅 itemId:string、attributeId:Int32、
allowDeclaredDefault:bool，三项必填且唯一。全部位置拒绝未知/重复/null/kind 错误和整数溢出。
顶层 selections 包括 [] 均拒绝 Protocol/Schema、field=$.selections；重复 queries 为
DuplicateField/$.queries；行错误保 $.queries[i].成员，null 行定位整行。
原 Object/Required/Text/Integer/Array/Parse 的 JSON 坐标、Details 与错误优先保持。

最窄抽原 query 数组元素读取为共享私有 helper；普通解析只改变顶层 shape，显式入口仍严格
要求 selections+queries，并保先解析 selections 的原序。不得忽略 selections 或补成空效果。
空数组、有序重复根、负/零属性 ID、空 itemId、256/257 预算等语义交原 Host；文件层不 trim、
排序、去重、补效果、补根或补 default 授权，不加第二套资格。

## 退出码与完整字节

| ExitCode | stdout |
| --- | --- |
| 0 | 实际 State=Evaluated 且每用户根 Success，直接对应 T170 完整 bytes |
| 1 | 其他实际 Host 结果，同一 T170 bytes，包括前置/资格拒绝及用户 partial/fault/Unsupported |
| 2 | 原 Argument/Protocol file-error-v1 完整 bytes |
| 3 | 原 File/Path/Io file-error-v1 完整 bytes |
| 4 | 原 T113 Data file-error-v1 完整 bytes |

先核 State 再访问可空 Evaluation；解释取 Explanation.Evaluation。保原 All 空结果语义，不把空
请求强行成功；warnings 不另改退出，不从有限 IsComplete/PermitsUserReads 推导 full-valid。
stdout 直接写 Output，无 BOM、包装、日志或 newline，正常 stderr 为空。错误仍完整保
format/stage/error、category/path/line/bytePosition/field/id/detail/otherSource；Data 原 1 基行号、
JSON 原 0 基坐标分别保持。OtherSource 含原 file(path/bytes/sha256/gitBlob)/line/rawLine/raw。
request、manifest、data、control 不写回；相对 slash、ADS、驱动/父段/设备别名、根自身及
路径各节点的真实 reparse/link 拒绝保持。每次结果独立拥有 UTF8 byte[]。

## 实际依赖与先验

T169/T170 已有精确集成稳定产物及合法固定 candidate，仅允许 T171 一层开发。
未正式接受上游时 T171 不再发布下层 candidate、不最终 accept；按 consumes 封完整真实 pin，
不读上游在途树。T123 提供现 Files/CLI 接线；T119 提供原 FileInputs/FileProtocol/FileErrors/
fixture/协议；原普通接口由 T146 提供；原准入与完整来源、T168 获批六例及真实 helper 调用链
按各 owner 声明消费，不隐去 Capture/Consumer 或 WeaponCases/HullJson 实际来源。

主控公开入口可达预检位于 .tools/post-host-scope/host-preflight-1/runs/t171-host-reviewed-2。
main91ff694 的自然 gun-missile 原 input SHA40f332ea 实际两模式 Evaluated/Scope4/两完整 tails；
仅 gun chargeTypeId178→210 的输入实际 ChargeRejected/EVE_CHARGE_INCOMPATIBLE，后阶段及用户
发布为 null。两例完整共同数值 bytes 相同，原 manifest/所有文件/完整获批 bundle/运行与源码
前后集合、SHA 和字节保持。Probe 回执 artifacts/probes/7483e8b310254920a12ec05698b2d024，
当前开发 build/test 为 c89c17b/faa09239（202 项）；这只是开卡先验，不是 Files/CLI 实测。
原参数分拆 beb4bbc 和路径正规化 1b0b3d9 失败保持，不追认；未重捕获 T168。

## 实施验收

真实 CLI 从固定 DOTNET_ROOT 启动已构建 Release DLL，不每例 run/build/restore。
两新命令实际 exit/stdout 逐 bytes 比对应普通 Host+T170；独立规则期望沿规格与唯一获批
T168 manifest f66b3e8d1ad5844e4688b5540a33fc72d93e499d7e01bce031e0f96a23a29786，
不由新输出反推，也不要求不存在的旧 CLI 同格式 oracle 或不成立的全 graph 布局等价。
六例四成功/两精确拒绝核原 pair 顺序、flight/reload 先于后 final、最终 56 选/跳、原共同字段/
null/64 位/全部来源、partial、实际读与稀疏解释；不得补库存 trace 或删除既有断言/helper。

核全部 0–5 Host 状态及冷/消费两个 QualificationRejected，用户 partial/fault/Unsupported/
default 未授权/未知/空/重复/257 预算，完整阶段和 Bits/Class 不被文件层丢失；拒绝不发布用户。
全部 schema 反例走 Host 共享路径，有界真实 process 覆盖新两命令 0–4、未知/重复/缺参数、
selections 拒绝。核独立 binding 失配、manifest/全量文件破坏、缺文件、RecordConflict 完整
OtherSource 和加载优先。两普通模式前服务错误 bytes 相同，共用外部错误与旧 Run 逐 bytes 同；
普通 queries-only 与显式 shape 的有意差异不伪称同形兼容。
每新命令核真实 link 拒绝及空格/非 ASCII 路径；整体覆盖根自身 link 与内路径 junction，先核
实际 reparse 属性，创建失败是 blocker，不 skip 或用字符串代替。所有成功/拒绝输入集合及
bytes 前后不变。新增辅助仅本人目录，可复用 FileFixture.Process/Snapshot。

写域取 T171 卡与 metadata 交集，仅 Files 两接线、CLI 两接线、必要新 Ordinary 小 helper/
测试、本人规格/requests。不得改加载/错误 helper、上游业务/输出/容器/内核 API、旧测试/
冻结/项目/锁/build/治理或门控。源码≤400 行/120 列。定向检查后 commit/submit，主控稳定
组合 build/dotnet/handoff 后正式接受；局部输出不代表完整资格、兼容或产品验收。
