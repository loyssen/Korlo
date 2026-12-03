# Korlo

多引擎游戏框架：**一份纯 C# 核心 + 每引擎一个适配**。核心不引用任何引擎类型。

## 结构

| 路径 | 内容 | 命名空间 |
| --- | --- | --- |
| `KorloCore/` | 纯 C# 核心：分层、模块层、事件、数据、Kit | `Korlo.Core` |
| `Godot/KorloGodot/` | Godot 4.x 适配 | `Korlo.GodotGame` |
| `Unity/` | Unity 适配（UPM `com.loyssen.korlo`） | `Korlo.UnityGame` |
| `Tests/` | 核心单元测试 | — |
| `Doc/` | 文档体系（策划 / 设计 / 管理 / 数据） | — |
| `框架设计文档.md` | 架构基准 | — |

依赖方向：引擎工程 → 该引擎适配 → `KorloCore`。适配之间互不引用。

## 环境

- .NET SDK 8+
- Godot 4.x mono/.NET 版
- Unity 2022.3 LTS 或更高

## 命令

```bash
dotnet build Korlo.sln                                     # 全部工程
dotnet test  Tests/KorloCore.Tests/KorloCore.Tests.csproj  # 核心单测
```

## 安装

### Unity

```jsonc
"com.loyssen.korlo": "https://github.com/loyssen/Korlo.git?path=/Unity"
```

或 `Window → Package Manager → + → Add package from git URL`。

本地开发改包源码时，指向 `Korlo/Unity`（相对 `Packages/` 目录解析）：

```jsonc
"com.loyssen.korlo": "file:../../../Korlo/Unity"
```

`file:` 与嵌入式（复制到 `Packages/com.loyssen.korlo/`）可改源码；git URL 是只读克隆副本。

### Godot

`KorloCore/` 与 `Godot/KorloGodot/` 放入项目树（如 `addons/korlo/`），游戏 `.csproj` 引用两者：

```xml
<ProjectReference Include="addons/korlo/KorloCore/KorloCore.csproj" />
<ProjectReference Include="addons/korlo/KorloGodot/KorloGodot.csproj" />
```

Godot 靠向上查找 `project.godot` 定位输出目录，适配层须在项目树内。

## 数据管线

多维表格 `.duowei` → `data_converter` → JSON + C# 生成类。规范见 `Doc/GameData/AGENTS.md`。

## 来源与致谢

分层架构（Controller / Module / System / Data / Utility，
Command / Query / Event 分离，`ICanGet*` / `ICanSend*` 能力接口）
源自 [QFramework](https://github.com/liangxiegame/QFramework)（MIT）。

Korlo 的差异：

- System 层拆为 **Module（通用容器）+ System（专用逻辑）**；
- 增加引擎无关模块：Data、Device、Pawn、View、Flow、Inventory、Debug；
- 零依赖替代 .NET 6+ 专有 API，核心可跑 Unity 的 C# 9 档位；
- 引擎适配独立目录，核心不引用引擎类型。

代码为本仓库独立实现，未包含 QFramework 源码。

## 许可证

MIT，见 [LICENSE](LICENSE)。
