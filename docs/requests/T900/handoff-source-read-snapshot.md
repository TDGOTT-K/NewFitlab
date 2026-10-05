# 交接来源的单次读取快照

T900限定修复model.AssetDiscovery与evidence.catalog的重复来源读取；原60秒失败保留，
不改变套件预算、完整来源范围、产物哈希、依赖pin、候选层数或接受条件。

同一AssetDiscovery仅按完整machine_read声明缓存名称。首次用不含card身份的材料发现，
每个消费者仍核实际card、根/生命周期、路径类型、required、所有父链接及reparse点。
没有缓存准入结果或字节；改变card不能污染另一个消费者。

一次catalog调用的所有套件共用该次实际读取的文件digest，保每份完整输入声明、资产排除、
机器材料与缺失/目录标记及原JSON指纹。digest只存在该次catalog局部，不放入AssetDiscovery、
Board或持久层；下一次catalog即使共享名称快照和mtime也重新读字节。独立fingerprint/inspect、
suite执行前后仍各自重新读取；每份证据产物继续独立核哈希，不共用来源digest。

回归覆盖重叠完整来源、声明顺序、显式资产/排除、ignored机器材料、缺失与跟踪删除，
两次catalog间原size/mtime字节变化、产物篡改、独立指纹，以及不同card双向污染/父junction。
原同mtime、链接、接受/认领/恢复反例保持；定向后按ACCEPTANCE组合验证，不追认诊断为验收。
