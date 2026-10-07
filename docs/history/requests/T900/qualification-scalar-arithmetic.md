# 同session已读标量的共享算术

主控按T900审定此有界内部演进，为后继最终武器资格消费已经读取的根值。
当前Kernel项目已声明Admission与Kernel.Tests的InternalsVisibleTo；沿现有权限共享，
不增加friend、Dogma包装、公共API或api基线，不创建新program、图、state或求值器。
普通消费卡不因此获得Kernel修改权限。

## 接口与语义

Kernel.Attributes新增internal AttributeScalarArithmetic，消费入口为：

- FiniteMultiply(double left, double right, out double result)：一次IEEE乘法后检查有限性；
  返回AttributeFault.None或NonFinite，result保留实际尝试值，不能将溢出改成零。
- IeeeDivide(double left, double right)：一次IEEE除法，保持正负零、下溢及非有限结果；
  不增加公式求值器的除零政策。当前消费者用于有限cycle根值除固定1000。
- OrderedSumFinite(ReadOnlySpan<double> values, out double result)：从正零按给定顺序逐项相加，
  只在全部加法完成后检查有限性，不逐节点失败、交换顺序、向量化或补偿求和。

内部Add、Multiply与Finite供上述入口和原AttributeState.EvaluateFormula共同使用；
公式原Divide==0前置拒绝、每节点Finite、RequirePositive及replay实际操作数/尝试值保持。
已有公式不是OrderedSum的替代：它逐节点检查，而原武器components.Values.Sum只在总和后Finite。
原字典Values枚举归约顺序由消费者四分量顺序保证；本通用类不引入字典或任何游戏字段。

## 来源与影响

已亲读冻结EveFitting866–893、Attributes165–195，以及当前AttributeState.Evaluate241–305、
AttributeTypes、Kernel.csproj和已有ReplayFormulaAndBoundTests。
原伤害乘积与总和分别调用AttributeEvaluator.Finite；cycle单位转换是独立IEEE除法。
NON_FINITE的Code/Message及公开null字段由后继规则映射，不由Kernel引入EVE异常或身份。
成功资格与故障来源仍由原session及消费者持有，标量运算不伪造根读取或动态trace。

写域仅新Kernel标量文件、原EvaluateFormula的算术调用、独立Kernel scalar测试、本请求。
不改modifier应用/惩罚/程序构造/快照、分析器、锁文件、冻结源码/期望或公开接口。
无新增模型/运行状态/容量/产品政策。公开API快照必须保持原字节并由原测试继续比对。

## 验证与后继边界

新测试独立消费冻结AttributeEvaluator.Finite及原字典Values.Sum，对有限乘积、正负零、
极小值下溢、乘积溢出、顺序敏感总和、空和、最终非有限和与IEEE除法逐位/故障比较。
现有公式replay/差分继续验证除零前置、正值与非有限优先级、实际尝试值和无后续节点。
定向probe用于开发；最终按ACCEPTANCE执行当前main的build/dotnet及治理handoff。
可与独立T156/T157实现并行；主线集成和完整验证串行，未验证时不宣称此能力完成。

后继消费者仍实际依赖T156原Scope1结果及T157正式接受参考；止冻结880附近的最终伤害、
cycle、volley与炮/导弹application参数。NominalDps893位于flight/reload之后，不能前移。
不扩flight/reload/特殊武器、战斗纵切、注册、兼容、性能/跨平台或完整产品门控。
