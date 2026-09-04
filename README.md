# Korlo（柯络）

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
```
