# 技能不足与普通资格的公开组合参考

T148已正式接受完整六个单族Analyze/Compile、原序技能诊断及来源；T145已接受弹药/状态/
安装/结构组合。公开参考通路实际可执行。本卡只调查两者组合，先实跑再确认冻结范围，
不从源码或新Host输出猜完整首错，不实现技能adapter或改变普通主路径。

## 十个有界候选

每项重新解析原Rifter请求，先删除skills中的3318，其余技能、装备和原31文件保持，
仅有以下各自额外变化；两个数据控制修改所有重复来源的同一原记录并记录完整原新行。

| 候选 | 额外变化 |
|---|---|
| skill-bad-pair | gun1.chargeTypeId=209 |
| skill-unsupported-pair | typeDogma484的effect34引用isDefault=false，保该引用 |
| skill-state-after | gyro1 active=true、overheated=true，online保持原值 |
| skill-state-before | 上项仅将gyro1移至items首项 |
| skill-occupied | gun2.slotIndex=0 |
| skill-offline-rig | 末尾追加rig1/type31680/slot0/online=false且无charge |
| skill-declaration | dogmaEffects89首modifierInfo的operation=257 |
| skill-adapter | skills末尾追加25718=0，原31文件保持 |
| skill-structure-after | gun1 charge209；gyro1 online=false、active=true |
| skill-structure-before | 上项仅将gyro1移至items首项 |

先核每项真实T113/T114及完整错误/no Plan，不预设八项准入成功、旧Analyze成功或Compile成功。
普通拒绝不执行旧入口；仅末两原数据结构控制明确允许沿T145独立旧store观察Analyze/Compile，
记录IndependentPublicObservation=true及原准入拒绝。这是独立比较，不授予生产绕过。

## 捕获与来源

可复用SkillCapture.Observe/Compile、SkillSources.Project、SkillSourceAssertions.Verify、
ChargeCapture.Control、ChargeProjection.Sources和CalibrationCapture.Options；不改这些工具。
拒绝结构的两项局部公开叶方法接原InstanceFixture.Store，分别新EveFitting，Compile独立调用。
完整Analysis/异常Code/Message/Details/Issues/null、Compile成功及SnapshotPresent、
所有字段集合、Errors/Warnings/数组位置及IEEE64位必须保留；不只冻结Errors投影。

原请求/manifest/subset/sourceManifest、原31文件/原新行/长度/SHA/blob、实际raw-loaded Core
及相关直接源完整SHA独核。成功计划保原diagnostic、RequiredSkills、280 Origin/来源、
pair/状态/安装/声明来源；完整Raw/RawLine留原sources-full，不递归提交重复记录/store。
EffectFixture独立provenance manifest与原身份分开；派生数据标ALTERED CONTROL，不称原样。
捕获每轮新目录拒绝覆盖；先向主控报告实际所有返回/来源再机械冻结，不自算旧期望。
固定比较器破坏反例核漏字段、null、诊断/Dependencies/错误序和值位，必须是真Xunit断言失败。

直接最短源以T148与T145已核窗口并集为基础，可自主有界补读调用链并记录理由/SHA。
另核EveFitting654–661的原25718/1851分支与DogmaDeclarativeModifiers1–16；后者SHA为
5eafda52e033dfd6801c7ea83e5e5be715be296ead14f68530b1e23291ddd13b。
25718/effect1851确存在，当前应用缺该adapter，本卡只观察，不迁移；operation257保整数引用，
实际准入与公开声明故障必须实测。新机制族/真实业务歧义集中报告，不按源顺序承诺首错。

## 写域、窗口与后继

只写独立NativeFitting/SkillHostReference目录、native-skill-host-reference规格与requests/T149。
依赖T148和T145的真实参考，不依赖T146生产API/草稿；三者写路径独立，轻量实现并行。
当前main完整验证、T146数字窗口及本卡Probe/完整验证错峰，首次数字须主控明确放行。
原check、数字前首次1081Seal与数字后Check、固定SDK/原锁/源/audit、零警告/失败/跳过保持。
缺资产由主控完整无覆盖复制；不重建封存、关NuGet审计或覆盖失败，最多两轮有因修复。

后继技能消费只沿原InstancePlan.Diagnostics，不重算技能；生产firstError位置待完整组合实测。
本参考不接Host、修改Application/公开API/公共夹具/旧期望/台账/门控，不决定完整首故障或产品政策。
五Pending、完整技能adapter/安装/动作/资源、兼容、战斗、正式注册、性能及产品门控保持。
