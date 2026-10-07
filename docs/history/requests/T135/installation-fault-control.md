# 角色公式故障控制的安装输入缺口

最小复现：

```powershell
pwsh -NoProfile -File ne.ps1 test -Results .tools/T135-targeted `
  'FullyQualifiedName~Host.Static.Ordinary|FullyQualifiedName~InstallationValidation'
```

首次定向真实exit1，76执行、74通过、2失败、0跳过；新增20项均通过。
原日志`.tools/T135-targeted.log`、完整TRX保留于`.tools/T135-targeted/`。
失败仅OrdinaryFaultTests.PilotFormulaFaultUsesTheSameExplanationAndOriginalTrigger的scalar=0/-1，
第74行Expected Evaluated、Actual ApplicationRejected。

直接依赖链：该方法→PilotDamageFixture.Request→EffectFixture.Request。
合成gun2/gun10都省略slotIndex，准入均默认为0；现在Host正确执行占位检查后产生SLOT_OCCUPIED，
先于图内角色公式故障。原控制未声明安装有效，不是数值公式或错误位置发生改变。

最小修正方案：仅该测试方法内创建一个request，为原两模块声明不同slotIndex，并让EffectFixture
及Host请求字节共同消费它。保原ID、类型、数据、scalar=0/-1、根序，以及全部FormulaDomain、
成功前缀、未求值后缀、事件与101来源断言；不改共享PilotDamageFixture、旧断言或生产绕过分支。
OrdinaryFaultTests.cs不在原任务写入交集内；主控消息664及main更新后的T135卡/tasks.json/绑定合同
明确授权仅该方法的slotIndex=0/1修正，作为第一轮有因修复。原所有断言及共享fixture保持。
本树任务图与原launch task_spec保持原样；本树scope的新增路径拒绝如实保留，最终范围核查
消费main当前T135授权，root仍是本工作树；不把该例外扩大到整个测试文件的其他方法。
