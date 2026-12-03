# Korlo · Unity 适配（com.loyssen.korlo）

UPM 包。核心在 `../KorloCore`；`Runtime/Core/` 是从核心生成的副本，不手改。

## 结构

| 路径 | 内容 |
| --- | --- |
| `Runtime/Core/` | 核心生成副本（C# 9 + netstandard2.1） |
| `Runtime/Unity/` | 适配层：装配入口、组件基类、生命周期桥接、更新分发、原生库装载 |
| `Editor/` | 编辑器工具（装配校验） |
| `Tests/` | Unity Test Framework（EditMode / PlayMode） |
| `Samples~/MinimalDemo/` | 最小示例 |
| `ProjectTemplate~/` | 项目模板 |
| `ci~/` | Unity 之外的门禁工程（编译核心 + 跑单测） |

依赖方向：游戏 → `Korlo.UnityGame` → `Korlo.Core`。

## 安装

`Window → Package Manager → + → Add package from git URL`：

```text
https://github.com/loyssen/Korlo.git?path=/Unity
```

需要 Unity 2022.3 或更高；开发机验证版本 6000.3.29f1。

## 门禁

```bash
dotnet build Unity/ci~/Korlo.Core.Net/Korlo.Core.Net.csproj
dotnet test  Unity/ci~/Korlo.Core.Tests/Korlo.Core.Tests.csproj
dotnet build Unity/ci~/Korlo.Unity.Compile/Korlo.Unity.Compile.csproj
```

## 与核心的差异

`Runtime/Core` 由 `scripts/port-core.py` 从 `../KorloCore` 生成，差异限于编译档位：

| 项 | 核心（.NET 8） | 本包（Unity 档位） |
| --- | --- | --- |
| 命名空间 | 文件作用域 | 块级 |
| using | 隐式 | 逐文件显式 |
| JSON | `System.Text.Json` 替代实现 | `MiniJson` |
| 判空 / 随机 / 原生库 | .NET 6+ API | 显式实现 |

含上游专有 API 的文件由脚本跳过，手工维护。

## 验证状态

- `Runtime/Core`：ci 工程编译 0 错误、核心单测 194 项通过
- `Runtime/Unity`、`Editor`：离线编译 0 错误，**未在 Unity Editor 内运行验证**
