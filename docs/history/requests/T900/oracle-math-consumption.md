# T105：独立补丁 oracle 的数学消费边界

状态：主控批准，T108/T109/T111 已主线接受；T105 以更新卡新鲜续作。
十份源码身份保持，两份新增消费及完整资格见 hyperbolic-oracle-consumption.md。
只处理隔离冻结副本的机械数学替换，不修改默认原版 oracle 或 Kernel 公开 API。

## 消费方式与来源

将下列十份纯数学源码原字节纳入 patched Core 同一 assembly 独立编译。
保留 internal Sin/Cos/Atan2/Acos/Atan，原 Core 调用用完整限定名；无新 Kernel DLL 运行依赖。
不得复制 CompiledSampleKey 或任何运行状态/游戏模块；不编辑这些已接受源码。
路径相对 `src/NEngine.Kernel/Determinism/`，SHA256 为当前批准的原字节身份：

| 文件 | SHA256 |
|---|---|
| DetMath.cs | 04fa0c52053b7ff96b81af695bb409faa5fa7554d10d97557026dbdec0fe408f |
| DetMath.Exp.cs | c2ac375dcf9226afc9c2bd7ca7a002f3ff73d3695ff92b076e91c2e3e72b89eb |
| DetMath.Log.cs | 84f273f45431f46759a8d37cbc49c1ef0ba53573abc65547d21f6bda507e2cb0 |
| DetMath.Pow.cs | e537e07cc97b2ef0541fc110b94edf8c0ccf49baeb5dbe7f035536a8693488f2 |
| StackingPenalty.cs | b62d571bc8873aad52da6e3d4b760742c65de03c87d1ff72cf8070cffefb8901 |
| InverseTrig/DetMath.InverseTrig.cs | e6050e0055a9c610fecdae7739f9d36baa91140ffc6fbf8baaa3d88c9adf762a |
| Reduction/ArgumentReduction.Constants.cs | 9d05799a048d17f9b84c89be18f20ece05b376c7fe5b11cff71ed4640747a46b |
| Reduction/ArgumentReduction.cs | 9d9792ea8a78b35b2c7d76cf07a03bbd8807958c102bfc604f7415613c45d168 |
| Reduction/ArgumentReduction.Large.cs | 26b4049abc09793ccc5ad74c59170b3aade142fbb11a79fda46f93c26a10a7a9 |
| Trigonometry/DetMath.Trig.cs | 0d1dacf343b6f86ac31aa66aee9644dd082f6e31649d968674ccdc8e7b6429e8 |

每份复制物保留许可、相对路径、bytes、SHA 和来源 commit/blob。补丁前检查原版完整 provenance，
补丁后记录每处旧/新源码 SHA、替换位置/计数、复制来源、产物 SHA 和 detMathPatched=true。
幂等再运行必须核整个已补丁集合；错误/混合/污染源拒绝，不能以文件已存在即成功。

## 替换范围

可对冻结 Core 的 C# 做机器词法清点，只输出 path/line/Math 方法 token 和计数，不通读正文。
机械替换仅限已实现且签名兼容的 Exp/Log/Pow/Sin/Cos/Atan2/Acos/Atan 调用。
需要核其他文件时先报最小语句/局部声明片段，新增正文不自动纳入原包。
发现 Tan、不同重载或不能机械替换的分支时明确 remaining/blocker，不以近似函数代替。
Attributes.StackingPenalty 保留 rank<0 的原错误，返回式改用固定 ForRank(rank) 表，
该表必须与原版逐位相等；不得重新以 fdlibm 计算惩罚值。
原运算结合、求值/故障次序和游戏资格不变，不修改冻结机制行为或添加差分豁免。

## 阅读与验收

卡内追加数学三份规格及现有 TrigTests/InverseTrigTests/DetMathTests，原包 159495 字节，
加材料后的 packet 必须仍小于 300000 字节。只读这些固定样本，不扩大样本到无限随机验证。
实际固定测试要调用构建的 patched assembly 与原版，验证惩罚位、端点/非有限位和普通值 ≤1 ULP。
原始与补丁身份分开，默认消费者继续用原版；ULP 数学通过不是完整 EVE 游戏等价。
拒错源、重复运行、原版未变和许可/来源均须有实际断言，完整 build/dotnet/handoff current 后才可交接。
不宣称 Tan、Linux/跨机器、EVE 消费或产品能力已完成，不解除迁移/注册门控。
