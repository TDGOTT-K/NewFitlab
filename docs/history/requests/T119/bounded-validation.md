# T119 有界测试夹具与预算

最小复现是本工作树 `python scripts/board.py verify dotnet`，失败原回执为
`evidence/dotnet-a2e7c53ba204/result.json`、output.log 和三份 TRX；原输入未变。
852 总例、842 通过、10 失败、0 跳过，189.405 秒，180 秒预算失败。

十处失败由新增夹具造成：三个 JSON 位置测试要求精确异常类，但实际解析器抛出
JsonException 的 JsonReaderException 派生类；四个真实配装错误地要求实例属性源必然重复；
一个缺文件测试未正常化 Windows 路径分隔符；一个空根测试写 Queries 而实际为 Budget；
一个 partial 夹具向同一根同时传不同默认权限，原图准入先拒绝重复根。

位置断言对实际解析异常的 Path、0 基 LineNumber、BytePositionInLine 和 Message 完整比较。
空根仍对实际服务全字节；partial 使用不同 item 根保留默认授权/未授权、±0、缺值与未知状态。
真实全部来源检查覆盖定义。控制夹具添加相等原记录，经公开 T113 准入及真实 CLI 输出，
原序 File 身份/Line 对照 OutputAssertions 全字段断言，不删除多来源覆盖。

原 TRX 中现有 OraclePatch 重复构建 63.464 秒，all-skills snapshot 21.071 秒。
新增文件测试在一个集合串行，未改控制数据和真实冻结 store 复用，避免并发 IO 争用；
不修改旧 helper、固定套件、180 秒预算、容差或冻结参考。主控决定 345 核准第 2 轮有因修复，
修复后仍按 build → dotnet → handoff 串行；失败保留最小 blocker，不无限重试。
