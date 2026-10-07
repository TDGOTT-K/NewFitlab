# T900：原生静态构图的有界拆分

状态：T112 已真实启动；主控并行调查 request 与固定原生数据到 graph 的生产路径。
用户已要求总控继续有界静态贯通，范围见 static-workflow-scope.md。
本请求批准只读技术调查，不以调查代替实现或放开战斗门控。

## 本包与来源

固定来源为未修改 oracle/raw 的冻结 d45e7547f6daba2a9d94707ac30d85b2e60b59c8。
允许主控及独立只读审查使用以下材料，正文合计上限 100000 UTF-8 字节：

- EveFitting.cs 的请求模型 1～40、入口/基本图构造 168～465、
  本文件其余部分仅方法声明定位；需要函数正文时先写精确补读边界。
- Data/Sde.cs、Dogma/EveSourceTemplates.cs 与 Dogma/DogmaGraph.cs。
- 当前 NativeFixtureSource.cs、NativeFixtureExporter.cs 和四图 native-graphs.json。
- 当前静态查询施工请求、attribute-compiler/static-migration 规格的相关已读条款。

五目录固定数据只机器清点、哈希和解析：eve-static、carrier-static、static-skills、
dogma-bounds、online-limit 的固定 3503375 版本；不下载新数据或把 JSONL 正文送入模型。
该子集不能冒充完整官方 SDE。未读 helper 的行为不能猜成已实现。

## 调查产出与决定入口

识别真实请求→已绑定 type/attribute/effect 数据→实例/技能来源→修改器图的最短闭环。
将数据准入与普通舰/装备/弹药/技能构图拆成可复用、职责明确的局部实现卡。
列具体类型/公式/身份、支持范围、缺口、允许路径和有源差分字段；普通技术选择由主控决定。
旧 EveFitting/SdeCompiler 只能作为测试期望值，不能成为产品运行依赖。
新接口/依赖或 Kernel 变更须单列最小请求审定；不以图快照查询冒充 request 构图已完成。
结果写回本请求及正式小卡，保留未读和未验收项。
