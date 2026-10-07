# 新参考候选封存边界

`scripts/workboard/reference_bundle.py` 与 `tools/reference_bundle.py` 只处理新参考的身份、
完整候选保存、只读核验和获批发布。它们不接管或迁移 T157/T159，不改旧源码、原捕获、
期望或审批记录，也不恢复暂停任务。`seal` 成功仍是候选，不能据此宣布参考接受。

## 三种身份

| 身份 | 内容 | 后继变化的含义 |
| --- | --- | --- |
| 捕获输入 | 显式捕获源/真实辅助、oracle、输入、schema、锁及计划本身 | 变化使 `capture_matches=false` |
| 历史运行 | 运行当时由捕获进程核实的实际 DLL/PDB，完整原字节与哈希 | 永久保留；不冒充后续编译程序集 |
| 消费者测试 | 只读比较、反例及断言代码 | 不列入捕获依赖；修改不要求重新捕获 |

工具不自动证明依赖清单完整、不验证算法等价、不解析 PE/PortablePDB、不证明声明者身份。
清单和运行来源仍由捕获代码及独立主控审查。文件一致性检查不能替代这种审查。
新增消费者断言可以使用已获批观测；如果需要原观测没有的字段或场景，仍需新的捕获和批准。

## 显式捕获计划

计划必须是根目录内的 JSON 文件，格式如下。路径使用相对根的 `/`，拒绝绝对路径、`..`、
反斜杠、符号链接、Windows reparse point。所有依赖组必须声明；仅 `auxiliary` 可为空。
`tree` 枚举整个目录的文件，不做隐式 bin/obj/测试过滤，新增与删除都会使输入不符。
不要把项目输出放进源码 tree；混合目录用精确 `file` 清单，并由主控审核新增真实辅助。

```json
{
  "format": 1,
  "dependencies": {
    "capture": [
      {"path": "docs/requests/Txxx/Program.cs", "kind": "file"},
      {"path": "docs/requests/Txxx/Capture.csproj", "kind": "file"},
      {"path": "docs/requests/Txxx/capture-source", "kind": "tree"}
    ],
    "auxiliary": [{"path": "docs/requests/Txxx/capture-helpers", "kind": "tree"}],
    "oracle": [{"path": "oracle/raw", "kind": "tree"}],
    "input": [{"path": "docs/requests/Txxx/inputs", "kind": "tree"}],
    "schema": [{"path": "docs/requests/Txxx/observation-schema.json", "kind": "file"}],
    "lock": [
      {"path": "global.json", "kind": "file"},
      {"path": "docs/requests/Txxx/packages.lock.json", "kind": "file"},
      {"path": "Directory.Build.props", "kind": "file"},
      {"path": "Directory.Build.targets", "kind": "file"}
    ]
  },
  "runtime": {
    "capture.dll": "docs/requests/Txxx/bin/Release/net10.0/Capture.dll",
    "capture.pdb": "docs/requests/Txxx/bin/Release/net10.0/Capture.pdb",
    "loaded-oracle.dll": "docs/requests/Txxx/bin/Release/net10.0/NEngine.Core.dll",
    "loaded-oracle.pdb": "docs/requests/Txxx/bin/Release/net10.0/NEngine.Core.pdb",
    "raw-oracle.dll": "oracle/raw/bin/NEngine.Core.dll",
    "raw-oracle.pdb": "oracle/raw/bin/NEngine.Core.pdb"
  }
}
```

该示例是新卡模板，Txxx 路径不代表现有产物。应按真实编译/运行依赖审定清单，包含
实际导入的构建配置、序列化器、SDK/锁、source manifest 和原始输入；不只记录阅读窗口。
`oracle/raw` 若含不属于封存集合的生成内容，应显式列真实封存文件/子树，不改旧 oracle。
运行证据槽用 `capture.dll/pdb`、`loaded-oracle.dll/pdb`；其他槽可用 `probe`、`raw-oracle`
等前缀，每个前缀必须同时有 DLL/PDB。路径必须来自实际运行位置，而非猜测的输出路径。

## 捕获进程职责

`identity(root, plan_path)` / CLI `identity` 产生 `format/inputs/runtime`，每项带相对路径、
字节数和 SHA256；输入项另有 role，运行项另有 slot。输出是供捕获核实的入参，不能直接
把它写成“已执行”回执。新捕获程序必须：

1. 运行前核依赖身份，核 `Assembly.GetExecutingAssembly().Location` 和实际加载的
   `typeof(EveFitting).Assembly.Location` 及 PDB。依任务审定合同核 PortablePDB 源 checksum，
   证明捕获及真实辅助源码对应实际程序集；不把后来重编输出补成旧运行身份。
2. 执行原公开参考通路，保留完整字段、原 64 位表示、null、数组/字段/来源顺序、完整来源、
   准入、原输入、实际派生 store/ZIP/manifest 及失败；观测目录内每份文件都会保存。
3. 运行后再核同一身份；实际 DLL/PDB 应在后续编译前立即封存。目录存在就拒绝覆盖。
   产生 `run.json`，`identity` 必须与运行前后核验的对象逐项一致。

```json
{
  "format": 1,
  "identity": {"format": 1, "inputs": [], "runtime": []},
  "command": ["dotnet", "actual/Capture.dll", ".tools/capture/new-run"],
  "exit_code": 0,
  "runtime_verified_by_capture": true
}
```

此处空数组只表示占位，真实回执必须含 `identity` 的完整结果。最后的 true 表示上述实际
运行身份检查已执行，不能由封存调用者凭空补写。seal 比较回执与当时仍在磁盘的源/运行
证据；若源或 DLL 在运行后变化，它拒绝建立候选，而不是重新解释旧观测。

## 独立编译的最小结构

下一张参考卡可以把新捕获放在独立可执行项目中，以明确 Compile 项链接只读捕获辅助。
消费者测试只引用已批准文件；不把整个 integration 测试项目作为捕获 ProjectReference。
既有 T157/T159 原项目、身份与捕获保持原样；不能通过此模板追认其不同编译身份。

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="Program.cs" />
    <Compile Include="capture-source/**/*.cs" />
    <Compile Include="capture-helpers/**/*.cs" />
    <Reference Include="NEngine.Core">
      <HintPath>../../../oracle/raw/bin/NEngine.Core.dll</HintPath>
      <Private>true</Private>
    </Reference>
  </ItemGroup>
</Project>
```

使用时按该卡真实类型依赖添加准许的生产 ProjectReference 和审定包/锁，保原 SDK/audit/
locked restore。真实辅助可通过 Compile Link 精确复用既有源码，不改其实现；若辅助
耦合整个测试程序集，先由主控审定必要拆分，不能仅删依赖身份来声称独立编译。
工具本身不运行 dotnet，不生成锁文件，不新增捕获逻辑或数值期望。

## API 与 CLI

Python API 接收工作区 root 及相对路径：`identity(root, plan_path)`、
`seal(root, plan_path, observations_path, target)`、`inspect(bundle, root=None)`、
`publish(root, candidate, target, approval_path)`。CLI 的 `--root` 位于子命令前，默认当前仓库。

```powershell
python tools/reference_bundle.py identity docs/requests/Txxx/capture-plan.json
# 捕获程序读取该 identity，核真实运行证据，执行并保存完整输出/run.json。
python tools/reference_bundle.py seal docs/requests/Txxx/capture-plan.json .tools/capture/new-run .tools/candidates/new-run
python tools/reference_bundle.py inspect .tools/candidates/new-run
python tools/reference_bundle.py inspect .tools/candidates/new-run --historical-only
python tools/reference_bundle.py publish .tools/candidates/new-run tests/NewApprovedReference --approval .tools/approved.json
```

seal 保存整个观测目录、每份依赖原字节、DLL/PDB原字节以及 `manifest.json`，不解析/重写
观测 JSON、不选择子集、不自动更新期望。manifest SHA 是独立主控审查的精确对象。
候选目录必须与输入/运行文件和观测目录分开，已存在的目标一律拒绝覆盖。

inspect 首先核候选全部历史字节与文件集合。默认还核当前捕获输入/观测是否相符；
`capture_matches` 不依赖当前 DLL，但 `current_runtime_matches` 单独如实报告其是否仍相同。
删除当前 bin、只改消费者并重编测试，都不会改历史 DLL 或使捕获输入无故过期。
缺失/变化的输入或输出使 inspect 退出 1；破坏历史证据直接拒绝。historical-only 只核历史，
结果中 `capture_matches=null`，不能把它解释为当前输入通过。正常检查不写文件。

## 具体批准与发布

独立主控完成一次完整审查后在工作区写独立批准文件，明确 manifest SHA 和唯一新目标：

```json
{
  "format": 1,
  "author": "coordinator",
  "decision": "共享审查消息的真实编号及批准该完整候选的决定",
  "manifest_sha256": "实际64位十六进制manifest SHA256",
  "target": "tests/NewApprovedReference"
}
```

CLI 不创作这个批准，也不向 board 写批准。该文件是主控权限边界内的人工产物；
author 字段不是签名或身份认证，独立审查责任不能由此绕过。SHA、目标、作者或决定不符
均拒绝。publish 完整复制获批候选原字节和原批准 `approval.json`，加 `publication.json`
保存批准内容/原批准文件长度与哈希；目标存在就拒绝。候选及批准文件保留。
publish 面向已审查的历史候选，不冒称它与后来改变的工作区等价；主控按新卡合同决定
哪份历史捕获可以发布。存储失败可留下未完成新目录供排查，不能覆盖或自动追认它。

## 验证范围

`tests/tooling/test_reference_bundle.py` 使用真实临时小文件流与 CLI 子进程，验证消费者变化、
后继 DLL/PDB 重编或删除仍保历史身份，真实依赖/输出变化与新增删除会使捕获不符，
路径逃逸、目标覆盖、旧回执与新 DLL 混用、历史证据损坏、错误批准 SHA/目标/作者均拒绝。
批准发布逐文件字节一致，包括 CRLF、64位字符串、null 和来源顺序。二进制夹具是小字节
文件，用于验证封存边界；不是实际 .NET 捕获或 PortablePDB 验收。测试不启动模型或 dotnet。

## 精确历史源码入口

T900为正式MixedTailReference及后继EmptyDroneBayReference各自Approved/.bundle增补精确入口；
原ReloadReference入口及批准绑定保持。tools/reference_source_policy.py仅累加三根完整核验成员；
manifest、历史runtime/源码、批准或目标绑定任一损坏时整体失败，邻接隐藏目录不获例外。
不授予T168改工具/免检可编辑源码或提前发布；新候选仍须主控亲审具体manifest后批准。
EmptyDroneBayReference根在没有发布内容且未跟踪时允许不存在；这不批准任何新捕获。
第三根继承原全部publication反例并核三根并集、任一损坏撤全部例外及所有跨根批准拒绝。
