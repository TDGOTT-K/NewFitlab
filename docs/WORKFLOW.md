# 验证与环境操作入口

本页和workflow-throughput请求替代旧卡的人工数字窗口限制；用户已明确恢复自动模型派工。

## 开发不排人工审批

不同工作树的定向测试、小编译、只读Probe可并行。每个命令最多120秒；同树执行工具锁避免
共享bin/obj竞争。代码修复、读取和准备夹具不占验证槽。不得将全套测试伪装成轻量命令。

```powershell
python scripts/board.py probe --timeout 60 -- python tools/check_source.py
python scripts/board.py probe --trx -- dotnet test tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj --no-restore -c Release --filter FullyQualifiedName~目标测试 --logger trx --results-directory {out} -p:UseSharedCompilation=false
```

参数在`--`后按独立argv传递，不通过shell执行；含空格的参数按当前shell正常引号。
`{out}`由工具展开为本次独立目录。回执和日志在artifacts/probes/，明确acceptance_evidence=false。
--trx要求至少一项测试实际执行、全通过、零跳过；漏TRX/零测试不能通过。
轻量回执只帮助开发，不替代卡内固定suite和来源/数值差分验收。

## 完整验收自动等待

`python scripts/board.py verify dotnet`等原命令保持不变。build/dotnet/tooling取得共同Git目录的
重验证槽，handoff/oracle检查走轻量通道。先取得本树锁再取得重槽，跨树轻量任务不被重槽阻塞。
默认最多等待900秒，等待不计入执行套件超时。Ctrl+C可取消等待；进程退出由OS释放锁。
`python scripts/board.py validation-status`与coordinator显示running/waiting、任务名、工作树及等待资源。
工具不自动重跑失败。强行杀死管理进程留下活跃子进程时，下一执行明确拒绝；核实原进程后恢复。
这是资源互斥，不是产品许可。只绕过board直接运行完整套件会丢失排队保护，不得这样抢窗口。

## 派工前环境预检

launch在创建模型进程前自动检查global.json的SDK、原生locked NuGet restore和raw/patched参考。
缺参考时从主工作区按现有manifest复制并逐文件哈希校验；已有不一致时阻止启动，不覆盖/重建。
原始及补丁manifest关系、完整源/输出集合均校验。复制使用暂存目录，失败保留，不发布半成品。
每个工作树有自己的.tools/nuget-packages和.tools/nuget-http；不刷新用户全局缓存或手改审计时间。
失败保留preflight/result.json、restore.log、request和非模型exit回执，认领为blocked且model_started=false。

已有工作树可自行运行`python scripts/board.py prepare`。首次成功写入.tools/environment/current.json，
记录SDK、锁文件与参考hash；后续prepare/probe不得悄悄重封存变化的参考。
新建Probe项目必须有审定的锁文件，再运行`board prepare --project docs/requests/T编号/Probe.csproj`。
这不创建模型会话，不要求主控代为复制或预热。新项目还原失败按真实原因局部处理，不关闭audit/TLS。
SDK自动发现失败才设置NENGINE_DOTNET_ROOT或安装固定SDK；原资产不存在/污染由主控处理，不能伪造。
已有旧launch请求不改写环境/身份，显式prepare后的本地命令使用新回执。

## 主控只处理真实阻塞

coordinator.work_options含runnable_candidates、互不冲突的parallel_batch、available_slots、hard_waits。
暂停时parallel_batch为空，但parallel_after_resume说明恢复后可运行的组。它不授予恢复许可。
依赖输出缺失与证据过期分开，路径冲突列具体任务；ongoing提示评审返回、故障恢复或继续工作。
纯数字资源等待看validation_activity，不新增消息审批；准备失败看真实preflight回执。
主控仍负责公共接口、产品取舍、集成和accept，不再逐次批准定向编译/测试/正常预热。
