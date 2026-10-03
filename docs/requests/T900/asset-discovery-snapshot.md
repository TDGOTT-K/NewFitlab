# T900：治理查询内资产发现的单次响应复用

状态：T122监督对齐7919b788精确集成76d34e0，main四suite通过，最终独立对齐复审待核，未accept。
原worker74f29ce、094f2c8及两轮全部证据保留且已过期；原树和退出回执完整保留。
T120原数字e197696/handoff-c585408超时保留；当前main923/923通过且T120已实际accept。
原Git候选42edc38两tooling超时保存在独立分支，不在main，不重复候选套件。
T122直接依本工具契约独立施工，depends为空，避免过期handoff修复自身的循环前置。
不改T010当前性/原证据/验收预算；T201～T205/T110、正式注册与产品门控保持。

## 实际最小诊断

只读catalog实测21.953秒。accepted隔离指纹profile44.625秒：18次指纹触发558次
machine_files耗40.428秒、187次Git清单耗17.154秒；重复遍历所有声明是独立治理阻塞。
profile及其诊断wrapper报错不当suite或接受证据，不据此解释全部数字超时。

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

每次复用名称重新核声明路径、名称路径与实际card身份，不缓存准入结果。
同快照先合法发现再换junction，packet/fingerprint/input_stamp须与默认路径一致拒绝。
required=False仍拒绝声明目录变为已有文件、显式文件变为已有目录；保留原
required or target.exists语义。目录声明中的Git跟踪名称变为目录时，原required=False
保留名称并报告MISSING，显式快照也必须保持；required=True仍拒绝。
真实同快照类型切换反例核对默认路径，缺失的原required=False行为保持。

## 停止后监督对齐

停止与exit0已核；主控在原树修正过严required条件并补真实Git反例，保持上述默认语义。
7919b788及持久coordinator-alignment.json明确主控监督对齐，局部12断言真实通过。
原worker74f29ce/身份/回执不覆盖；旧两轮固定证据过期，不重启或第三轮worker套件。
最终完整复审与main原四套件全部当前通过才accept，不用局部断言替代固定验证。
