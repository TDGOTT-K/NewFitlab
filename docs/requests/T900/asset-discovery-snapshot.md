# T900：治理查询内资产发现的单次响应复用

状态：main数字e197696超180秒，handoff-c585408超60秒；T120未accept。
T122 epoch1已实际launch，基线d5ce4d5、worktree T122-1、wrapper114916；
启动不代表工具修复、门控或产品已经通过。
原Git优化候选42edc38两次tooling超时保存在独立分支，不在main，不重复该候选套件。
本请求针对另一项已测得的明确工具重复工作，拆为独立T122，阅读包163754/170000B；
独立于T120未通过数字，不提升任何验收预算。
首次launch在副作用前拒绝：T010依赖同时要求已过期handoff，而本修复正解决该失败，
形成工具修复的循环前置。T900核定本卡直接依现有实际脚本契约独立施工、depends为空；
不改T010当前性/原证据、不跳过验收，T122仍须原四固定套件与主线验证才能accept。
不解除T201～T205/T110或正式注册门控，未通过T120的后继T121仍不得派发。

## 实际最小诊断

只读catalog分段实测21.953秒；其后错误使用Board上下文协议造成诊断wrapper报错，
没有变更文件或将它当suite证据。单独accepted只提供空evidence以隔离任务指纹成本，
未把其返回状态当接受证据，cProfile实际44.625秒：18次input_stamp、18次fingerprint，
其中558次machine_files耗时40.428秒，187次Git files调用耗时17.154秒。
fingerprint每次都重新遍历整份tasks.json所有machine声明；machine_files重复获取同一
Git文件清单以核身份/别名。这个工具成本随卡数增长，是当前handoff的独立阻塞。
profile不是无插桩墙钟，也不能据此解释数字套件全部超时。

## 最小允许范围

scripts/workboard/model.py、store.py、evidence.py、coordinator.py、tools/check_handoff.py，
新增tests/tooling/test_asset_discovery_snapshot.py、docs/requests/T122/及本请求。
普通执行者仅以上路径；不改已接受测试/其他helper、suite命令/预算、API/数值/冻结或台账。
架构职责由T900核定内部工具接法；不授予Kernel公开API权限。

增加仅在一次明确只读响应中拥有的发现快照：包含同一root的Git名称清单与实际machine
声明发现结果。catalog/accepted/全部packet可在同一响应复用，既有单次catalog输入指纹
memo不变。不能做进程静态、跨响应或跨调用缓存，也不能依赖mtime或持久化通过状态。
每个新独立fingerprint/packet/catalog/accepted默认仍重新发现；不传快照的公开调用语义不变。
内容SHA256、产物哈希、missing、machine声明身份/预算、链接/重解析/别名/逃逸检查全保留。
快照不缓存文件内容哈希或接受状态；各原指纹仍读取真实bytes并按原精确格式输出。
读取期间释放SQLite SELECT规则保留；claim/launch/accept等写入口必须重新核实际状态，
不能从前一次只读响应继承通过，不绕过依赖/gate/路径互斥或execution_enabled。

## 验证与返回

先逐字段比较同一真实临时仓库原默认发现/显式快照的指纹与packet；多个不同scope、
目录与显式ignored machine输入、缺失资产及同mtime变异，下一调用必须真实失效。
链接/重解析/平台别名/跨root快照不能绕过准入；实际添加/删除/配置变更不能跨调用遗漏。
同一响应实际只发现一次清单/每一声明，下一响应重新发现；记录真实Git/字节调用而非
mock一个通过返回。保留全部原106工具断言与旧数值原位，不重建测试后封存资产。
固定tooling→build→dotnet→handoff，原120/180/180/60秒，两轮有因上限。
数字只与其他数字suite错开；仍失败留原回执/最小blocker停止，不提前合入Git候选。
主控单包及独立审查、精确集成、当前main必要验证后accept；不据工具修复报完整产品。

## 缓存命中的实际准入边界

独立预审确认：首次合法发现后改父路径为junction，缓存仅is_file/is_dir会跟随目标，
绕过原link/reparse/escape拒绝。每次复用名称必须重新核声明路径、名称路径与实际card身份；
只复用Git清单/发现名称。新增同一活跃快照先合法发现再换junction的真实反例，
packet/fingerprint/input_stamp均须与默认路径一致拒绝。首轮四suite证据保留，尚未accept；
此明确语义修复只允许第2轮原固定套件，不重建数字后的参考或降低原门槛。
required=False仍拒绝声明目录变为已有文件、显式文件变为已有目录；保留原
required or target.exists语义。目录声明中的Git跟踪名称变为目录时，原required=False
保留名称并报告MISSING，显式快照也必须保持；required=True仍拒绝。
真实同快照类型切换反例核对默认路径，缺失的原required=False行为保持。

## 停止后监督对齐

第二独立复审发现缓存名称检查比原目录声明更严格；T900此前的MISSING禁止表述过宽，
以上精确规则恢复既有默认语义，不改变产品准入。74f29ce及两轮全部证据保留不接受。
已核原wrapper/CLI退出、exit0，主控仅在原T122树修正缓存名称required条件并补真实Git反例。
不重启执行者、不进行第三轮worker固定套件；局部反例实际执行，旧固定回执标明已过期。
监督对齐提交/回执保留原worker HEAD与身份，另明示主控修正HEAD，原回执不覆盖；
主控完整复审最终产物、精确串行集成，并在main按原四套件完整当前验证后才能accept。
