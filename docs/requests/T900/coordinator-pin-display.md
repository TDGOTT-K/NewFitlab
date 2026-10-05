# 有界主控产物 pin 显示

仅修 coordinator 对外阅读包。真实依赖仍先以全部原 entries 参与 ready/work_options 判断；
不改 states/resolve/snapshot/source/claim/launch/接受/候选一层/hold 或任何产品门控。
原 packet 会重复内联多份完整历史 bundle，每次接手约690k token，超出有界阅读目的。

work_options.construction 保 ready/provisional/全部 reasons，pin 保 provider/kind/head/candidate/
全部声明 paths，仅对外把 entries 替为 entry_count 和 entries_sha256。SHA 为原完整有序
entries 经 json.dumps(ensure_ascii=False,separators=(",",":")) 的 UTF8 SHA256，包含所有
Git mode/type/object/path 和原顺序。无采样、截断、忽略或排序；不是来源或接受/current 证明。
投影建立新字典，不修改调度输入；实际 claim/request 仍封存所有原 entries。
旧外向 entries 读取者使用计数/SHA 或原完整 request；内部 pin schema 不变。

只改 scripts/workboard/coordinator.py 与针对性工具回归。验证大 bundle 输出受界、调度收到
完整原状态、未发生 mutation，gates/current/消息页/游标仍在；首中尾 mode/object/path
改变使 SHA 改变，实际 Git/SQLite launch（只替身模型启动）仍存完整 entries。
全部既有断言保持，定向检查后完整 tooling/handoff；不重复与此无关的数值验收。
