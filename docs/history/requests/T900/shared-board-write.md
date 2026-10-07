# T900：真实执行者共享 Git 目录写授权

状态：主控已审定的局部连接修复，依据 T101 epoch 1 的真实权限失败。

## 复现与受影响接口

T101 的 `docs/requests/T101/execution-permissions.md` 记录 board message 在 SQLite INSERT 时失败：
`sqlite3.OperationalError: attempt to write a readonly database`。
原始连接记录位于 `.git/workboard-runs/T101-1/`；独立工作树可写，共享 git-common-dir 在工作树外。
影响消息、认领交接和工作树 Git 提交，不涉及引擎或产品 API。

## 路径与决定

允许修改 `scripts/workboard/dispatch.py`、`scripts/board.py`、`tests/tooling/test_transport.py`、
`docs/COORDINATION.md`、`LEDGER.json` 和本卡。
launch 在 workspace-write 下添加 `--add-dir <当前仓库 git-common-dir>`；
路径由 board 已解析的数据库父目录取得并 resolve，不扩大到整个工作区或用户目录。
同时在持久请求中记录 shared_write_dir，模型与认证仍继承配置。
参数语义依据 [官方 CLI reference](https://developers.openai.com/codex/cli/reference)。

恢复入口 `launch --resume` 仅接受 recover 后 released 的认领及旧退出回执；
校验原工作树、分支、共享 Git 目录和基线，取得新代次后复用原工作树与原基线。
新尝试另存请求/日志/退出回执，不覆盖首次证据，不合并主线工具或丢弃执行者草稿。

## 有界验证与恢复

离线真实 launch 流程回归断言附加目录就是本仓库共享 .git，与独立工作树不同。
运行固定 build、dotnet、tooling、handoff；不修改通过阈值，不以替身代替真实权限验证。
保留 epoch 1 的工作树、请求、事件、最终消息和退出回执；确认进程停止后 recover。
后续真实尝试继续同一 T101 范围，验证执行者消息发送、读取主控回复、Git 提交及返回。
完整试运行通过前不启动其他 ready 执行卡。
