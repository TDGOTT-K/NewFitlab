# 资格读根与用户根的缓存边界

下一普通安装/资源资格需要与用户查询沿一次构图、一次编译、一次初始状态或解释重放消费，
但不能把额外资格根直接拼到现有用户根前面，以此悄悄改变用户查询的支持范围和故障前缀。
本决定是已实测的共享约束，尚未实现资格根通路；T129/T133继续各自原合同，不追加迁移。

## 实测与来源

evidence/qualified-root-preflight保独立公开API探针：129节点的单赋值链，用户读probe/129。
冻结原DogmaEvaluator冷读该根抛DOGMA_CYCLE/probe/1；先读叶probe/1则成功，值64位为
4607182418800017408。新DogmaProgramCompiler.CompilePrefix冷根为UnsupportedQueryDepth、
StoppedRootIndex=0、零接受根；前缀叶再用户根则两根接受且同位值。
原版把深度及环合用DOGMA_CYCLE，新编译器明确报告能力UnsupportedQueryDepth；不能伪称真环。
这一控制只证明缓存上下文对深度支持的影响，不证明完整配装或任意资格已等价。

主控亲读冻结d45e7547的DogmaGraph.cs101–167，SHA256
4e46675756f66e809feb691443eacdb69d9492d9fa32fc6154fa0c142bed07c9：先查成功缓存，再128守卫。
EveFitting.cs253–257/764–787/816–869，SHA256
e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16：Analyze使用其自身求值器；
EveCompiledFit.cs40–47另建EvaluateBase求值器，SHA256
fb74238c48c53a5aad82392928f95ef3e3f74ca04301b76e3d72bcf68e1ec84b。
不能假设所有用户求值自然继承Analyze资格缓存，或拿全根EvaluateBase当任意冷根资格证明。
当前RootClosure、CompilePrefix、native Query/Explain已亲读；探针加载raw Core与原文件hash相同。

## 后继共享合同

新普通资格通路区分资格读根与用户原序根，保持用户1至256预算、重复拒绝、Query身份及原index。
旧显式和原CompileExpanded入口字节、元数据、查询准备错误、深度/环、数值故障前缀保持。
资格与用户闭包需要独立的成功缓存上下文；可在同一编译过程中分段，累积同一最终程序的键集合。
切到用户段不得用资格段已访问的键绕过用户原128深度判断；也不重新全图验证或构造第二个程序。
各段自身保持原序成功缓存与失败根回滚；Qualification内部根可重用同槽，不能改变用户重复策略。
程序只创建一次状态，或只解释重放一次；相同属性数值/公式/故障沿现有Dogma/Kernel计算一次。
真实资格读根/值/来源/故障有独立类型与索引，不能塞进用户Results或伪造用户FirstFaultIndex。
用户解释Reads的RequestIndex/RootIndex保持原含义；内部编译根偏移不能泄漏成原用户序号。
资格读故障或未支持明确失败，无成功用户求值；规则超限与数据/算术故障分别表达，原来源保持。
旧真实构造签名必须保留，不能用可选附加参数代替旧签名；来源/图身份与额外读根身份各准确绑定。

槽容量与rigSize按原模块/槽序；CPU依次49/48、PG依次15/11，单位及非有限/负值故障按原读取顺序。
只包含这些子检查时，不宣称完整Analyze首故障优先：原硬点、组数量/online/active和calibration
也会求值、影响缓存或在CPU/PG警告之前失败。未移植子项继续可见，不把未知故障默认成功。
实际ordinary Host结果接法在T129主线验收后定型；本决定不冻结其开发草稿API或授予完整Installation。

后继必须保原单段回归，补上述129链分段控制、重叠资格/用户根、段内重排/回滚、256用户预算、
资格fault先于用户但不改原用户index、仅资格根fault/用户fault/后续unsupported，以及求值/解释同位。
已实测普通槽/rig/CPU/PG成功拒绝用原evidence为参考，字段/顺序/64位和全部原断言不放宽。
