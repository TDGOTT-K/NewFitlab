# handoff 固定时间上限阻塞

固定复现命令：

```
python scripts/board.py verify handoff
```

固定套件上限 60 秒，源码/套件/门控没有修改。
`evidence/handoff-d0d220aa4e94/result.json` 为停止本执行者其他验收后的单次串行复验：
耗时 62.265 秒、exit_zero=true、inputs_unchanged=true、not_timed_out=false、passed=false。
此前与 dotnet 验收重叠的 `handoff-58ecd73fc2f7` 耗时 66.157 秒，也必须保留为失败。
串行复验没有解决计时失败，不能将其归因于已证实的单一并发根因。

已有 `handoff-de394817ad0e` 耗时 57.899 秒，但后续数值分类回归和相关文档变化使其
source_changed，不能复用作当前交接验收。没有再重试以碰运气，也没有提高上限。
原 result/log 全部留在工作树，交由主控检查固定检查器或连接环境。

独立构建 `build-bd25d79c6500` 已通过，数值 `dotnet-cbb7ca97fbaa` 实际 170/170 通过，
零失败、零跳过；这两项不能替代 handoff 时间关口。
Asinh 缺口仍按决定 153 保留 blocking_remaining 和 usableAsDifferentialReference=false，
完整参考接受必须等待 T111 的主控批准消费补包及当前三套件通过。
