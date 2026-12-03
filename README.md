# Korlo（柯络）

> 当前版本：v0.6-native-and-diagrams

多引擎游戏开发框架：**一份纯 C# 核心 + 每引擎一个适配 + Obsidian 文档/数据体系（多维表格）**，
配套项目管理与开发规范，供开发者与 AI 协作开发游戏。当前适配 Godot（4.6 mono）与 Unity。

## 目录结构

```text
Korlo/                     ← 框架仓库
  KorloCore/               ← 核心（纯 C#，一切从这里开始）
  Godot/                   ← Godot 适配 + Godot 引擎工程
  Unity/                   ← Unity 适配（UPM 包 com.loyssen.korlo）
  Tests/ 框架设计文档.md  Korlo.sln  README.md  AGENTS.md
```

| 目录 | 内容 |
|------|------|
| `KorloCore` | **框架核心**——纯 C#、无引擎依赖、可单元测试（分层架构 / 模块系统 / 事件 / 数据 / Kit） |
| `Godot/KorloGodot` | Godot 引擎适配（Node 基类 / 场景桥接 / 生命周期） |
| `Godot/` 其余 | **Godot 引擎工程**：`project.godot`、`Game`（业务层）、`Assets`、`GameData`、`Scripts`（门禁）、`Doc`（文档库）、`Native`（Rust 算法） |
| `Unity` | Unity 引擎适配（UPM 包 `com.loyssen.korlo`：Module/System 组件、装配入口、编辑器校验） |
| `Tests` | 单元测试（KorloCore 优先，跨引擎共用） |
| `框架设计文档.md` | 框架宪法（架构唯一权威） |

依赖方向：`引擎工程 → 该引擎适配目录 → KorloCore`，即
`Godot/Game → Godot/KorloGodot → KorloCore`、`Unity → KorloCore`。

**分区规则**：`KorloCore` 是唯一核心；`Godot/`、`Unity/` 各自只放该引擎的适配与工程；
适配之间互不引用，跨引擎通用机制必须下沉 `KorloCore`。

### 为什么 Godot 适配层与 Godot 工程同目录

Godot 的 .NET 构建靠「向上查找 `project.godot`」定位项目根，程序集统一输出到
`<项目根>/.godot/mono/temp/bin`。`Godot/KorloGodot` 与 `Godot/project.godot` 同树，向上能找到项目根，
构建才正常；把适配层挪出 `Godot/` 会让它自建 `.godot`、程序集分家，运行期所有 C# 脚本报
「associated class could not be found」（实测过）。`KorloCore` 在树外没问题——它是普通 .NET 工程，
产物由 `KorloGodot` 复制进 Godot 的输出目录。

Unity 侧没有这个约束：`Unity/` 是标准 UPM 包，`KorloCore` 通过 `scripts/port-core.py` 生成到
`Unity/Runtime/Core`。

## 环境要求

- Godot 4.6 **mono/.NET 版**（注意：标准版不支持 C#）
- .NET SDK 8+（面向 net8.0）
- Rust 工具链（Native 层）
- Python 3（数据管线与文档检查均使用标准库）

## 常用命令

```bash
dotnet build Korlo.sln        # 构建全部 C# 工程
dotnet test                   # 跑单元测试
python Godot/Scripts/gate.py        # 文档/工具测试 + 导出 + 构建/单测 + Demo/初始化契约探针
godot-mono --headless --path Godot --quit-after 95   # 无头跑 Demo 场景
```

门禁主体为 Python 标准库实现，不依赖 Bash、grep 或系统 timeout；Linux 若只有 `python3` 命令，使用 `python3 Godot/Scripts/gate.py`。原 `Godot/Scripts/gate.sh` 仅转发到同一实现。

Windows PowerShell 可指定 Godot **.NET 版**的可执行文件（路径含空格时加引号）：

```powershell
python Godot/Scripts/gate.py --godot "C:/Tools/Godot/Godot_v4.6.3-stable_mono_win64_console.exe"
```

也可设置 `GODOT_BIN`；优先级为 `--godot` → `GODOT_BIN` → PATH 中的 `godot-mono`/`godot`。子进程使用当前 Python 解释器，脚本从任意工作目录调用都以仓库根执行。

当前 Demo 的 `NativeLoader` 仍固定加载 Linux `.so`，因此 Windows 完整冒烟还需要另行适配原生库产物与装载路径；Python 入口跨平台不表示整个 Demo 已完成 Windows 适配。

## 导入到你的项目

### Unity（UPM 包）

包根是 `Unity/`，包名 `com.loyssen.korlo`。**推荐直接走 GitHub**：

```jsonc
// 主方式：GitHub 仓库的 Unity 子目录
"com.loyssen.korlo": "https://github.com/loyssen/Korlo.git?path=/Unity"

// 仓库私有时的 SSH 写法（本仓库当前是私有）
"com.loyssen.korlo": "ssh://git@github.com/loyssen/Korlo.git?path=/Unity"
```

或在 Unity 里：`Window → Package Manager → + → Add package from git URL`，粘贴上面的地址。

- 需要本机装 **git**；私有仓库走 SSH 时还需 **SSH key 免密可读**（`ssh -T git@github.com` 通过）。
- 首次拉取会把整个仓库克隆进 `Library/PackageCache`（约 70 MB，含 Godot 工程），之后有缓存。
- 更新：Package Manager 里点 Refresh，或改 URL 后的 ref（如 `#v0.2.0`）。

开发期想让改动即时生效，可临时换成本地路径：

```jsonc
"com.loyssen.korlo": "file:../../../Korlo/Unity"
```

> **`file:` 的相对路径从 `Packages/` 目录算，不是项目根。**
> 例：项目在 `~/Projects/Unity/azure-defense` → `Packages` 在它下面，
> 到 `~/Projects/Korlo/Unity` 是 `../../../Korlo/Unity`（少写一级就会解析到 `~/Projects/Unity/Godot/...` 然后报找不到）。

离线或要改包源码时：把 `Unity/` 复制成 `Packages/com.loyssen.korlo/`（嵌入式，升级要手动同步）。

**选哪种取决于你要不要改包源码**：

| 场景 | 用法 | 机制 |
| --- | --- | --- |
| 要随时改 Unity 适配 | `file:` 指向 `Korlo/Unity` | 软引用，改完 Unity 即时重编译 |
| 只消费固定版本 | git URL（可加 `#v0.2.0` 锁版本） | 克隆到 `Library/PackageCache/com.loyssen.korlo@<hash>`，只读副本 |
| 项目自带源码、离线 | 复制到 `Packages/com.loyssen.korlo/` | 项目内文件，随项目提交，升级手动同步 |

> git URL 拿到的不是原目录：`Library/PackageCache` 里那份是克隆副本，直接改它会在 Refresh 时被覆盖。
> 「随时改框架」只能走 `file:` 或嵌入式；两者切换就是改 manifest 里的一行。

导入后检查：Package Manager 里能看到 `Korlo`（来源 Local 或 Git），
Console 没有 `cannot be found`，项目里出现 `Korlo.Core` / `Korlo.UnityGame` 两个程序集。
最低 Unity 2022.3；实际在 **Unity 6000.3.29f1** 上使用。

### Godot

`Godot/` 本身就是完整工程，直接打开即可：

```bash
godot-mono --path ~/Projects/Korlo/Godot
# 或用 Godot 项目管理器 → 导入 → 选 Korlo/Godot/project.godot
```

**用框架做自己的 Godot 项目**：把 `KorloCore/` 与 `Godot/KorloGodot/` **放进你的 Godot 项目树内**
（复制或符号链接到如 `addons/korlo/`），然后在游戏的 `.csproj` 里：

```xml
<ProjectReference Include="addons/korlo/KorloGodot/KorloGodot.csproj" />
```

> **不要跨目录直接引用 `Korlo/Godot/KorloGodot`。** Godot 的 .NET SDK 靠向上查找
> `project.godot` 决定输出目录；`KorloGodot` 一旦在你的项目树外，它会自建 `.godot`、
> 程序集与游戏程序集分家，运行期所有 C# 脚本报 `associated class could not be found`（实测）。

Godot 侧细节（组件清单、装配要点、`[Export]` 限制）见 `Godot/KorloGodot/README.md`。

## 数据管线

策划在 Obsidian 多维表格（`Godot/Doc/GameData/DuoWei/*.duowei`）编辑数据 → 导出直出 → 运行时按需灌装：

```bash
python3 Doc/GameData/tools/Program/data_converter.py   # 导出（FAIL=0 才算过）
```

- **json 产物** → `res://GameData/`（运行时加载位，随 commit 提交）
- **生成 C#** → `Game/Data/{Actor,Core,Data,Enum,Event}/`（生成类：ActorData 派生的模板类 + 事件/枚举/条件结构）
- **单侧导出**：`--only json` / `--only cs`（缺省两者都导）；路径配置以项目根为基准（config 的 `root`）
- **运行时**：数据域 `OnDataInit` 挂懒灌装器（`RegisterLazyFill<T> + JsonTemplateLoader`），
  系统声明的类型首次 `EnsureLoaded` 时才读 json——未声明的类型永不加载
- 管线配置：`Godot/Doc/GameData/tools/config.json`（输出目录 / 生成命名空间 `Korlo.Core` / 向量命名空间 `Godot`）
- 编辑指引详见 `Godot/Doc/GameData/README.md`

## 游戏初始化参数

策划在 `Godot/Doc/GameData/DuoWei/游戏参数表.duowei` 编辑名称、数值类型和值；配置 `game_params` 将其导出到 `GameData/GameParams.json`。
游戏装配根通过 `UtilityTypes` 声明工具，`ConfigureUtilities` 装载 `GameParams`，数据与模块在初始化入口用 `Get<T>(名称)` 读取默认值。
参数含义和单位由游戏决定，运行状态使用各自实例，不改参数工具。实体具体配置仍由实体模板拥有。

文档入口：`Godot/Doc/文档地图.md`；结构检查：`python3 Godot/Scripts/check_docs.py`。
