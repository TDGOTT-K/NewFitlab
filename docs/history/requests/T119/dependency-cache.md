# T119 原生 NuGet 审计缓存边界

固定环境为 SDK 10.0.401、现有锁文件及原源；包缓存是工作树 `.tools/nuget-packages`，
HTTP 缓存是共享 Git 目录 `workboard-dependency-http`。执行者不手写 payload 或刷新时间，
不改 TLS、审计、源、锁文件或警告级别。

最小复现：本工作树执行 `python scripts/board.py verify build`。
失败证据 `evidence/build-b4e0983ba254/result.json` 与同目录 output.log 保留在工作树，
不纳入源码提交。9.824 秒，未超时且输入未变；源码门控通过，固定还原报 14 项 NU1900：
获取包漏洞数据时无法加载 `https://api.nuget.org/v3/index.json` 服务索引，未进入源码编译。

主控决定 339 核验了正常账户原生缓存刷新：service_index 为 2026-10-03T13:16:35Z，
vuln_index/base/update 为 13:16:43Z，固定 SDK locked-mode --force 还原真实 exit0。
执行者按主控决定等待局部数字测试结束后的继续通知，避免竞争原 180 秒套件预算。
原 raw/patched 已完整封存，不因此重建或修改参考。
