# T102 跃迁固定图的后续接收属性准入调查

状态：主控已定位 2189 元数据不符；批准一次限定元数据修正，实际跃迁命中和固定验收尚待完成。
真实 dotnet 145 项中 143 通过、2 失败，保留回执，不接受六类整体或削弱失败断言。

## 责任、阅读与修改边界

这是 T900 在两轮执行者处理结束后的局部架构调查，不追加猜根或无限运行。
主控与一个只读代理只核最小输入和接收属性条件；独立阅读预算最多 16000 UTF-8 字节：

- 冻结 `oracle/raw/src/src/NEngine.Core/FighterMissileReceiver.cs`，1507 字节。
- 冻结 `oracle/raw/src/src/NEngine.Core/NativeMotionGraph.cs` 的 155～195 行，仅 Query 的准入调用。
- T102 工作树中的 `docs/requests/T102/warp-root-repro.md`，1711 字节。
- T102 工作树中的 `tests/NEngine.Integration.Tests/Boundary/WarpFixtureInput.cs`，2979 字节。
- 相应输入 JSON 只读属性定义和该属性值，不载入完整状态记录或其他旧源码。

冻结来源为 d45e7547，读取前核实际文件身份；不得改 oracle、运行机制、门控或共享 API。
T102 已批准执行者补读为 298566/300000 字节，本卡不自动将新增全文塞入其阅读包。
若需要执行者查证，只追加能在剩余预算中完整容纳的精确方法/行段及实际字节。

## 退出与验收

先明确具体 AttributeId、名称、单位和数值条件，以及生成器的实际字段；不从错误文字猜参数。
确诊后只允许修正受控夹具的必要元数据，保留 controlled-fixture-no-SDE 身份和先前失败。
单次限定运行须独立证明真实支付与离场冲突命中，准入通过不等于场景通过。
新问题继续保留并停止，由主控重新拆分决定，不自行扩大阅读、运行轮数或机制范围。
只有六类记录、命中、比较字段和 current 固定套件齐备才可接受基础记录交付。
完整 oracle/独立新 EVE adapter 等价仍未完成，不能借本次夹具修正解除纵切门控。

## 已核实条件与限定处置

主控读取上述最小包后确认 NativeMotionGraph.Query 无条件调用接收端 Evaluate。
`FighterMissileReceiver.Evaluate` 要求 AttributeId=2189、
Name=`fighterAbilityAntiFighterMissileResistance`、UnitId=108，随后要求值有限且在 [0,1]。
当前输入 JSON 和生成器均为 Name=`fixture-2189`、UnitId=null、Value=1。
问题是名称/单位；数值已满足要求。此 Query 不调用 ValidateSource，不追加源绑定 2170。

实际源码 SHA-256 为
`525af8ce41acb0329f694303593290d97260e57871e3884e08cd872919d00c41`；
实际 git blob 和 d45e7547 对应 blob 同为 `2939f3952e1e2a52835df78f9f0d18353eb195f6`。
同包只读独立代理复核了接收条件、实际输入和两份源码的冻结身份，结论一致。
只批准执行者补读该文件第 8 行及第 14～22 行，LF 加尾换行共 672 UTF-8 字节，
总补读包 299238/300000 字节；不读完整 1507 字节文件或未列 helper。

执行者仅给生成器及重新生成输入的 2189 定义改名称和 UnitId，
保留 Value=1、DefaultValue=0、Stackable=true、6186 已修元数据及受控来源身份。
按原生成流程重算图/快照 hash，真实 capture 一次；其他失败仍保留并停止。
成功后仍需独立断言支付/离场与同刻顺序，并完成原固定 suite；不把准入成功当命中。
