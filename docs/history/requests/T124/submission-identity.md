# T124：提交身份守恒

`Board.submit` 在同一认领事务内检查真实 launch 记录。已保存的 `claim` 与 `command`
标识启动请求；提交必须提供非空字符串 `head`，`commit` 不作为别名。
提交中与原请求同名的字段必须一致，包括任务、代次、基线、工作树、分支、冻结任务和套件、
缓存环境、授权目录、启动命令、提示词及进程身份。缺失字段从原请求保留；新增证据、失败和
结论合并保存。比较保留 JSON 类型区别（例如代次整数 1 不等于布尔 true），一致身份仍使用
原请求值。缺 head 或身份冲突抛出错误，整个 running 行保持不变，可同代次补齐提交。
人工认领没有 launch 请求时沿用原提交行为。

`tests/tooling/test_submission_identity.py` 使用真实 Git 仓库、独立 worktree 与共享 SQLite，
复用既有离线 wrapper 替身，不启动模型进程。固定反例覆盖缺 head、commit 别名、每个原请求
字段冲突、拒绝后的原行与请求文件不变、同代修正、部分和完整一致提交、本人证据及失败保留、
review-packet 定位真实提交、exit 后 poll 读取、精确 cherry-pick 与内容冲突拒绝、人工兼容。

这里不改变 dispatch、worker、poll、集成或证据准入规则。非空 head 只保证提交字段明确；
提交是否真实、范围是否合法、证据是否 current、集成是否逐文件一致仍由既有独立门控核验。

`reference-seal.ps1 -Action seal` 为既有入口生成的 raw/patched 参考记录完整源文件、清单、
导出归档和输出的相对路径、字节数与 SHA-256，回执位于 `.tools/T124-reference-seal.json`。
`-Action check` 只读比较文件集合与逐文件身份；已存在的封存不允许覆盖。
源树中的编译临时 bin/obj 不属于参考源码，实际运行输出单独从参考 bin 完整记录。
