# 炸弹和真实跃迁输入的批准片段

决定71已允许有界输入声明。当前实际显示 Model片段约7835字节、WarpEntry片段3446字节，
Simulation.WarpEntry两个方法3662字节、Integration项目1277字节；原包267505字节。
无需通读Model，拟将其批准上限从19000收窄至10000字节。

已获准的 WarpEntry.Sample 显示：真实入口需要NativeMotionGraph及属性4/70/104，不能
仅用KinematicReady结果冒充已支付/已离场。炸弹Body输入也由卡内Simulation委托BombSystem处理。
决定85批准以下最小片段（路径均相对oracle/raw/src/src/NEngine.Core）：

- `Bombs.cs`：BombSettings/BombState声明及Damage中过滤存活、HP、Status的条件，最多3000字节。
- `NativeMotionGraph.cs`：NativeMotionBinding输入声明及Query所需根属性/绑定条件，最多4500字节。
- `Dogma/DogmaGraph.cs`：DogmaGraph/DogmaItem/DogmaModifier输入及常量属性声明，最多2500字节。

调整后的补读上限为10000+5000+4000+1277+3000+4500+2500=30277字节，
原包加上限297782/300000；加99批准的VortonReceiver784字节后为298566/300000。
109的FighterMissileReceiver精确672字节使最终保守包为299238/300000。
只读取上述限定片段，未扩成机制通读。Vec3片段边界多显示的相邻声明已通过消息78披露；
Bomb Damage片段边界多显示Validate声明与首检查，未继续读取该方法。
不实现Rules.Eve、不变更公开API、门控或冻结源，不以手写期望公式代替oracle。
