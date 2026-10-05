# T159 固定公开参考的复现入口

`Probe.csproj` 直接 ProjectReference 原 integration，Program 直接调用新 MissileFlightCapture.Run。
固定 net10.0/global.json SDK10.0.401；锁依赖树与 T155 Probe一致，无新增包、关闭audit或更换源。
新锁末换行独立，SHA为 dcf2b4f0436a15c0646f7f27b1c9aadb9cec0d7c1629525d75a1ef375d4ea5f8，
不将其冒称原T155锁的原字节身份。

```powershell
python scripts/board.py prepare --project docs/requests/T159/Probe.csproj
python scripts/board.py probe --timeout 120 -- dotnet build docs/requests/T159/Probe.csproj --no-restore -c Release '-m:1' '-p:UseSharedCompilation=false'
python scripts/board.py probe --timeout 120 -- dotnet run --project docs/requests/T159/Probe.csproj --no-build --no-restore -c Release -- .tools/T159-capture/new-run
pwsh -NoProfile -File docs/requests/T159/SaveRuntime.ps1 -Capture .tools/T159-capture/new-run
```

实际运行需由本树环境发现固定SDK，输出新目录存在即拒绝，不覆盖失败或既有捕获。
主控明确审核六份原observed/identity后，`freeze.py --approval <seq>`才机械复制；测试只读比较。
完整验收为 board verify build/dotnet/handoff，180/900/60秒，自动排队，证据保本树不提交。

## 直接依赖补读范围

冻结 EveFitting.cs：172–178、236–264、847–853、866–894、995–1010；
MissileApplication.cs：8–14；EveCompiledFit.cs及EveFittingGraphSnapshot.cs：公开六投影及压缩/身份；
DogmaGraph.cs：1–167，公开值、modifier、trace和求值来源类型；Sde.cs：1–125、263–299。
只为序列化/绑定补读公开模型，完整文件用于SHA；不复制源码计算flight期望。
新侧 EveStaticDataModels.cs：48–116，显式/default及定义/效果来源；
integration项目、Directory.Build配置只读核SDK/包/确定性；T155全部辅助与限定packet为复用基线。
巨大原31文件按机器解析，各定义与 typeDogma occurrence 经准入和来源核查。

原 preflight 与当前 raw/patched 1081完整集合核验回执为 `.tools/T159-reference-checks/before.json`。
原 ReferenceSeal 首次Seal后立即Check；后续只Check，禁止覆盖或重建冻结资产。
保存的最小失败：e72aa70cc6504b86bcd892dc8ef7c451为两处源码超过120字符；
ea081d2a8e464b9ab0e79575a7e63094为PowerShell未引号参数拆分而MSB1031；
2d576d42edd943a5983032de9a770b7b为xUnit2031，改为原predicate重载。
所有回执在 artifacts/probes/ 原目录保留，分析器/断言/门槛保持。

round1/round2完整正式捕获都保原目录，五observed原字节相同，不冻结；round1原工具被重编译覆盖，
没有原runtime副本，不能补新副本冒充旧工具。round2/runtime八份DLL/PDB在任何后续编译前核原
identity逐SHA保存，实际路径与副本长度SHA见runtime/manifest.json。
主控1105要求全部稳定运行辅助SHA及PortablePDB documentchecksum；当前Identity逐源核真实PDB，
无需新包或复制辅助框架，正式round3身份和runtime由其真实编译/capture取得，不能从旧身份拼接。
round3的完整五observed与round1/2逐字节一致，实际identity含10辅助SHA、17Capture及1Probe的
PortablePDB SHA256 checksum；八runtime副本在捕获后立即核原identity保存。
正式原目录为 `.tools/T159-capture/round3`，捕获回执9837657fcf7149ee9b924a54d305c1e7；
原资产数字后独核为 `.tools/T159-reference-checks/after-round3.json`，原1081Check通过。
