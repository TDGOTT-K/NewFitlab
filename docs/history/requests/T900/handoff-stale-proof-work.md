# 过期验收证明的有界检查

T156稳定候选的原handoff-914ce4e85449在60秒执行预算内超时，duration66.872包含工具开销，
日志为空；它仍为失败，不将超时推断为断言通过。原树、回执及2321/2321数字证据保持。
主控审定以下最窄工程修正，不改变套件预算、数值标准或任何产品门控。

## 原因与决定

当前execution_enabled=true分支只运行一次catalog与accepted；暂停分支的旧重复调用调查
不适用于此故障。源码可确定accepted原先为每个历史接受行先计算完整task input_stamp，
然后才检查所绑定证明是否全部current、是否覆盖该任务所有suite。
证明缺失、失败、来源过期或suite错误时，该行必定current=false；再次散列其全部阅读/写入/
机器材料不能改变这个结论。当前历史接受记录已随新源码演进大面积过期，这项工作重复增长。
此为可核源码因果；尚未取得修正后实际handoff时间前，不声称它解释全部超时秒数。

先执行原有完整证明检查，只有proofs_current为真才按原input_stamp读取真实字节及路径。
证明失效的行保留current=false及原head/reviewer/evidence，不删接受事实、不重新派工。
没有plan时仍散列；空suite且空proof的旧形态仍散列。任何额外无效proof仍使整行无效，
不能用一个成功proof替代其它证明，也不能只查suite名字而跳过current。
有效证明时仍运行原机器材料、路径/链接、字节指纹和ValueError拒绝，不增加字节缓存。
这不承诺损坏SQLite JSON或未预期IO异常的内部异常发生顺序完全不变。

唯一生产工具写域scripts/workboard/store.py的accepted；新增定向回归只测试本短路。
原AssetDiscovery、catalog、路径防护、读取快照、来源指纹、所有接受/派工断言保持。

## 验证

定向回归覆盖缺失/失效/错误suite/缺必需suite/额外失败proof时不散列、完整原元数据保持；
有效proof仍读取修改后且mtime恢复的真实字节、仍拒绝缺失机器材料；无plan及旧空证明
仍真实读取。并运行既有coordinator、ready、read-snapshot、AssetDiscovery反例。
之后正常board verify handoff按原60预算验证实际效果，完整tooling及build/dotnet按
ACCEPTANCE在当前主线组合验收。不能把开发probe或稳定候选提交当成正式接受。
失败仍需有因调查，不能无限重跑或事后改失败身份。普通参考/生产施工可独立继续。
