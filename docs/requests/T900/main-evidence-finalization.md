# main固定数值回执收尾故障

原evidence/dotnet-6f3396f67265保留output.log及三TRX。实际固定ne.ps1 test退出0，
TRX为10/1906/125共2041全部Passed，零失败/跳过；board外层最终指纹阶段退出1，
尚未生成result.json，不能作为正式current证据或追认为验收通过。

主控在数值窗口中补T151任务图时，误将NativeFitting/SkillReference与SkillHostReference
冻结JSON声明为machine_read。该字段只允许tests/fixtures或含Fixtures的测试夹具路径；
收尾fingerprint加载新声明，确定报错：
`machine material must be in a test fixture directory: tests/NEngine.Integration.Tests/NativeFitting/SkillReference/original.json`。

修复只删错误machine_read声明，初始机器读包仍是原31夹具/原Rifter请求，冻结整对象通过
卡中明确的目录有界机器解析消费；不移动/修改冻结数据，不改工具限制、测试断言或套件。
packet T151已通过181363/190000字节、机器6225171字节，无缺失；最终尺寸以board为准。
原数值日志保留，只在治理声明定稿且旧验证进程实际结束后补一次固定dotnet及原Seal Check，
不能手工补造result.json或反复无因运行。build已通过且输入未变可复用，handoff在治理定稿后运行。
