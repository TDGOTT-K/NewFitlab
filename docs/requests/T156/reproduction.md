# T156首失败最小复现

生成证据保留在原工作树artifacts/probes目录，不提交、不追认通过。

PowerShell调用未引用`-m:1`与`-p:UseSharedCompilation=false`，board实际argv成为
`-m:`、`1`、`-p:`、`UseSharedCompilation=false`，固定SDK立即MSB1031退出1。
原回执57ca3f0a14c84365b51fb6191a48ea6d，0.344秒，未超时；output.log保持。
修正仅参数引用：`'-m:1' '-p:UseSharedCompilation=false'`，不改SDK/锁/工具/门槛。

引用argv后的第一次真实项目编译12eacc4bb15d4677951eee269279634f，43.907秒退出1，
零警告/未超时，WeaponValidationAssertions.cs使用Wire但缺using NEngine.Core，CS0103。
有因修复仅补原命名空间引用。其后定向实际154/154通过，零失败/跳过，
回执fa6ad331bdec430db5e176999c1669e8，63.297秒；开发回执不冒充固定验收。

源码门控第一次87cee1a70efb4a72bbaa25a5b8959921，0.5秒退出1，未超时；
WeaponSourceBoundaryTests.cs三行超过120字符（原97、195、200），仅拆行修复。
没有放宽源码规则、数值容差、断言、测试执行数或固定套件。

固定交接门控首失败：`python scripts/board.py verify handoff`执行原
`python tools/check_handoff.py`，60秒预算超时；原handoff-914ce4e85449回执duration66.872秒，
exit_code=1、exit_zero=false、not_timed_out=false、inputs_unchanged=true，output.log为0字节。
未观察到具体断言失败，未据空日志推定合同或工具无缺陷；没有自行重跑或增加预算。
问题消息1076由主控1077处理：禁止重跑或改预算/断言/工具，允许提交稳定候选供评审。
主控负责全板handoff原因及当前主线复验，未通过前不宣称完成接受。
生产/测试及原固定定义保持稳定；仅记录失败的文档变化不需要重复build/dotnet。
同树build-47bce16ac475与dotnet-c4752c67d752已独核current=true，后者三TRX为10/2186/125，
2321/2321零失败/跳过，676.451秒。数字后1081Check探针bdb4f888c3c24a7da2d297cc670b83a1通过。
这些通过不能替代失败的handoff或主线集成/接受；原日志/回执留树，不提交生成资产。
