# T102：整体核验后的单次受控输入修正

状态：主控与独立代理已闭合必经资格、费用、旅行与真实离场条件，批准新鲜包一次修正。
三个只读调查包实际正文为 56702 / 25470 / 29283 字节；14 份源 SHA/blob 与固定 d45 一致。
仅修改新 T102 工作树允许产物；旧 f5fd5ba、失败输入和回执不变。

## 七项精确修正

| id | 定义修正 | 显式受控值 |
|---|---|---|
| 104 | Name=warpScrambleStatus、UnitId=null | 保留 0，有限整数且 abs≤1e9 |
| 4 | UnitId=2 | 保留 100000000，质量 (0,1e15] |
| 153 | Name=warpCapacitorNeed、UnitId=null | 保留 0.000001，范围 [0,1e9] |
| 37 | UnitId=11 | 保留 100，旅行范围 [0.001,1e9] |
| 600 | UnitId=104 | 保留 3，与 1281 乘积 [0.01,100] AU/s |
| 1281 | 新增显式受控定义，UnitId=144 | 选择 1，使本场景为 3 AU/s |
| 1538 | 新增 Name=warpBubbleImmune、UnitId=null | 选择 0，明确非免疫，允许值 0/1 |

4/37/600/1281 没有这里的官方名称校验，保留或使用 fixture-*，不猜官方名。
不改 2116/2045 的元数据；6186/2189 已核元数据、其他值、DefaultValue、Stackable 保留。
这些选择只完善 controlled-fixture-no-SDE，不冒称真实 SDE 配装或改变机制行为。

## 真实验证

重新生成图/快照 hash，保留旧失败输入，运行一次限定 capture；不逐错误重复试跑。
首轮支付 10 后电容 5，不足下一续费 10；续费失败后速度上限 200→100，使约 80 的速度满足 75%。
此为源码计算预期，必须由实际命中断言验证，不能以预期公式替代 oracle 参考记录。
200km、3AU/s 对应费用约 0.000133691742445 GJ，旅行约 11.613s，落在默认 horizon 内。

必须证明同刻 WarpEntryReady → WarpPaid → SpatialDeparture 的真实顺序和 inTransit，
以及费用/资源、最大速度、资格的对应关系；仅 request=submitted 或 EntryReady 不通过。
固定六类记录/命中/逐位回归和 build/dotnet/handoff 全绿前不接受；新问题保留并停止 capture。
独立新 EVE 等价归 gated T110，迁移与正式注册仍关闭。
