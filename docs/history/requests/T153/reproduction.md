# 原普通应用舰体绑定的复现边界

原CompileWithInstallation在DataBinding通过后一次Validate原Plan，直接保存HullValidation。
普通Rejected继续各层诊断，SourceFault保前缀/fault并早停；Host/charge/准入/图/算术未变。
原二参和四/五/六/七真实构造保持null舰体结果，八参直存引用，Hull=6保旧0–5。

初始材料为T153 packet及ordinary-hull-application-binding。直接相关补读：
普通Skills/Charge/Installation断言、SkillHostSources/SkillSourceAssertions、ApplicationFixture；
理由是复用两Host真实返回容器、原诊断/对象/全来源校验及合成故障控制，不改其公共源码。
冻结JSON只机器消费，不更新期望或重建raw/patched资产。

67项新测试：十八控制×两入口、三映射×两入口、九组合×两入口，及七项边界控制。
HullHostSources核完整文件与逐引用来源；HullValidationAssertions核原Plan/模块/Value/定义/规则
及原64位/排序/模块索引。结构/charge停止与null非法queries、全部后续层、来源故障拒绝前缀、
封闭集合、交错输入、真实七/八构造与fault直引均实际断言。
三完整Analysis对应Hull/状态/技能/安装全诊断；六公开异常保持完整原参考独立回归。
source-pair-before不要求旧公开首异常等于Host首错；目标结构拒绝不使用StoreCarrier生产准入。
mapped-no-dogma的舰体投影取同值mapped-mismatch，原完整SDE_RECORD_MISSING异常独立回归。
完整dotnet保原十二合法完整图/全根逐位及全部原参考断言，不裁测试或字段。

固定SDK10.0.401、原锁/源/audit及工作树两缓存由环境预检回执核查。
数字前首次ReferenceSeal Seal、数字后Check核1081资产；不重写Seal。

```powershell
python scripts/board.py probe --timeout 60 -- python tools/check_source.py
python scripts/board.py probe --timeout 120 --trx -- dotnet test tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj --no-restore -c Release --filter FullyQualifiedName~Host.Static.Ordinary.Hull --logger trx --results-directory {out} -p:UseSharedCompilation=false
python scripts/board.py verify build
python scripts/board.py verify dotnet
pwsh -NoProfile -File docs/requests/T127/ReferenceSeal.ps1 -Mode Check
python scripts/board.py verify handoff
```

首次源码检查失败日志在artifacts/probes/bc3b4e2ead494d89a291722893f0fe7d/output.log：
HullHostTests.cs的sources比较行超过120字符。仅换行修复，断言与内容保持，原日志留存。
首次定向67/67零失败/跳过，回执artifacts/probes/6363f5cdf0794a40a6e0e4d3bccc0c85/result.json；
该开发回执acceptance_evidence=false，不替代固定套件和产品验收。

## 固定完整测试的超时复现

首次`python scripts/board.py verify dotnet`在原600秒预算超时。
board.py:97 → evidence.py:52 → processes.py:20的process.wait(timeout=600)抛TimeoutExpired；
原terminate在processes.py:38的wait(timeout=30)两次同样超时，管理进程exit1。
原evidence/dotnet-b8d42778a84d/output.log及三个TRX保留，result.json未生成，不补造回执。
共同Git的validation/runs/6eaa8293f7ac4ac083314fdca9473451.json记录manager23620、child23804及
orphan_running，结束时间1791138469.6737187；实际进程退出须由主控完整OS核验。
本shell的Get-CimInstance拒绝访问；Get-Process未列23804不能代替完整子树退出证明。

原超时后子树继续返回：Architecture10、Integration2069、Kernel125，共2204/2204实际Passed，
零失败/跳过；Integration报告10m56s。原十二完整图/全根与所有来源断言都保留。
这些迟到TRX不使原600秒超时变成通过，也不补写passed/current或覆盖原失败。
最小复现使用上述原命令及固定SDK/锁/缓存；未重跑或更改预算、工具、卡和断言。
主控问题1030负责残留进程/验证槽处置及有因后续验收；本树只修改允许产物。

完整资格/旧全局首故障/adapter、兼容/性能/跨平台/战斗/正式注册与五Pending保持。
生成evidence、TRX、缓存与Seal只留本树，不纳入源码提交；主控独立识别有效回执并集成/accept。
