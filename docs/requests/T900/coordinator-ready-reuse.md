# T900：同一协调响应的ready查询复用

状态：有界工具修复；保持handoff 60秒和全部断言，失败证据保留。
handoff-74d50225dca7真实61.069秒超时，inputs_unchanged=true；T118不因此派发。
coordinator_packet在execution_enabled=true时两次对相同plan/tasks调用board.ready，
每次重新accepted/catalog及完整身份/资产哈希。响应中的ready与after_start_authorization
此时是同一已授权状态，可在当前单次响应内复用结果，不需要重复扫描。

## 允许路径与不变量

允许scripts/workboard/coordinator.py、tests/tooling/test_coordinator.py及本请求。
仅把已启用执行时的两次相同ready合并为一次；关闭时仍分别计算当前关闭和未来开启结果。
不改Board.ready/accepted、fingerprint/catalog、认领/launch、证据检查、suite定义或预算。
不跨请求缓存，不跳过机器资产、范围、哈希或断言；下一次协调调用必须重新查询真实状态。
输出字段保持同义；它仍是只读状态快照，不代替launch的事务门控。
独立只读审查确认最小diff及真实wraps回归有效，不修改代码或运行重复套件；
只证明语义与回归设计，超时是否解除须由当前main固定回执证明。

## 实际回归与验证

新增回归：开启时真实board.ready只调用一次，两字段内容相等；关闭时真实调用两次，
ready为空但after_start_authorization保留候选；独立调用间认领变化必须使下一响应重新计算。
固定tooling验证上述及全部既有工具断言；scripts变化影响build/dotnet证据，
固定build→dotnet→handoff重新验证当前main。零失败/跳过，原数值及预算不变。
失败保留，最多两轮有因修复后报告；禁止用原超时回执accept或直接重跑至幸运通过。
