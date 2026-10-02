# 固定验收环境与失败复现

本工作树实际 `NUGET_PACKAGES` 为 `.tools/nuget-packages`，实际 `NUGET_HTTP_CACHE_PATH`
为 `D:/AI/Workspaces/NewFitlab/.git/workboard-dependency-http`。固定 SDK 为 10.0.401，锁文件未修改。

正式命令保持`python scripts/board.py verify build/dotnet/handoff`，按主控授权仅在
命令进程设置UseSharedCompilation=false；不改变固定SDK、锁、包源、TLS、审计和警告门槛。
共享原生HTTP缓存的service_index/vuln_index/base/update四文件实际UTC时间为
2026-10-02T09:10:45～46Z，已在验收工具shell核对。缓存维护由主控处理，执行者不手写响应或时间。

`./ne.ps1 oracle` 已通过：530 源文件、冻结提交 d45e7547、未经 DetMath 修改，0 警告、0 错误。
旧源所有权被Git拒绝时，按主控决定37在命令进程保留已有GIT_CONFIG_COUNT并精确追加
`safe.directory=D:/AI/GPT6/N号引擎-维护-0.201-r45` 后成功，未修改全局 Git 配置。

NU1900的原始失败回执保留在`evidence/build-727b123cc8ec/`和
`evidence/dotnet-4ae066abe4ea/`。其最小复现是原固定命令在原生缓存过期且服务索引不可达时运行；
错误为无法加载`https://api.nuget.org/v3/index.json`的漏洞数据，14个还原错误，实际0测试。
这些失败不能当作通过，也不通过关闭审计规避。主控正常刷新后已有通过构建回执；
最终有效性以board的源指纹与current判定为准。

跃迁的独立最小复现见`warp-root-repro.md`；其准入异常及缺失固定记录在
`evidence/dotnet-73c6bfe92f04/`的output.log/TRX有真实故障和栈。
重复执行固定dotnet也会触发这两条未删除的断言，不能用筛掉跃迁的子集替代完整通过。
参考记录回归仍不等于六类oracle／独立新EVE adapter领域差分；注册门控保持关闭。

隔离源锚点和位保存诊断资产保留在`.tools/t102-contract-probe/`，不是正式SDK目标下的
current验收证据。正式断言由原固定.NET10套件执行，不保留与当前测试脱节的诊断编译入口。
