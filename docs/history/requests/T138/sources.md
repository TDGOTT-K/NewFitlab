# 有界来源与验证合同

基线 `169ee0d90f2021a8b9f6ab0f9674ce7c056bcb10`；限定阅读包由 `board packet T138` 给出。
直接补读：StaticDataFixture、NativeGraphFixture、Graph/Qualification四份准入/消费/边界/故障测试，
仅用于复用真实数据准入、同图来源及已有session合同，不修改其实现或断言。
T137 reproduction和expected.json仅作冻结来源及逐位期望，测试不回写。
另补读当前应用CompileCore前65行以核成功/失败对象形成方式；无新机制族。
卡末生产OrdinaryQualification目录文字错误由主控决定726澄清：生产精确路径为
src/NEngine.Admission/NativeFitting/Qualification/，测试路径OrdinaryQualification/；不修改本树卡。

冻结Core提交 `d45e7547f6daba2a9d94707ac30d85b2e60b59c8`。
EveFitting.cs窗口719–735、814–865，SHA256
`e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16`。
直接依赖Fitting/Contracts.cs窗口63–71定义FitIssue与ResourceUsage的字段和派生值；
SHA256 `5e05863acdbef0ffbe30c4eadc479be5967e54ff820b864a6bbb768218ce50eb`。

规则对照：原Slots逐模块容量→rigSize；资源逐根即时单位→全部读完→CPU/PG/calibration值检查。
原Sum为IEnumerable的double selector顺序归约，不能以排序来源重新求和。
ResourceUsage.Remaining为Capacity-Used，WithinCapacity为Used<=Capacity；不新增夹紧或限制。
独立结果明确区分数值/能力失败与槽规则拒绝，后者仍收集资源和警告；失败不发布部分资源行。

初始资产缺失的最小复现：`python tools/oracle_manifest.py check` 和
`pwsh -NoProfile -File tools/oracle-patch.ps1 -Action check -RequireOutputs`，
均因本树 `oracle/raw/ORACLE.json` 不存在失败，board消息721保留原因。
资产由主控按消息722完整复制；首次Seal必须在数值测试之前，之后只Check。
