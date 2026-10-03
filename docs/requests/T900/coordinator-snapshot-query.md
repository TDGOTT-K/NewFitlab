# T900：协调查询有界快照复用与SQLite读锁释放

状态：f5f7e2c已局部修复并独立审查，固定tooling-d560bb932527为106/106、94.067秒，
build-be995e2348de通过5.088秒，dotnet-40c708ce05f3通过890/890、148.425秒；
handoff-7b7e09a09728通过26.617秒，六固定套件的当前性仍以board实际核验为准。
main治理材料更新后的handoff-a8fa2557b373原失败61.299秒超过原60秒；
inputs_unchanged=true，失败回执完整保留。相邻coordinator-save出现COMMIT database is locked。
已核旧check_handoff进程不存在；不重复未变检查，不增加预算或取消任何验收。

## 最小复现与实际重复工作

固定python scripts/board.py verify handoff；最后通过41356为57.986秒，余量很小。
check_handoff先catalog，coordinator又catalog；Board.accepted再次catalog与任务指纹，
Board.ready又accepted。一次只读响应重复核同一证据和接受状态，增加卡后更接近预算。
Board.accepted在SQLite SELECT cursor遍历内计算任务文件指纹；未先fetchall，
慢文件读取期间保留读锁，另一真实执行者/主控COMMIT可能超过原10秒busy等待。
不得改账、跳过失败或将旧handoff标current。修复后数字已因scripts输入变化完整重验。

## 允许路径及最小修复

仅scripts/workboard/store.py、coordinator.py、tools/check_handoff.py，
tests/tooling/test_coordinator.py、test_catalog_memo.py及必要的新test_read_snapshot.py，
本请求和LEDGER。不改差分、API、冻结、suite定义/预算、SQLite模式或客户端权限。
accepted先完整fetchall，再释放读取cursor并计算指纹；原每卡源码与证据核验不变。
accepted允许本次只读操作传入已算catalog，默认仍重新核验。
ready允许本次响应复用已算accepted/claims；默认与claim/launch仍取得实际最新状态。
coordinator一次算catalog、accepted/claims，在同一响应复用给ready及准备态after_start。
check_handoff已取得catalog时将同一结果传给coordinator，不再次核同一资产。
没有跨响应缓存、mtime信任或持久化通过状态；下一调用仍重新核当前全部内容及产物。

## 有界验证

真实临时仓库回归：同一coordinator响应只一次catalog/accepted，返回字段/ready与原语义一致；
下一响应更改源码/产物、相同mtime也能失效，不遗漏失败或missing套件。
SQLite两独立连接：accepted在指纹计算期间另一连接真实message/checkpoint成功，
不是mock一个未写数据库的成功结果。默认claim/ready仍核真实依赖、门控和互斥。
工具固定suite与check_source、当前mainbuild→dotnet→handoff；源码数字因scripts属于输入而
必须重新跑，不能复用修复前数字。两轮有因修复上限，失败留证据；T120独立树继续施工。
