# 炸弹和真实跃迁输入的来源边界

本卡接续固定本人产物f5fd5ba中的输入、投影、生成器及测试；输入来源和SHA由manifest绑定。
早期有界声明包由决定71/85/99/101/109支撑，其原始细节由固定Git版本保存。
新鲜卡的正文边界见fixture-reading.md；不把这些旧授权扩大为当前任意helper补读。

卡内WarpEntry.Sample显示：真实入口需要NativeMotionGraph及属性4/70/104，不能
仅用KinematicReady结果冒充已支付/已离场。炸弹Body输入也由卡内Simulation委托BombSystem处理。
既有输入声明来源（路径均相对oracle/raw/src/src/NEngine.Core，非当前追加阅读许可）：

- `Bombs.cs`：BombSettings/BombState声明及Damage中过滤存活、HP、Status的条件，最多3000字节。
- `NativeMotionGraph.cs`：NativeMotionBinding输入声明及Query所需根属性/绑定条件，最多4500字节。
- `Dogma/DogmaGraph.cs`：DogmaGraph/DogmaItem/DogmaModifier输入及常量属性声明，最多2500字节。

本卡仅按主控整体核验的七项修正补全受控跃迁图，显式1281=1及1538=0，保留其他值。
冻结图明确controlled-fixture-no-SDE；固定记录必须实际命中支付/离场及费用/资源/资格。
不实现Rules.Eve、不变更公开API、门控或冻结源，不以手写期望公式代替oracle。
