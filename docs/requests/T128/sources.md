# T128 有界来源与复验

初始读包由 `board packet T128` 给出，132898/220000 bytes；卡、tasks.json 的允许路径取交集。
LEDGER 的 native_declarative/effect_application_survey、START、客户沟通规范用于恢复职责和边界。
不读取/移植旧 T126 候选生产实现，不修改公共图、内核、Host、任务卡或门控。

## 直接依赖补读

- `tests/.../NativeFitting/Effects/Declarative/EffectFixture.cs`：真实数据与实例控制、独立冻结 Store。
- `src/.../NativeFitting/Instances/EveFitInstanceBuilder.cs:1–150` 与
  `Input/EveFitInput.cs` 的状态校验定位：pilot无声明、模块/弹药状态、派生技能、上游拒绝。
- `src/.../NativeFitting/Graph/EveNativeGraphAdmission.cs`、`EveNativeGraphModels.cs`、
  `EveNativeQuery.cs:1–100`：CompileExpanded 的相同Plan身份、原对象消费、查询边界。
- `ne.ps1`、Integration.Tests.csproj、tools/build-oracle.ps1、build-patched-oracle.ps1、
  oracle-patch.ps1、T105/oracle_patch.py:156–238：固定SDK/锁和只生成一次的参考封存。
- `docs/requests/T125/source_identity.py`：载体、原始窗口、Git blob/SHA逐字节核实。

冻结正文只来自卡内 EveFitting 447–692/1033 载体与 dispatch-sources.txt 的已有窗口；
JumpPortal ReviewedEffect/Modifier 是该既有窗口中的特殊签名，不是额外机制族。
源 SHA/blob/窗口身份由 T900 native-application-sources/manifest.json 及 T125 四份窗口 manifest 绑定。
测试反射调用既有冻结 ReviewedEffect 是对公开静态签名方法的测试访问，不绕过完整 Compile 门控。

## 复验与限制

先 raw 再 patched，1081项源/manifest/output资产预封存于 `.tools/T128-reference-seal.json`。
`python docs/requests/T128/reference_identity.py check` 检查当前全部资产与预封存逐项一致。
数字验证后不重建任何参考；完整套件由 `board verify build`、`dotnet`、`handoff` 保存。
原生成证据及定向 TRX 留在本工作树，不进入源码提交。

定向原失败 `.tools/T128-targeted`：通用 LocationRequiredSkillModifier 控制误用了
skill3319/target37，从而命中冻结 payload 特殊签名拒绝。最小复现为 effect9000、
shipID/LocationRequiredSkillModifier、from547/target37/skill3319/op6，经真双Compile后应用。
T115正确返回 DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED；通用正例改用非payload目标192，
原失败保留；特殊签名规则/容差未改变。

初次 patched apply 在 raw成功之后因进程仅信任旧仓库而 Git ownership 拒绝；
按主控507用两条精确 safe.directory（旧源仓库与本任务树），未改全局或用通配符。
参考数字前完成有因构建与封存；此环境失败记录在连接原始工具日志。
