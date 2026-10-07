# 跃迁费用、时长与真实离场的闭合调查

状态：批准第三个只读包，最多 30000 字节；不追加原执行者或修改受控输入。
前两个包已确认 104/4/153/600/37 元数据不符，1281/1538 缺少，尚不运行 capture。
新增正文只来自固定 d45 原版 oracle，逐份核 SHA/blob。

## 精确正文范围

- `WarpTravel.cs` 全文 6680 字节，闭合 Calculate 的局部数值方法。
- `WarpCapacitor.cs` 全文 2735 字节。
- `WarpPayment.cs` Validate 的 18～24 行，最多 720 字节。
- `PartialWarp.cs` CanPay 的第 23 行，最多 120 字节。
- CanPay 第 24 行续行，134 字节；Validate 的 15～22 行最多 807 字节，
  Endpoint 的 27～35 行最多 800 字节；用于闭合固定路线资格和真实支付。
- `WarpPayment.cs` Enabled 第 17 行，96 字节。
- `Simulation.cs` ResolveSpatialTransit 的 113～153 行，最多 4637 字节。
- `Effects.cs` Query 的 328～349 行与 400～485 行，分别最多 1932 与 10790 字节。

新增上限 29451 字节。三个独立包按各自上限计量，不把未读材料塞入已满的原 T102 包。
如存在未核的必经 helper，报告最小缺口；不能猜值、修改冻结机制或运行到碰巧通过。

## 输出与处置边界

将受控输入所需定义、数值约束、原值和修改原因汇合为一次修正依据。
1281 是受控基础 warp speed，1538 是受控 immunity；新值须解释夹具选择，不冒称 SDE。
核续费结果如何改变 kinematic 资格、支付及真实 SpatialDeparted 顺序；仅 EntryReady 不算离场。
补齐后主控给新鲜续作包，最多一次限定 capture，再执行实际命中与逐位记录断言。
失败保留，六类基础记录全绿前不 accept；独立新 EVE 等价和运行注册仍未完成。
