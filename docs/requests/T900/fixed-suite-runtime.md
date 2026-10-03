# T900：固定数字套件超时的有界诊断

状态：T120第2轮dotnet-b88581407b67实际923/923、零失败/跳过、输入未变，
但185.764秒超过原180秒，因此失败，不能接受。原回执与工作树完整保留。
执行者停止重复数字验证；修复上限不因全断言通过而自动重置。
候选Git工具修复已独立审查，但固定tooling两轮均超时（122.260/121.701秒），
未生成完整报告；不能合入main或声称修复已验收。候选代码与失败证据保存到
codex/t900-fixed-suite-runtime分支，主线保留此前已验证工具，不再重复该候选套件。
T120语义单包/十文件独立评审通过，仍须实际当前主线固定验证才可接受。

## 诊断范围与边界

授权来自T900局部工具职责；先只读现有TRX/回执和实际慢路径，不重复套件。
定向读取tests/NEngine.Integration.Tests/OraclePatch/OraclePatchTests.cs、其直接helper，
tools/oracle-patch.ps1、tools/build-patched-oracle.ps1、tools/oracle_manifest.py及
docs/requests/T105/oracle_patch.py中实际调用链，必要时查看固定冻结清单结构。
不得修改冻结、原断言/夹具/期望、suite命令/预算、API、数值实现或源审计级别。
不提前重建worker原封存参考，不将超时回执改为通过，不以未变代码重跑碰运气。

实际T120新增33项解释用例耗时总和8.960秒、最大0.823秒；原有
RepeatedPatchAndBuildCheckTheWholeSetAndKeepIdenticalManifest单例66.647秒。
测试可能并行，单例耗时之和不能作为套件实际墙钟或直接归因。
比较同环境主线/worker先前回执、明确重复工作与可安全复用范围，证明仍核原完整资产。

## 后续条件

只有找到具体工程原因才增补最小修复路径、真实回归与独立审查，再作有限验证。
保留原全部断言与逐位检查，下一调用仍核内容变化，不能跨调用信任mtime或缓存通过状态。
无可证明的修复则保存blocker与周期检查，继续真正独立且已授权的工作。
T201～T205/T110、正式注册、大规模迁移与产品门控不变。

## 实际慢路径与最小修复范围

同三份原TRX中，主线148.425秒、worker首轮160.282秒、第2轮185.764秒；
原OraclePatchTests单例总和分别99.768/112.517/133.761秒。不能将机器变慢归因新算术。
主控在确认数字进程停止后，对现有封存资产仅做一次Python调用链profile，不重建参考：
完整check实际5.007秒，其中plan3.571秒、25个顺序子进程3.540秒。
每次plan重复12个独立git log和12个独立rev-parse，以及一个真实Roslyn调用。

局部修复限定docs/requests/T105/oracle_patch.py和新增
tests/tooling/test_oracle_git_sources.py；保留原每路径git log命令/参数/简化语义，
最多4个独立只读log并行，按输入顺序取结果。12个rev-parse使用Git原批量参数一次读取，
仍逐项校验原Git blob、完整SHA256/授权字节及固定hyperbolic身份。
不缓存提交/blob/通过状态，不改语法工具或编译、不删任何frozen/check及前后资产核验。
单一调用期间无外部输入变更的原合同不变；worker旧工具/回执保持原位。

回归使用真实临时Git仓库：各路径不同/共享提交、hyperbolic固定身份、多路径顺序、
变更下一调用重新取得提交、错误git结果确定失败；调用数量与最大并发有界。
另用现有12授权源比较修复前精确身份，并检查生成manifest与原封存完全相同。
独立审查及固定tooling；修改工具属于数字输入，必须重新固定build→dotnet→handoff，
两轮有因上限，若仍预算失败保留新回执与blocker，不无限重复。

固定tooling-4868fe6b76da首轮122.260秒超原120秒，输入未变，未生成完整报告；
原进程已退出。此前106项为92.924秒，新4项独立实测7.450秒，但不能相加冒充墙钟。
第2轮只再减少真实临时仓库fixture初始化的冗余进程：允许tests/tooling/support.py
在git init生成的配置末尾写原同值[user]配置，替换每测试的两次git config进程；
仍真实git init/add/commit、原文件与实际Board/双连接/工作树测试完整执行。
配置只在测试自有TemporaryDirectory内，不能写全局Git或正式仓库。
新增回归实际核本地name/email与初始commit author，既有全部断言与count要求不变。
其他生产工具、suite命令/预算、测试用例及失败检查均不改；本轮若仍失败停止复跑。
