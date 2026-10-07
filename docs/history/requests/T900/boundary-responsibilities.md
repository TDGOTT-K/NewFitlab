# 六类冻结基线与独立新 EVE 等价的职责

状态：主控按已退出的 T102 实际交付拆分职责；原红色产物仍未集成/接受。
允许修改 docs/tasks/T102.md、T110.md、docs/plan/tasks.json、requirements.json、
phase-contract.json、boundary.md、ARCHITECTURE.md 和 LEDGER 的职责映射；
只澄清施工依赖与正式注册验收的次序，不修改比较器、机制或降低验收标准。

## 当前基础施工

T102 必须完成六类真实冻结 oracle 记录、每类独立命中、固定逐位回归及当前全绿套件。
五类或仅 kinematic ready 都不达标。新鲜续作保留 f5fd5ba 的失败、输入和原回执；
旧执行已返回后由主控 recover，另起同卡新基线，不强行用 changed contract resume。
新执行只接续本人同卡允许产物，可以 cherry-pick 固定 f5fd5ba；不是合并其他任务。
阅读包仅本卡参考记录/直接准入与支付链，移除不需重写的通用运行时正文。
旧材料只读固定 f5fd5ba 的 git blob，不读取旧树可变工作文件；Git 忽略工作树不计入 packet，
其限定旧材料实际 62062 字节，另按最多 65000 字节，加片段 40000 字节，
连同 packet 必须小于 300000。

## 必需未完成等价

T110 保留原要求：六类 oracle 与独立新 EVE adapter 的逐字段逐位差分，含事件序列/故障优先级。
参考记录回归不等于这些差分；不能用 oracle 同时充当两边或在测试里写假的生产机制。
T110 依赖六类基础记录及真实机制实现，当前有明确门控，不授权提前启动。
它负责集成验收，不承担一张卡迁移整个战斗引擎；需要的机制另按目录拆有界卡。

任务图不使 T201～T205 等待尚无处理器的独立等价，再让等价反过来等待它们。
纵切施工仍需共同契约评审及用户后续范围授权；当前门控保留。
正式 runtime_registration_enabled 的共同验收必须含 T110；它通过前不能发布注册或宣称 EVE 等价。
T102 基础交付可供 T106 组织真实参考投影/目录；新引擎差分与 B1/B2 不可运行就明确 blocked。

## 证明与验证

T102 manifest 明示 reference_record_regression/NewEveEquivalence=false，未完成六类时 acceptanceComplete=false。
T110 须提供六类非空成对差分回执、逐根/状态/事件字段 schema、变异反例和 current 固定 suite。
缺失能力留在原 27 项分母；requirements 不改 accepted 状态，T110 只补责任映射。
修改后运行 packet、handoff，复用未变的 build/dotnet；当前证据齐备后逐卡 reaccept 再调度。
