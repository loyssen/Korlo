# Korlo（柯络）

> 当前版本：v0.6-native-and-diagrams

游戏开发框架体系：**C# 框架 + Obsidian 文档/数据体系（多维表格）+ Godot（C# 脚本）引擎**，
配套项目管理与开发规范，供开发者与 AI 协作开发游戏。

## 目录结构

| 目录 | 内容 |
|------|------|
| `Framework/KorloCore` | 框架核心——纯 C#、无引擎依赖、可单元测试（分层架构 / 模块系统 / 事件 / 数据） |
| `Framework/KorloGodot` | 引擎框架层——Godot 适配（Node 基类 / 场景桥接 / 生命周期） |
| `Game` | 游戏层——业务脚本与场景 |
| `Tests` | 单元测试（KorloCore 优先） |
| `Assets` | 资产：`Art` 美术 / `Audio` 音频 / `Story` 剧情资产（各线制作规范与设计文档在 `Doc` 库） |
| `Doc` | Obsidian 库：GamePlan 策划需求 / GameDD 详细设计 / GameDM 开发管理 / GameData 多维表格数据 |
| `Native` | Rust 玩法算法层（Gameplay 模块系统算法，引擎无关） |

依赖方向：`Game → KorloGodot → KorloCore`；`KorloCore` 禁止引用任何引擎类型。

## 环境要求

- Godot 4.6 **mono/.NET 版**（注意：标准版不支持 C#）
- .NET SDK 8+（面向 net8.0）
- Rust 工具链（Native 层）
- [uv](https://docs.astral.sh/uv/)（Doc/GameData 数据管线）

## 常用命令

```bash
dotnet build Korlo.sln        # 构建全部 C# 工程
dotnet test                   # 跑单元测试
./Scripts/gate.sh             # 全量门禁（构建+测试+导出+Demo 冒烟，提交前必跑）
godot-mono --headless --path . --quit-after 95   # 无头跑 Demo 场景
```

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
