# Korlo（柯络）

> 当前版本：v0.6-native-and-diagrams

多引擎游戏开发框架：**一份纯 C# 核心 + 每引擎一个适配 + Obsidian 文档/数据体系（多维表格）**，
配套项目管理与开发规范，供开发者与 AI 协作开发游戏。当前适配 Godot（4.6 mono）与 Unity。

## 目录结构

| 目录 | 内容 |
|------|------|
| `Framework/KorloCore` | 框架核心——纯 C#、无引擎依赖、可单元测试（分层架构 / 模块系统 / 事件 / 数据） |
| `Framework/KorloGodot` | 引擎框架层——Godot 适配（Node 基类 / 场景桥接 / 生命周期） |
| `Framework/KorloUnity` | 引擎框架层——Unity 适配（UPM 包 `com.loyssen.korlo`：Module/System 组件、装配入口、编辑器校验） |
| `project.godot` + `Game` / `Assets` / `GameData` / `Scripts` | **Godot 引擎工程**（仓库根即 Godot 项目根，见下方约束） |
| `Games/<引擎>` | 以后**不占用仓库根**的引擎工程（如 Unity 游戏）放这里，各自独立 |
| `Tests` | 单元测试（KorloCore 优先，跨引擎共用） |
| `Doc` | Obsidian 库：GamePlan 策划需求 / GameDD 详细设计 / GameDM 开发管理 / GameData 多维表格数据 |
| `Native` | Rust 玩法算法层（Gameplay 模块系统算法，引擎无关） |

依赖方向：`Game → 对应适配层（KorloGodot / KorloUnity）→ KorloCore`；
`KorloCore` 禁止引用任何引擎类型；引擎适配之间互不引用。

**分区规则**：`Framework/` 只放框架；`Doc/`、`Native/`、`Tests/` 是跨引擎共享层。

### 为什么 Godot 工程在仓库根

Godot 的 .NET 构建靠「向上查找 `project.godot`」定位项目根，把 C# 程序集统一输出到
`<项目根>/.godot/mono/temp/bin`。因此 `Framework/KorloGodot`（Godot 适配层）**必须与
`project.godot` 同树**——把 Godot 工程整体下移到 `Games/` 会让它脱离项目根、程序集落到自己的
`.godot` 里，运行期所有 C# 脚本都报「associated class could not be found」。实测验证过这条约束。

所以：Godot 工程占根；Unity 以 UPM 包形式在 `Framework/KorloUnity`，靠包内 `.gdignore`
让 Godot 跳过扫描（UPM 侧忽略 `ci~`/`Samples~`）；将来 Unity 游戏工程没有这个约束，可以放 `Games/Unity`。

**一个仓库，多种引擎适配**：核心只有一份，每个引擎一个适配工程（`Framework/<引擎>`），
新增引擎照此结构添加（C# 引擎直接复用 `KorloCore`，非 C# 引擎自行封装）。
引擎适配之间互不引用；任何跨引擎的通用机制必须下沉到 `KorloCore`。

## 环境要求

- Godot 4.6 **mono/.NET 版**（注意：标准版不支持 C#）
- .NET SDK 8+（面向 net8.0）
- Rust 工具链（Native 层）
- Python 3（数据管线与文档检查均使用标准库）

## 常用命令

```bash
dotnet build Korlo.sln        # 构建全部 C# 工程
dotnet test                   # 跑单元测试
python Scripts/gate.py        # 文档/工具测试 + 导出 + 构建/单测 + Demo/初始化契约探针
godot-mono --headless --path . --quit-after 95   # 无头跑 Demo 场景
```

门禁主体为 Python 标准库实现，不依赖 Bash、grep 或系统 timeout；Linux 若只有 `python3` 命令，使用 `python3 Scripts/gate.py`。原 `Scripts/gate.sh` 仅转发到同一实现。

Windows PowerShell 可指定 Godot **.NET 版**的可执行文件（路径含空格时加引号）：

```powershell
python Scripts/gate.py --godot "C:/Tools/Godot/Godot_v4.6.3-stable_mono_win64_console.exe"
```

也可设置 `GODOT_BIN`；优先级为 `--godot` → `GODOT_BIN` → PATH 中的 `godot-mono`/`godot`。子进程使用当前 Python 解释器，脚本从任意工作目录调用都以仓库根执行。

当前 Demo 的 `NativeLoader` 仍固定加载 Linux `.so`，因此 Windows 完整冒烟还需要另行适配原生库产物与装载路径；Python 入口跨平台不表示整个 Demo 已完成 Windows 适配。

## 数据管线

策划在 Obsidian 多维表格（`Doc/GameData/DuoWei/*.duowei`）编辑数据 → 导出直出 → 运行时按需灌装：

```bash
python3 Doc/GameData/tools/Program/data_converter.py   # 导出（FAIL=0 才算过）
```

- **json 产物** → `res://GameData/`（运行时加载位，随 commit 提交）
- **生成 C#** → `Game/Data/{Actor,Core,Data,Enum,Event}/`（生成类：ActorData 派生的模板类 + 事件/枚举/条件结构）
- **单侧导出**：`--only json` / `--only cs`（缺省两者都导）；路径配置以项目根为基准（config 的 `root`）
- **运行时**：数据域 `OnDataInit` 挂懒灌装器（`RegisterLazyFill<T> + JsonTemplateLoader`），
  系统声明的类型首次 `EnsureLoaded` 时才读 json——未声明的类型永不加载
- 管线配置：`Doc/GameData/tools/config.json`（输出目录 / 生成命名空间 `Korlo.Core` / 向量命名空间 `Godot`）
- 编辑指引详见 `Doc/GameData/README.md`

## 游戏初始化参数

策划在 `Doc/GameData/DuoWei/游戏参数表.duowei` 编辑名称、数值类型和值；配置 `game_params` 将其导出到 `GameData/GameParams.json`。
游戏装配根通过 `UtilityTypes` 声明工具，`ConfigureUtilities` 装载 `GameParams`，数据与模块在初始化入口用 `Get<T>(名称)` 读取默认值。
参数含义和单位由游戏决定，运行状态使用各自实例，不改参数工具。实体具体配置仍由实体模板拥有。

文档入口：`Doc/文档地图.md`；结构检查：`python3 Scripts/check_docs.py`。
