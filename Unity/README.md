# Korlo · Unity 适配（com.loyssen.korlo）

Korlo 仓库的 **Unity 适配目录**：一个 Unity Package Manager（UPM）包 + 可直接使用的项目模板。
核心是**纯 C#、零引擎依赖**，Unity 侧只做适配。

> 核心在 `../KorloCore`（唯一实现源），Godot 适配在 `../Godot/KorloGodot`。
> 本目录的 `Runtime/Core` 是生成物（`scripts/port-core.py`），不手改。

## 包与仓库结构

| 路径 | 内容 |
| --- | --- |
| 本目录（= UPM 包根） | `package.json`：`com.loyssen.korlo`，最低 Unity 2022.3 |
| `Runtime/Core/` | **移植自上游 KorloCore 的纯 C# 核心**：分层架构、模块/系统/数据/工具容器、事件、绑定属性、对象池、极小 JSON 读取器。`noEngineReferences = true`，禁止引用任何 Unity 类型 |
| `Runtime/Unity/` | Unity 适配层：装配入口、MonoBehaviour 基类、生命周期桥接、场景扫描注册、原生库装载 |
| `Editor/` | 编辑器工具（装配校验等） |
| `Tests/` | Unity Test Framework 测试（EditMode / PlayMode） |
| `Samples~/MinimalDemo/` | 最小可运行示例（脚本 + 搭建说明） |
| `ProjectTemplate~/` | Unity 项目模板骨架（含以 git URL 依赖本包的 `Packages/manifest.json`） |
| `Documentation~/` | 文档：Godot→Unity 概念映射、UPM 使用说明 |
| `ci/` | Unity 之外的门禁工程：按 Unity 的编译档位（C# 9 + netstandard2.1 + 无隐式 using）编译核心并跑上游单元测试 |

依赖方向：**Game → `Korlo.UnityGame` → `Korlo.Core`**；下层不得获取上层；状态变更走 Command，状态通知走 Event / BindableProperty。

## 在 Unity 里安装

`Window → Package Manager → + → Add package from git URL`：

```
https://github.com/loyssen/Korlo.git?path=/Unity
```

或写进 `Packages/manifest.json`：

```json
{ "dependencies": { "com.loyssen.korlo": "https://github.com/loyssen/Korlo.git?path=/Unity" } }
```

需要 Unity **2022.3 LTS 或更高**（本包按 C# 9 / .NET Standard 2.1 编译）。
实际项目在 **Unity 6000.3.29f1（Unity 6.3）** 上使用，兼容性按该版本验证。

## 环境与门禁

- Unity 6000.3.29f1（Unity 6.3，开发机实际使用版本）；包声明的最低版本是 2022.3
- 在 Unity 之外验证核心（不需要 Unity、不需要联网）：

```bash
dotnet build ci~/Korlo.Core.Net/Korlo.Core.Net.csproj     # 按 Unity 档位编译核心
dotnet test  ci~/Korlo.Core.Tests/Korlo.Core.Tests.csproj # 上游单元测试（166 项）
```

这两条命令是**移植是否走样的判据**：任何 Unity 编译不了的写法都会先在 `dotnet build` 里失败。

## 与上游的差异（移植记录）

核心源码来自上游 Godot 版，为适配 Unity 的编译档位做了如下机械/等价改动（不改变公共 API 与行为）：

| 项 | 上游（.NET 8 / Godot） | 本包（Unity 档位） | 原因 |
| --- | --- | --- | --- |
| 命名空间写法 | 文件作用域 `namespace X;`（C# 10） | 块级 `namespace X { }`（C# 9） | Unity 的 C# 语言版本为 9 |
| 隐式 using | 工程开启 `ImplicitUsings` | 逐文件显式 `using` | Unity 没有隐式 using（由 `ci~/Korlo.Core.Net` 卡住） |
| JSON | `System.Text.Json` | `Kit/Json/MiniJson.cs`（零依赖、保留数字原文、按声明类型延迟解析） | `System.Text.Json` 不属于 .NET Standard 2.1，Unity 不自带 |
| 参数判空 | `ArgumentNullException.ThrowIfNull` | 显式 `if (x == null) throw ...` | .NET 6+ API |
| 随机数 | `Random.Shared` | 每线程一个 `Random`（`[ThreadStatic]`） | .NET 6+ API |
| 原生库符号解析 | `NativeLibrary.GetExport` | `Native/NativeInterop.cs`（`dlsym` / `GetProcAddress`，跨三平台） | `NativeLibrary` 是 .NET Core 类型 |

## 同步工具

本包位于 Korlo 主仓库 `Unity`，与核心同仓。`KorloCore` 是唯一实现源，
本包的 `Runtime/Core` 由脚本生成：

```bash
cd Unity
python3 scripts/port-core.py to-unity   ../KorloCore  Runtime/Core
python3 scripts/port-core.py to-upstream Runtime/Core  ../KorloCore
```

Unity 内引用本包（推荐走 GitHub）：

```json
// 公开仓库
{ "com.loyssen.korlo": "https://github.com/loyssen/Korlo.git?path=/Unity" }
// 私有仓库走 SSH
{ "com.loyssen.korlo": "ssh://git@github.com/loyssen/Korlo.git?path=/Unity" }
```

或 `Window → Package Manager → + → Add package from git URL` 粘贴地址。
需要本机装 git；私有仓库还需 SSH key 免密。首次拉取会克隆整个仓库（约 70 MB），之后有缓存。

开发期要改包源码并即时生效，临时换本地路径：

```json
{ "com.loyssen.korlo": "file:../../../Korlo/Unity" }
```

> **`file:` 相对路径的基准是 `Packages/` 目录，不是项目根。**
> 写少一级会解析到项目根外面，Package Manager 报 `The file [.../package.json] cannot be found`。

只做机械改写（文件作用域 ↔ 块级 namespace、显式 using 补齐）；遇到
`System.Text.Json`/`ThrowIfNull`/`Random.Shared`/`NativeLibrary` 直接拒绝，要求人工处理。
往返转换后 `diff -r` 应为空，可作为同步正确性的判据。

## 验证状态（如实记录）

- ✅ `Runtime/Core`：按 Unity 档位编译 **0 警告 0 错误**；上游 **166 项单元测试全部通过**。
- ⏳ `Runtime/Unity`、`Editor/`、模板：**尚未在 Unity Editor 内验证**（本机没有可远程使用的 Editor 会话）。落地后请用 `Window → General → Test Runner` 与打开模板项目各自验证一遍。
- ⚠️ 包版本 `0.1.0`：适配套件尚未补齐，暂不建议对外发布。

## 许可

尚未添加 LICENSE（待主人决定许可证）。仓库当前为私有。
