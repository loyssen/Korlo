# AGENTS.md — Korlo Unity 适配协作总纲

本仓库是 **Korlo 游戏框架的 Unity 适配版**（UPM 包 + 项目模板）。
上游 Godot 版在 `~/Projects/Godot/Demo/Korlo`，其 `AGENTS.md` 与
`框架设计文档.md` 是架构基准；本文件只写本仓库特有的规则与差异。

## 一句话

纯 C# 核心（`Runtime/Core`，禁止引擎类型）+ Unity 适配层（`Runtime/Unity`）+ 编辑器工具 + 模板；
Godot 内容一律不进入本仓库。

## 目录地图

| 路径 | 职责 | 约束 |
| --- | --- | --- |
| `Runtime/Core/` | 架构中枢、分层规则、事件、绑定属性、Kit 工具、极小 JSON 读取器 | **纯 C#，禁止引用任何 Unity 类型**；公共类型须有测试 |
| `Runtime/Unity/` | MonoBehaviour 基类、装配入口、场景注册、生命周期桥接、原生库装载 | 只做引擎适配；通用机制下沉到 Core |
| `Editor/` | 编辑器校验与脚手架 | 不得在运行时被引用 |
| `Tests/` | Unity Test Framework（EditMode / PlayMode） | 与 `ci/` 的 xUnit 测试互补 |
| `ci/` | Unity 之外的门禁：按 Unity 档位编译核心 + 跑上游 xUnit 测试 | 保持零外部依赖 |
| `Samples~/`、`ProjectTemplate~/`、`Documentation~/` | 示例、模板、文档 | 以 `~` 结尾的目录 Unity 不导入 |

依赖方向：`Game → Korlo.UnityGame → Korlo.Core`。**下层不得获取上层**；
状态变更走 Command，通知走 Event / BindableProperty（详见上游设计文档）。

## 编译档位（硬约束）

编译档位按 **Unity 2022.3 基线 = C# 9 + .NET Standard 2.1 + 无隐式 using**（Unity 6.x 兼容该档位，
实际项目在 Unity 6000.3.29f1 上使用）。因此：

- 不用：文件作用域 namespace、`record`、`init`、`required`、集合表达式、`global using`；
- 不用：`Random.Shared`、`ArgumentNullException.ThrowIfNull`、`System.Text.Json`、`NativeLibrary`、
  `System.Half`、`TimeProvider` 等 .NET 6+ 专有 API；
- 每个文件写全 `using`（没有隐式 using）；
- 改动 `Runtime/Core/**` 后**必须**通过下面的门禁命令。

## 门禁命令

```bash
dotnet build ci~/Korlo.Core.Net/Korlo.Core.Net.csproj      # 按 Unity 档位编译核心
dotnet test  ci~/Korlo.Core.Tests/Korlo.Core.Tests.csproj  # 上游 166 项单元测试
```

Unity Editor 内的验证（本机无法远程执行，需人工）：
`Window → General → Test Runner` 跑 EditMode/PlayMode；并打开 `ProjectTemplate~` 确认装配可运行。

## 纪律

- **不手改生成物**：`Library/`、`Temp/`、`obj/`、`bin/`、生成的 `.csproj`/`.sln` 不入库。
- **核心与适配层分离**：任何「引擎相关」的判断都不许写进 `Runtime/Core`；
  需要引擎能力时，由适配层实现接口后注入。
- **不做静默兜底**：核心的既定语义是「未接线即抛清晰异常」（例如未注入原生库时调用算法）；
  适配层不得为「让它跑起来」而偷偷兜底。
- **测试**：核心新增公开类型须带测试；测试断言行为与错误语义，不只测快乐路径。
- **注释**：中文讲「为什么」；公共类型写 XML 文档注释；代码标识符英文。
- **Git**：不自动 commit、不自动 push（由主人决定）；提交信息用中文祈使句 + 变更清单。

## 与上游同步

本包与上游同仓：`korlo/KorloCore`（.NET 8 + 文件作用域 namespace + 隐式 using）。
**新机制一律先写上游**，再用脚本生成 Unity 档位（`Runtime/Core` 是生成物，不手改）：

```bash
cd Unity

# 上游 → Unity 档位（新目录/新文件）
python3 scripts/port-core.py to-unity ../KorloCore Runtime/Core

# Unity 档位 → 上游（只在需要回填时用）
python3 scripts/port-core.py to-upstream Runtime/Core ../KorloCore
```

脚本只做**机械等价改写**（namespace 写法、显式 using 补齐）；遇到
`System.Text.Json` / `ThrowIfNull` / `Random.Shared` / `NativeLibrary` 会直接报错退出，
那些文件必须人工移植。往返一致性可自检：

```bash
python3 scripts/port-core.py to-unity ../KorloCore /tmp/out && diff -r /tmp/out Runtime/Core   # 应无差异
```

同步时**逐文件对照**，
并遵守上表「与上游的差异」：命名空间写法、显式 using、以及四个 API 替换
（JSON / 判空 / 随机数 / 原生库解析）。差异只应存在于这张清单内，出现新差异要写进 README 的移植记录。
