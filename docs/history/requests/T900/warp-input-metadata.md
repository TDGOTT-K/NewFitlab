# 跃迁基线夹具的属性元数据准入

状态：主控已定位准入失败，批准一次限定的输入元数据修正；不修改旧规则或继续猜根属性。
允许路径仅为原 T102 允许路径及本卡；VortonReceiver.cs 只读，追加预算为 784 字节。

## 原因与冻结依据

固定 VortonReceiver.Validate 不只检查 6186 的数值，也检查 AttributeId、Name、UnitId。
本文件在 T102 导出中的 SHA 与主线冻结清单一致：
`b1dcb28accf9dcd2bbe62bf6c0c9196d188efa0a6cc04b79e2087f80f654d726`。
有效 trace 要求 AttributeId=6186、Name="chainLightningDamageResistance"、UnitId=108，
且 Value 有限并位于 [0,1]。
WarpFixtureInput 对所有定义统一设置 fixture 名称、UnitId=null，因此即使 6186=1 仍被拒绝。
构造器中的 0 是 DefaultValue，不是 UnitId；输入 JSON 已明确记录这两个不同字段。
失败是受控夹具元数据不完整；不能据此认定 oracle 规则故障或修改其准入条件。

## 限定修正和验证

执行者的两轮猜根已停止；本处置是架构主控按已读取的确切条件处理该 blocker。
仅将 6186 的定义名称和单位改为上述冻结要求，保留数值 1 及 controlled-fixture-no-SDE 标记。
重新计算输入图/快照哈希，重新生成本案例输入，实际运行原版 oracle 一次。
仍须独立断言续费、资格、资源支付和真实离场顺序；准入通过不代表场景已经命中。
若出现其他失败，保留新复现并停止该路径，不追加猜根、重试或改冻结机制。
其他五类夹具及固定套件按原规则继续；本决定不降低逐位/字段/事件/门控要求。
