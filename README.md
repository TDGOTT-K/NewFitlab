# N号引擎 · 新内核

这是 EVE 战斗与配装引擎的新内核，用来替代 `N号引擎-维护-0.201-r45`。旧引擎冻结后只作为差分对照的 oracle 使用。

**入口文档**
- [ARCHITECTURE.md](ARCHITECTURE.md)：架构，所有施工者必读。
- [AGENTS.md](AGENTS.md)：施工规则，每个任务开工前必读。
- [LEDGER.json](LEDGER.json)：里程碑、任务状态和已做出的决定。
- `docs/tasks/`：任务卡。
- `docs/templates/`：任务卡模板和机制规格模板。
- `docs/requests/`：内核 API 和架构变更申请。

**常用命令**
```
./ne.ps1 build     构建
./ne.ps1 test      运行测试（差分测试需要先执行 ./ne.ps1 oracle）
./ne.ps1 oracle    从旧仓库的冻结提交构建 oracle
```
