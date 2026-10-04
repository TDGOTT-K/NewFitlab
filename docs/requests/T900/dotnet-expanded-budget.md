# 当前完整回归执行预算

现有main 2137项固定回执dotnet-431e7723d52a实际562.921秒，集成项目原2002项TRX墙钟跨度
534.492秒。T153新增67项后，首次固定600秒verify确实超时，旧terminate又在wait30失败，
未生成result.json；原目录、输出、三TRX及资源失败保持，不追认为成功。

旧子树随后继续完成三TRX10/2069/125，共2204真实Passed、零失败/跳过。集成项目实际跨度
656.665秒，原Architecture/Kernel分别5.190/0.952秒；这证明新规模已越过600，
不把超时后的Passed当固定验收。新增Hull两类跨度182.721与92.968秒，原重类也变慢，
例如NumericHostReference由279.515增至440.728；并行竞争影响明显，不能断言仅新增逻辑耗时。
duration之和重叠，不能相加为墙钟。只读解析脚本在.tools/T153-timeout-audit.py，原文件哈希
及测量定位见evidence/dotnet-expanded-budget-measurement/measurement.json；未重跑数值诊断。

按ACCEPTANCE与COORDINATOR有界工程职责，提前审定当前main及下一新launch完整dotnet900秒。
对实际657秒集成跨度保留约240秒余量，含其它项目/命令开销及已批准有界参考增长；仍有界，
不是产品tick或性能目标的放宽。源集合、命令、三个真实项目、逐位/全部来源与差分、
零警告/失败/跳过、原断言/冻结期望不变。其他suite与等待预算不变，不削减最重测试。

T153/T154/T155已启动请求冻结600，request/身份/原spec与回执不得改写。
T153原失败目录只作真实失败证据，T154原资源拒绝只作未启动，不能冒充Passed。
主控可在候选稳定后从原树用同一run_suite/ValidationSlot及当前900规范执行完整验收，
回执如实保存实际spec900；它按当前main规范审查，不伪装成原launch600已经通过。
执行者不自行改卡/套件或反复试600；完整重验证自动互斥，未取得current完整证据不accept。

主控已用完整OS枚举确认原T153验证root23804、该树dotnet/testhost停止，worker/codex会话仍在；
旧manager23620随后复用为新pwsh，不能据数字PID终止新进程。旧资源/失败不手动覆盖。
T154修复整个子树及命名job身份；sandbox旧PID查询拒绝导致资源保守阻断时，由主控真实shell
执行原树必要验证，不忽略活进程或关闭互斥。普通跨树轻量来源工作仍独立进行。

下一次当前main900完整回执才证明新主线通过；预算决定和TRX诊断不能替代验收。
五Pending、兼容/跨平台/性能、战斗纵切、注册、T201–T205/T110与产品门控保持。
