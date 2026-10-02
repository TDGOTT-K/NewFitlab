# T107：静态迁移调查的主控评审边界

状态：主控与独立代理的同包来源、语义复核通过；已串行集成，接受以主线 current 证据为准。

## 有界产物与来源

评审提交为 `a503464b61d3a40a1f2dd422c3db6ecd5d99128a` 与
`e12f116c58d06d9b55e954842a7c54a8c403feba`，施工基线为
`5f967d8c65760f06b1278660901c23b298e0c831`。只包含任务允许的静态规格、JSON 契约和两份请求。
实际 worker scope 无越界，生成的成功及失败回执留在原工作树，未纳入源码提交。
实际主线集成提交为 `1fc4d946d92f5d108843e6f59a9d9cfef91520a9`。

JSON 的 18 个来源、9 个建议职责、11 个需求与 8 个场景引用闭合。
16 份冻结源码的实际 SHA-256 和 git blob 均与契约一致；EveFitting 仅授权静态行段。
独立代理另核对了固定提交的对应 blob；16 份全部一致。
未列出的模板、缓存、公式 AST 投影和文件库 helper 不作为已证实行为。

## 语义决定

保留 synthetic 与 native EVE 的区别；同为 schema 1 不代表格式互通。
安装硬限制、CPU/PG 可编辑警告、Compile 准入、Validity 和保存权限分别表达。
默认编辑仅允许 SKILL_REQUIRED 类分析错误；显式诊断草稿不能冒充合法安装。
校准超限的新编辑策略、历史格式和未知字段政策保持客户未决。

RevisionKernel 的重放与 request conflict 先于 open/revision 检查，外层 header/来源/草稿先执行。
操作内容 hash 包括 expectedRevision、operation 与 commands；相同请求重放必须保持这些内容。
重放返回当前会话及原 applied receipt；Working 会写入会话文件，逻辑 Saved 仅由 save 更新。
实例变异保留完整绝对 rolls、十进制来源乘积与闭区间；脑插/增效剂保留槽位、单位及显式选择。
这些结论已按授权冻结源码核对，不以通用测试数代替领域差分。

## 接受条件与剩余范围

集成只能接受这份调查与迁移边界。职责仍为 proposed，八场景仍为 planned_not_executed。
不改变公开 API、UI、兼容承诺、27 项产品验收状态或机制迁移门控。
新 JSON 使 dotnet 输入变化，须主线重验。
build 的输入未变时复用 current 证据；当前文档及 LEDGER 固定后刷新 handoff，再按实际集成 SHA accept。
T103 可在契约接受后接有限真实图适配；事务、文件及无头产品能力仍需另拆有界任务。
