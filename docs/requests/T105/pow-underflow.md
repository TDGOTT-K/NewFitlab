# Pow 有限下溢边界的双轨差异

固定 SDK 10.0.401、Windows x64、实际补丁 assembly 的最小复现：

```
./docs/requests/T105/pow-underflow.ps1
```

输入为 x=2.0、y=-1075.0；原版调用使用的 Math.Pow 返回位 `0000000000000001`，
十份批准源码中的 DetMath.Pow 返回 `0000000000000000`。两者均有限，相差 1 ULP。
已有 `DetMathTests.PowUnderflowTieRoundsToEven` 明确要求 DetMath 的此结果为 0。

首轮完整套件 `evidence/dotnet-bffec8fd2c60/result.json` 实际执行 169 项，
167 通过、2 失败、0 未执行。数值失败来自本任务额外加入 PowSpecials 的此有限输入，
使用原版/补丁特殊值逐位一致断言；这条不在原 DetMathTests.PowSpecials 数组中。
另一项失败是许可通知原有注释换行与子串断言不匹配，源码原字节及许可没有变化。

主控决定 159（主线 `docs/requests/T900/pow-underflow-classification.md`）核定：
此新增有限样本按已有 ≤1 ULP 规则，不属于既有特殊值集合。
独立回归实际断言原输入位、两输出有限、原版位=1、构建补丁位=0、距离恰 1 ULP；
不删除样本，既有特殊值/非有限/零输入/惩罚表/端点逐位及内核 tie 断言保持。
不修改 ULP 门槛、Kernel、旧 oracle、公开 API 或 DIFF-ALLOWLIST。
探针只提供有限反例，不能替代完整固定套件或批准任何游戏规则差异。
