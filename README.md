# NewFitlab

执行会话开工前准备仓库。已建立可运行基础框架；EVE 产品能力尚未迁移验收。

- 接手与复验：[docs/START.md](docs/START.md)
- 架构与契约：[ARCHITECTURE.md](ARCHITECTURE.md)
- 协作与独立报告：[docs/COORDINATION.md](docs/COORDINATION.md)
- 验收范围：[docs/ACCEPTANCE.md](docs/ACCEPTANCE.md)
- 当前事实：`python scripts/board.py status`
- 构建、测试、框架样板：`./ne.ps1 build`、`./ne.ps1 test`、`./ne.ps1 demo`

冻结 oracle 由 `./ne.ps1 oracle` 从指定提交生成，旧仓库只读。
`execution_enabled=false` 禁止启动后续模型会话；准备完成不自动开启施工。
