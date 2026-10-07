# 单次catalog的有界真实来源读取

完整handoff仍固定60秒，所有原来源、字段、artifact及current断言保留。
handoff-1bd912824bd7在Windows Job真实60.016秒截止，原日志/失败回执不改。
唯一局部25秒profile读3844不同文件约438.9MB，nt.open占16.565秒；
它证明当次catalog来源串行打开开销，不还原原失败最后frame，也不证明新生产吞吐。

catalog仅本次创建固定四只读线程。原候选发现、machine成员/父链接/reparse/路径准入完成
后提交实际存在的来源文件；caller独占Path→Future，worker只实际read_bytes并计算原SHA。
原候选顺序、MISSING/DIRECTORY、source.files顺序与canonical JSON/SHA保持。
tasks.json解析与SHA来自同一Future字节，只复用本次解析；receipt JSON同样绑定原字节，
解析后释放raw bytes。结束即清所有memo，不能重新打开或使用已结束snapshot。

每次catalog新建snapshot，无磁盘/mtime/跨响应缓存。独立fingerprint/inspect及suite前后
各实际重新读。artifact不使用source Future，每份receipt独立核全部原产物，即使failed/
stale/unknown仍检查。worker读失败原异常传播，不以缺省hash或忽略文件当通过。
不改变source-policy、suite定义、锁/SDK/audit、任务产品权限或冻结捕获身份。
定向保原catalog_memo/handoff_read_reuse/asset_discovery_snapshot全部断言，并加固定
并发上限、唯一Future、JSON同源、生命周期、真实异常及下一响应变化反例；
当前完整tooling/build/handoff通过前不宣称该修复已完成，不用小fixture证明生产加速。
