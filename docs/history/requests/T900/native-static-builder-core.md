# T900：普通静态配装构图的第二局部阅读包

状态：T112 正在执行，T113 数据准入已拆卡待固定契约核验。
本包只调查下一张普通 request→graph 实现卡的闭环，不代替施工，不放开战斗或正式注册。

沿 native-static-builder 已读定义，允许补读冻结 oracle/raw 的下列正文，总上限 120000 UTF-8 字节：

- EveFitting.cs 466～756、1008～1055；其余位置仅定位方法/调用声明。
- EveDogmaAttributes.cs、EveCharacter.cs、EveTargetCounts.cs、EveFitMetadata.cs。
- EveHullInstallation.cs、EveSubsystems.cs、EveTacticalModes.cs。
- Data/EveWeaponBaseline.cs、Dogma/DogmaGraphCopy.cs。
- FittingCompiler.CheckId 与 EveModuleConfigurations.Describe 的准确方法窗口；
  先仅定位文件、方法与字节，再纳入预算；不能因此通读其所在旧文件。

独立审查若没有第一包上下文，可在本 120000 字节总预算内补读 EveFitting 1～40、168～465
及 DogmaGraph 的公开数据模型声明；不因此补读整个 Sde、DogmaGraph 或其他 helper。

最短闭环追加窗口也计入相同总预算（共 13503 字节）：
DogmaDeclarativeModifiers.cs 1～17、EveSemanticTargets.cs 1～76、EveRequiredSkills.cs 5～17、
DogmaGraph.cs 234～261、TargetCounts.cs 14～17、EveCompiledFit.cs 12～46。
它们限于 operation/Bind、目标展开、技能映射、selector/domain顺序、pilot192资格和导出根身份。
追加 EveSemanticPayloadSignatures.cs 1～113（3737字节）与 EveFitting 997～1007（898字节），
仍计入同一120000字节，限语义payload白名单与末段根读取。
EveFitting 757～996 的完整 Analyze 暂未批准，不因 ExportGraph 引用了它而通读。

大 request/snapshot 只机器解析和比较身份/字段，不把正文送进会话。
旧代码只表达冻结行为；生产构图必须消费新准入数据且不调用旧引擎。

调查必须列出：普通舰/装备/弹药/显式技能与遗漏技能的实例/顺序/OtherId、
Definitions/Modifiers/Formula/根生成规则，实际用到 effect 的支持边界，最短未读 helper。
尚未读的行为不能猜成已闭合。超预算或新增函数链写最小精确补读提议，由主控局部审定。
建议的小卡具有独立路径和逐字段图差分、逐根位差分，不只比较GraphHash或沿用旧snapshot结果。
保存/历史格式、校准提交、部署和UI政策仍是各自未决，不阻挡本只读普通计算调查。
