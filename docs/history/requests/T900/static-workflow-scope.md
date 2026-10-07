# T900：首批后的有界静态流程施工

状态：用户要求总控在首批完成后继续推进；进入真实静态配装的有界实现与验收。
普通工程问题由主控处理，不再把首批完成或尚无 ready 卡当作整个项目停止条件。

## 当前范围与次序

首条流程为真实静态输入、绑定数据、图准入、新引擎求值和同快照结果解释。
按局部小卡推进；每卡独立评审、主线复验后接受，保留全部原始失败和工作树。

1. T112 将现有真实图接到正式冷查询入口，保留单位、身份和来源，表达部分结果。
2. 主控以另一份有界阅读包拆解原生 request 与固定数据到图的构造，不依赖旧 DLL 执行产品计算。
3. 后续小卡接入 Host、真实原生构图和实际步骤解释；CLI/MCP 复用相同服务结果。

T112 的图快照查询不等于原生配装构图或完整产品。
EffectId、Formula、Origin 等静态来源不等于实际执行 trace。
27 项产品能力仍按各自领域断言验收，不按卡数或测试数推算产品完成率。
运动、战斗纵切 T201～T205、T110 和正式运行注册维持原门控，须另行完成共同契约评审。

## 工程决定与公共接口

主控允许同步 AGENTS.md、ARCHITECTURE.md、docs/START.md、docs/COORDINATOR.md、
T900、LEDGER 与 tasks.json 的当前阶段表述；原因是首批完成后的静态施工已明确进入范围。
仅更新阶段/恢复入口与下一卡，不改热路径、公开 Kernel API、验收门槛或客户未决政策。

第一张卡只新增 `src/NEngine.Admission/Static/` 冷路径 API 与对应集成测试。
复用已准入图编译及新 AttributeState；Admission 已引用 Dogma，不新增项目或依赖方向。
允许新增 StaticSnapshotAdmission、StaticSnapshotBinding、StaticAttributeQuery、
StaticAdmissionResult、AdmittedStaticQuery、StaticQueryResult 及冷元数据/枚举类型。
接口为 Compile(snapshotJson, expectedBinding, orderedQueries) 与已准入对象 Evaluate()。
具体字段依 T112 卡；旧 Kernel API、Dogma 编译/算术和 oracle 源码保持其既有契约。

输入、来源、请求根、数字程序与元数据必须绑定同一份准入文档，拒绝预期身份失配。
已有原生四图只能证明固定数据子集；旧原版与隔离数学参考只用于测试对照。
不把 BaseTraces 或旧引擎结果当作新运行值，不返回默认零掩盖缺失/故障/能力限制。

## 不阻挡纯计算的产品未决项

历史文件/脚本兼容阻挡格式迁移与保存政策；校准超限策略阻挡该候选提交政策。
部署与首要交互工作流阻挡 UI 切换及发布；手动时延和派生剧本精度属于后续运行体验。
上述事项保留客户决定。当前只读计算不制定这些新政策，也不因此暂停独立实现。
安装硬限制与 CPU/PG 可编辑警告、已有来源身份和同版本逐位一致等已确认约束继续有效。

## 固定验收

每卡限定阅读与写入路径、真实输入、差分字段、执行预算及失败退出条件。
零警告、零失败、零跳过，double 保持原始 64 位比较；不放宽差分或绕过 oracle。
主控当前源码证据与精确 worker/main 产物映射成立后才 accept。
