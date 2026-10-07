# T900：T112合法默认字段的局部评审修复

状态：最终候选9bae173已精确集成到main bb2c78b；原树257/257与主线410/410固定断言通过。
五允许文件已对齐ParseItems、metadata和TypedGraphHash的冻结nonrequired默认语义。
最终接受仍要求独立局部复核、当前handoff与board精确映射；旧候选和失败证据保留。

## 范围与决定

主控确认旧T112进程已停止、原树只有任务产物和证据后，亲自完成有界修复；
不启动第三轮宽泛失败重试，不改Kernel/Dogma/API快照/冻结源/套件/容差。
允许原任务的StaticSnapshotWire.cs、StaticSnapshotWireValues.cs、StaticSnapshotWireHash.cs、
StaticSnapshotAdmissionTests.cs和static-query.md；最终worker分支重新提交并复验后再集成。

沿冻结Wire合法省略规则：DogmaItem type/group/category缺省0、online缺省true、overheated缺省false。
显式种类错误或null仍拒绝。Definition.stackable缺省false、DogmaModifier非required值类型缺省0/false；
属性值Value缺省0不擅自接受，本卡保持显式值必需，来源/身份必需和图结构校验不放宽。
核相同metadata、numeric projection与typed hash，不能只令hash通过而返回错误metadata。

## 有界验证

在既有typed默认控制图中移除上述合法默认字段，独立冻结Wire.Parse/Hash确认图身份，
新入口应接受且对应metadata值相同；再将省略字段显式改为null或字符串，验证拒绝。
所有权、四图13051根及原固定断言保持。原失败证据保留，修复后串行完整build/dotnet/handoff。
当前main已采用战斗基础；只集成本静态候选，主线完整验证及精确产物映射后才接受。
