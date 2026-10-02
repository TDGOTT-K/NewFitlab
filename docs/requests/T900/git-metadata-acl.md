# T900：已授权工作树 Git 元数据的遗留拒写规则

状态：实际 git-dir 显式授权后的真实暂存与提交已通过；启动参数修复已验证。

## 最小复现与边界

T101 epoch 3 已成功向共享 SQLite 写入消息，但 `git add` 仍不能建立 index.lock。
实际 git-dir 为 `.git/worktrees/T101-1`，不是工作树中的 `.git` 指针文件。
该目录含三组平台能力 SID 的六条显式 Deny；目录、index/HEAD/logs 的所有者及继承正常。
消息 25 使用当前工具进程的 AccessToken 和 GetTokenInformation(TokenRestrictedSids) 只读核验，
真实受限 token 同时包含以下三组能力 SID：

- `S-1-5-21-834059214-3566189352-578002565-3915949720`：本任务工作树已有写授权。
- `S-1-5-21-2969567289-969252287-1355148661-3411736413`：共同 Git 目录已有写授权。
- `S-1-5-21-4068694348-1709297733-3468414244-1315373403`：当前 token 的另一能力 SID。

首组两条拒写已经移除；实际 git add 仍失败，余下四条显式 Deny 精确匹配后两组。
共享父目录授权不能覆盖子目录的显式拒写，继承至 index 的 Deny 也仍存在。
此结论来自 ACL 和真实 token 实测，不意味着提交已通过。官方 Windows 文档取回为 403，
未将其当作已读取的依据。
主控删除剩余四条后，瞬时完整 SDDL 与精确删除结果一致，index 继承拒写消失。
后续工具调用后独立复核看到 2969567289 对应的两条显式 Deny 被重新施加；
去除这两条后其余 SDDL 仍与期望逐字一致，共同 Git 目录未改变。不能持续清除权限来冒充修复。

## 允许路径与决定

仅处理已登记的 `.git/worktrees/T101-1`，先核对实际 git-dir、注册工作树及共同仓库。
保存原完整 SDDL 于 `.git/workboard-runs/T101-3/git-acl-before.sddl`。
仅移除上述三个已核验能力 SID 在精确 git-dir 上的显式 Deny；当前待处理为后两组的四条。
不修改其他 SID、Allow、所有者、组、继承设置或其他目录；子项只接受正常的继承传播。
后两组移除前的完整 SDDL 保存于同一回执目录 git-acl-before-remaining.sddl。
配置仍为 workspace-write 和已授权的共享 Git 目录，不关闭沙箱，不代执行者提交。
真实执行者结束并保留退出回执后才恢复；旧进程停止前不重新认领。
恢复前仅清除精确 git-dir 已核验 SID 的遗留拒写，再由显式 git-dir 参数验证后续工具调用。
epoch 5 首次真实工具调用后新增实际目录能力 SID 的 Modify Allow；之后多次调用的
git-dir/index 均无 Deny，真实暂存、跨调用读取和提交已通过，其他 ACL 项保持原状。
不能把本卡结果泛化为其他目录可写，或保证后续环境永远不出现权限故障。

## 验证与恢复

主控核对前后 ACL 的限定差异；执行者实际添加本卡三个允许文件、提交并回报 HEAD。
再用 scope、review-packet、主线复验和 accept 检查产物，路径及质量门槛不变。
原 SDDL 可用于恢复该精确目录的 ACL；不会删除工作树或覆盖执行者文件。

## 派工参数的有界修复

允许修改 `scripts/workboard/dispatch.py`、`tests/tooling/test_transport.py`、
`docs/COORDINATION.md` 和本卡。launch 在创建或核验原工作树后通过 Git 解析实际 git-dir，
在持久请求记录该路径，并在原 shared_write_dir 之外显式追加该目录的 --add-dir。
不手写 git-dir 路径，不替换共同 Git 目录，不变更沙箱、认证、模型或任务范围。
离线回归使用真实链接工作树核对解析结果、两个授权参数、恢复时目录不变及原回执不改写。
build、dotnet、tooling、handoff 已在主线通过；T101 epoch 5 已验证新参数下的跨调用暂存和提交。
任务整体仍按最终回执、scope、语义评审、当前主线复验及 accept 验收。
