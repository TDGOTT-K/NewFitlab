# 准备失败证据位置

主控消息554批准恢复性归档，未修改任务套件或验收门槛。
工作树根为 `D:/AI/Workspaces/NewFitlab/.worktrees/T132-1`。
原目录 `evidence/oracle-ba44c0a717b9`，现目录
`artifacts/T132-preparation/oracle-ba44c0a717b9`；两者绝对路径均在本树内，目标原先不存在。
实际使用 PowerShell `Move-Item -LiteralPath`，完整目录移动，未覆盖或删除证据。

| 文件 | 字节 | 归档前后相同 SHA256 |
|---|---:|---|
| output.log | 984 | 31c6e964ecd1f599b8c151b7342a1ddbf53e21b488880e20f34bee02488e397d |
| result.json | 1577 | 6acfc9560b586b7e282f20e5a942c2ec5862306a574e3cc8dd62075852b03435 |

最小复现：没有 `oracle/raw/ORACLE.json` 的新树直接运行 `python scripts/board.py verify oracle`，
检查因 FileNotFoundError 失败。该命令只验证，不生成 oracle；应先使用固定 `ne.ps1 oracle` 预封存。
该失败不追认为通过。原 scope 失败原因是 oracle 不属于 T132 声明套件，故该生成回执列为越界。
原失败 scope 保存在 `artifacts/T132-preparation/scope-before.json`，
逐文件移动核验保存在同目录 `archive-identity.json`；这些生成文件不纳入源码提交。

独立定向首次控制失败 TRX 保存在 `artifacts/tests/115902d9d65e48a68c501dd8d6c403fb`。
可复现输入为合成非武器 type20 携带 BasicRequest 的默认 chargeTypeId=30，
冻结 Analyze 在 EveFitting.cs376 的武器资格检查拒绝，无法取得状态错误列表。
状态控制使用无弹药的输入；真实 T127 请求与全部差分断言保留，主控决定550认可该边界。
