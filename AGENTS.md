# AGENTS.md

NewFitlab 是 EVE 配装与战斗引擎。进度只看两样：`ne check` 的通过数和性能门槛（docs/ARCHITECTURE.md 第 1、8 节）。
设计看 [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)，案例格式看 [cases/README.md](cases/README.md)。只读这两份和你要改的代码。

## 工作方式

- 一项工作 = 一个 GitHub issue = 一个分支 = 一个 PR。CI 绿才算完成。
- 不写进度报告、交接文档、收据、任务卡、状态文件。PR 描述写清改了什么、`ne check` 前后数字即可。
- 不等人。游戏规则按 ARCHITECTURE 第 12.1 节的顺序判定：两方都没有实现时，若 SDE 没有修饰器且公开资料也没说它改属性，
  按第 5 条判定“无静态作用”并照常推进；否则，旧引擎和 Pyfa 不一致、唯一实现属于已知错误，或影响数值且第 2、3、5 条均不适用时，
  把问题和已有证据写进 issue 的一条评论，加 `needs-research` 标签，结束本会话。研究会话按该节查资料判定。只有查不到、或需要用户本人
  才有的输入（偏好、范围、外部账号）时才加 `needs-user`。coordinator 会跳过这两类 issue 去做别的。
- 可以撤回的实现选择（命名、结构、内部数据格式、测试写法）自己决定，在 PR 描述里写明假设，不要问。
- 做 issue 时发现范围外的真问题，开一个新 issue（加 `ready`，写清现象和复现），不要塞进当前 PR，也不要忽略。
- GitHub 返回 5xx 或网络错误是临时故障：等一会儿重试。30 分钟后仍写不进 GitHub（评论、标签、push 都算），就运行
  `ao report --stuck "GitHub 不可用：<本该写进 issue 的内容>"` 并结束本轮；`ao report` 只走本地 AO，不需要 GitHub。
  本地提交留在分支上不要丢，GitHub 恢复后 coordinator 会让你接着 push，并补上没写成的评论和标签（包括 `needs-user`）。
- 改公共接口（Kernel API 快照、CLI/MCP 协议）前在 issue 里写明，按上面的方式处理，不要猜。

## 命令

```
./ne.ps1 data     下载并导入 SDE 到 .cache/static（首次必跑，约 1 分钟）
./ne.ps1 build    Release 构建，零警告
./ne.ps1 test     全部测试；本地需要冻结 oracle（./ne.ps1 oracle），CI 只跑不依赖 oracle 的部分
./ne.ps1 check    全部案例对参考比对；--case ID 看单个案例，--explain PATH:ATTR 看数值来源
```

SDK 版本由 `global.json` 固定，`python scripts/bootstrap.py` 安装到 `.tools/dotnet`。

## 什么算对

- 静态数值：对 `cases/ref/` 的参考答案做容差比对，容差在 `cases/tolerance.json`。
- 参考之间或参考与我们不一致时，判定写进 `cases/DEVIATIONS.md`，一行一条。改变游戏规则理解的条目按 ARCHITECTURE 第 12.1 节判定。
- `cases/ref/` 只能由 `tools/capture/` 的采集脚本生成，不手改。
- Kernel、DetMath 和现有战斗差分测试是逐位比较，保持逐位；不得放宽容差、跳过测试或把失败改成警告。

## 硬规则（构建、分析器和 CI 会拦）

- 零警告。禁止 `#pragma warning disable`，禁止调低分析器级别。
- 热路径（Kernel、Rules.Eve、Rules.Sample）禁止：LINQ、JSON、`Math`/`MathF` 超越函数和 FMA（用 `DetMath`）、
  `Random`、`DateTime`、`Guid`、`Stopwatch`、try/catch、可变静态字段、遍历 Dictionary/HashSet、
  字符串表示状态、防御性 `ToArray()`/`ToList()`。`Math.Sqrt/Min/Max` 等 IEEE 基础操作允许。
- 依赖只向下（ARCHITECTURE 第 3 节）。Kernel 公开 API 快照 `api/NEngine.Kernel.txt` 由测试比对，改它要在 issue 里提。
- C#/Python/PowerShell 单文件 ≤400 行，每行 ≤120 字符。
- 不改 `AGENTS.md`、`.github/`、`build/`、`Directory.Build.*`、`src/NEngine.Analyzers/`，除非 issue 明确要求。

## 配额（CI 统计 PR 的 diff，超了直接红）

- 手写测试新增行 ≤ 生产代码新增行。案例数据（`cases/`、`tests/fixtures/`）不计。测试净减少（新增 ≤ 删除）的 PR 不受此限。
- `test-fix` 标签仅豁免上述比例，且须所有变更的源、目标路径均为 `tests/` 下测试路径（不含 `tests/fixtures/`），
  PR 正文含 issue 引用（`#N`、`owner/repo#N` 或 GitHub `/issues/N` URL）。检查器从 `GITHUB_EVENT_PATH` 读取正文，
  缺失事件或引用不豁免；所引 issue 须说明错误或不稳定测试，由 PR 审查核实。其他检查仍适用。
- 所有变更均为 `.md` 的 PR 不接受；路径全部属于 `cases/DEVIATIONS.md`、`docs/ARCHITECTURE.md`、
  `docs/script-api/**` 的组合，或带 `arch` 标签时，豁免此项。`AGENTS.md` 仍须用户批准并带 `arch` 标签。
- 不新增 `docs/` 下的 Markdown（`docs/ARCHITECTURE.md`、`docs/script-api/**` 除外），
  不提交 `docs/requests/`、`docs/history/`、`evidence/`。上述例外不豁免其他路径、参考文件检查；保护路径仍须 `arch`。
- `ne check` 通过数不低于 main。

## 不要防御性编程

正确性由类型、准入和比对保证，不靠运行时层层检查。

| 不要这样写 | 应该这样写 |
|---|---|
| 对已准入的参数做 null、范围、重复检查 | 用 `Admitted*` 类型或编译数据作参数 |
| 为了"安全"复制数组或对象 | 编译数据不可变，直接引用 |
| `catch (Exception)` 后返回默认值 | 预期内的失败用返回值表达；预期外的让它崩溃 |
| 找不到时返回 0 或 null 继续 | 准入阶段拒绝不支持的输入 |
| `if (x is null) throw` 之类的保险 | 写成 `Invariant`，Release 不执行 |
| 数值异常时夹紧或改写 | 除零、非有限值等确定地失败 |

拿不准就写成 `Invariant`。
