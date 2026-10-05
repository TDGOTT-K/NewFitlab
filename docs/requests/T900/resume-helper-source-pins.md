# 原树恢复的只读辅助来源增补

T171真实新测试调用22个未直接声明的辅助文件，20源码及两个T103原request。
主控逐链与22完整Git对象核：accepted/current/original-base/submitted完全相同，
没有修改上游来源。owner按实际字节归属，ApplicationFixture绑定T130而非旧T128。
直接depends新增的12owner均已在原基线任务图传递依赖闭包；原10pin不删。
metadata仅追加实际owner/consumes，不扩read/write/output/suites或产品范围。

原epoch1 request/exit/prompt/提交8863596与开发失败完整保留；旧launch没有这些直接pin，
不能事后补写或把传递依赖说成旧直接绑定。新代次才封完整新pins。

仅resumed_checkout在depends变化时调用窄来源增补检查。旧depends保持原序prefix；
所有非consumes/work_kind/depends字段JSON逐值/类型相同，旧consumes的provider、路径
prefix与candidate政策保持。新owner必须accepted-only并在原request.base的任务图
传递闭包内。路径在原/当前owner写域，全部mode/type/object/path与成员集合在accepted、
原request.base、停止worker HEAD、新共同base与main HEAD完全相同；任一dirty/untracked、
相关未关闭repair或接受早于repair均拒绝。无采样、复制断言或重accept历史卡。

成功只在本次product比较恢复旧depends值，正常same_product_contract/require_closed/
claim/candidate/正式accept门控不改。新request记录本代resume_dependency_extensions，
正常resolve/claim封全部新pins；原request不动。depends未变的既有consumes/work_kind
迁移仍走原有repair/resolve规则，不能借此窄修复静默改变其恢复契约。
固定suite名称、command、预算、断言和既有来源保持；suite扩展仍由原检查器独立核验。

来源完整entries和旧回执SHA核在evidence/resume-helper-source-pins/audit.json，四对象机械
核在.tools/T171-helper-pin-audit/identities.json，原helper链说明及worker原
source-boundary保留。工具验证用真实临时Git/SQLite，仅模型Popen为替身，核全pin/
新代次submit、原三回执逐bytes不变，并拒产品扩域、旧路径删换/重排、candidate新owner、
repair、不同blob/mode/type/成员集合/共同base及两树dirty。再完整tooling/handoff。
替身不冒充真实模型恢复；T171实际恢复后还须核真实进程、消息、提交返回并按原卡验收。
