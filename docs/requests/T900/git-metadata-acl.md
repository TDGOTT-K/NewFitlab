# T900：已授权工作树 Git 元数据的遗留拒写规则

状态：主控审定的局部环境修复；已核验真实受限 token，真实提交仍须由 T101 执行者验证。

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

## 允许路径与决定

仅处理已登记的 `.git/worktrees/T101-1`，先核对实际 git-dir、注册工作树及共同仓库。
保存原完整 SDDL 于 `.git/workboard-runs/T101-3/git-acl-before.sddl`。
仅移除上述三个已核验能力 SID 在精确 git-dir 上的显式 Deny；当前待处理为后两组的四条。
不修改其他 SID、Allow、所有者、组、继承设置或其他目录；子项只接受正常的继承传播。
后两组移除前的完整 SDDL 保存于同一回执目录 git-acl-before-remaining.sddl。
配置仍为 workspace-write 和已授权的共享 Git 目录，不关闭沙箱，不代执行者提交。
该规则若被后续执行重新施加，应保留失败并改用明确的 git-dir 配置处理，不能声称永久修复。
新派工应核对显式追加实际 worktree git-dir 的 CLI 配置；不能把本卡 ACL 结果泛化为其他目录可写。

## 验证与恢复

主控核对前后 ACL 的限定差异；执行者实际添加本卡三个允许文件、提交并回报 HEAD。
再用 scope、review-packet、主线复验和 accept 检查产物，路径及质量门槛不变。
原 SDDL 可用于恢复该精确目录的 ACL；不会删除工作树或覆盖执行者文件。
