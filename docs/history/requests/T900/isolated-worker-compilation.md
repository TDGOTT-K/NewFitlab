# 独立工作树编译隔离与冻结资产恢复

状态：主控批准本卡内的局部环境恢复和构建入口修复，不修改冻结源码或验收标准。

## 复现与决定

T104、T107、T109 首次 oracle 构建的 CSC CS2012 拒写各树的 obj DLL；
T102 同形构建成功。各失败目录无 Deny 或只读属性，各任务有不同能力 SID。
固定 SDK 的共享 VBCSCompiler 曾以共同沙箱账户运行；未取得其 token，具体根因尚未证实。
T107、T109 在原树对现有导出显式 UseSharedCompilation=false 后真实编译成功，零警告零错误。
采用每进程编译避免跨工作树共享受限编译进程；不杀共享服务、不删资产、不改 ACL 或沙箱级别。

允许路径：本卡、ne.ps1、tools/build-oracle.ps1、docs/COORDINATION.md、LEDGER.json。
入口 build/test/api/oracle 显式追加 `-p:UseSharedCompilation=false`；其他参数和固定套件不变。
活跃工作树不改冻结任务/套件契约或公共工具；其实际工具进程可设置同名 MSBuild 环境属性。
主控已用固定 SDK 的 -getProperty 核验环境属性实际为 false。

## 不完整 oracle 收尾

独立只读复核已比较三树各 530 个源码 SHA 与主线冻结 manifest，均无缺失、修改、额外源码。
三份 export.tar 均匹配主线冻结归档 SHA-256：
`83ae3c32fcb3df2ded2993e681d3ee59be80f9218dd8e9b74da14f0851a94e3a`。
可在原目录仅重建生成产物，显式 Release、-m:1、RestoreLockedMode=true、UseSharedCompilation=false。
必须实际成功且 Core.dll 存在后，使用既有 oracle_manifest.py write 记录正规 provenance，
再用原 ne.ps1 oracle / manifest check 验证；write 本身不能证明冻结来源。
不删除 raw、不手写 manifest、不覆盖导出。各树 DLL 哈希不同不作逐位模拟等价承诺。

## 依赖审计获取

原生 NuGet HTTP 缓存过期后，四树固定 build/dotnet 均在 NU1900 阶段失败。
主控用正常账户、固定 SDK、原源、锁定模式刷新已有共享缓存；实际 restore 成功。
执行者先核对原生文件新鲜时间再有界复验，保留原失败和实际零测试记录。
不换源/锁、不关闭审计、不改 TLS/警告级别、不手写响应或伪造时间。

## 验证与边界

环境恢复须由真实受限执行者的固定 build/dotnet 结果验证；独立 csc 数值诊断不能替代。
主线修改入口后运行当前 build/dotnet/oracle/handoff，零警告、零失败、零跳过及真实断言。
未通过的执行卡仍 blocked，不据 manifest 或通用测试宣称产品可用。
