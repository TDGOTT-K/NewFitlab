# 单次证据目录查询的输入指纹复用

状态：两文件实现和独立语义审查完成；当前完整固定套件结果以 board current 为准。
handoff 固定 60 秒，不能放宽预算。
修复前 handoff 实测 58.493 秒；修复后一次 coordinator 只读计量为 4.334 秒，退出 0。
十二项局部回归已实际通过，不能替代完整 tooling/build/dotnet/handoff。
一次只读协调计量为 45.206 秒：354 次指纹占 44.827 秒，其中四次 catalog 各为 84 回执重算
84 次指纹；当前只有五组输入。问题是按历史回执数重复扫描，不是缺少验收或需要减少断言。

## 允许路径与边界

- scripts/workboard/evidence.py，仅 inspect/catalog 的单次查询指纹复用。
- tests/tooling/test_catalog_memo.py，新建实质失效与独立校验反例。

catalog 每次创建局部输入指纹集合，按当前 suite inputs 精确键复用；不得放在模块、Board、
跨查询对象或磁盘。每份回执的 suite_spec、checks/passed、产物文件和哈希仍逐项核验。
独立 inspect 默认重算；下一次 catalog 必须刷新。run_suite 的 before/after 不共用指纹。
不更改计划、门控、允许路径、证据格式、源码/资产哈希、测试数量或固定超时。

## 必须实际验证

同 inputs 多份真实回执一次扫描，不同 inputs 分开；缓存仅限当前 catalog。
普通源码与明确机读资产增删改后，下一 catalog 及独立 inspect 失效。
即使同一输入指纹复用，某份回执的产物被改、缺失、suite/checks/passed 变化仍独立失效。
run_suite 中途修改输入必须失败，不能因缓存误报 inputs_unchanged。
单文件≤400行、每行≤120；tooling/build/dotnet/handoff current 后才恢复依赖接受。
原通过/失败与工作树保留；固定套件是否达标以实际回执为准。
