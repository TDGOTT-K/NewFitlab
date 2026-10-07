# T118 输出断言的夹具与环境约束

原始失败证据保留于 `evidence/dotnet-1997fa62e338/result.json`、同目录 output.log 和三份 TRX。
固定命令 `python scripts/board.py verify dotnet` 实际执行 762 条断言测试，756 通过、6 失败、
0 未执行；161.015 秒，未超时，输入未改变。生产逐字段、数值位模式和独立冻结差分未报错。
主控决定 327 核定下列最小复现及替代断言，原失败不作为通过证据。

- `RealRequestsPreserveEveryFieldAndFrozenOrderedValues` 的 Rifter/Caracal × 原序/重排四个案例：
  实际 typeDogma 属性记录没有多条来源，错误附加假设 `Sources.Count > 1` 返回
  `Assert.Contains() Failure: Filter not matched in collection`。
  真实数据保留所有来源逐字段断言，并断言实际来源非空。独立
  `DuplicateRecordSourcesRemainCompleteAndOrdered` 在相同封存布局的另一 typeDogma 文件放入相同原记录，
  经公开准入取得确切两条不同文件来源，再逐字段检查所有 file 身份、line 及原顺序。
- `GraphStageRejectsRetainPlanAndError(kind: queries)` 用空根却期待 Queries，实际为 Budget。
  非空非法 ItemId 根检查 Queries；独立 emptyqueries 案例保持空根 Budget 断言。
- `BytesAreCultureStableIndependentAndSafeToInterleave` 在固定 globalization-invariant 环境创建
  fr-FR 失败，原错误为 `CultureNotFoundException: Only the invariant culture is supported`。
  不改变构建配置；使用可写 InvariantCulture 克隆，改变四种实际小数分隔符和负号，
  断言 CurrentCulture 分隔符以及 ±0.5 的实际格式确实变化，再比较完整输出原字节，finally 恢复。

这些约束不改变生产字段、冻结参考、旧 helper、数值容差、固定套件或预算。
