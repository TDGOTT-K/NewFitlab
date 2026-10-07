# 大产物集的精确集成核验

T900限定修正workboard.integration.tree_entries的Git调用，不改变scope/接受条件或参考产物。
完整参考的3721改动文件使旧逐路径argv超过Windows32767字符；T160接受原WinError206保留，
不能以人工比较通过代替工具接受，也不能裁文件、关闭检查或伪造原失败通过。

新入口一次固定argv执行Git ls-tree -r -z --full-tree，按大小写敏感literal文件或目录scope
机器筛选原完整mode/type/blob/path条目。路径末斜线不误命中文件，gitlink保原类型语义；
空scope保原完整树。原worker、integrated-head、当前HEAD三对象仍全部比较，新增/删除/模式
与字节缺一即拒绝，scope和祖先关系不改。不会为每文件新建进程或放宽原产物等价。

真实Windows/Git回归建立3721改动路径，旧命令实际WinError206、新三次固定argv精确映射；
blob/模式/未删除/缺新增在集成映射或当前HEAD均实际拒绝。Unicode/空格/tab/括号/方括号、
case/目录邻接及gitlink与原短Git literal命令交叉核对，全部实际断言、零跳过。
代码/测试变化后按原ACCEPTANCE完整build/dotnet/tooling/handoff复验，保原2626历史证据；
定向通过不能替代T160正式接受。T165/T166生产契约与固定pin不变，独立施工继续。
