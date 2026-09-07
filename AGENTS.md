# AGENTS.md — Korlo 仓库协作总纲

> AI 会话与开发者的仓库级入口：项目地图、命令、纪律与文档职责。
> **框架行为规范的唯一权威是 [Framework/框架设计文档.md](Framework/框架设计文档.md)**——改框架行为必须同步该文档与测试。

## 项目是什么

Korlo（柯络）：游戏开发框架体系 = **C# 框架**（KorloCore 纯核心 + KorloGodot 引擎适配）
+ **Godot 4.6 mono 游戏层** + **Obsidian 文档/数据体系**（多维表格数据管线），供开发者与 AI 协作开发游戏。
当前承载演示游戏（鱼游戏，使用真实管线数据）。

## 目录地图

| 路径 | 内容 | 约束 |
|------|------|------|
| `Framework/KorloCore` | 框架核心（纯 C#：架构中枢/分层/事件/Gameplay 数据域/Kit） | **禁止引用任何引擎类型**；公开类型须有单元测试 |
| `Framework/KorloGodot` | 引擎适配层（节点形态/更新分发） | 只做适配，业务规则一律下沉 Core |
| `Framework/框架设计文档.md` | 框架宪法 | 行为变更须同步（§8.2 多工程装配 / §九 引擎边界约定尤须遵守） |
| `Game` | 游戏层（节点/数据/场景） | 场景引用的脚本必须位于主程序集（桩类形态，§8.2-3） |
| `Game/Data/{Actor,Core,Data,Enum,Event}` | 数据管线生成类 | **勿手改**（duowei_export 生成） |
| `GameData` | 管线 json 产物（res:// 运行时加载位） | **勿手改**，随 commit 提交 |
| `Doc` | Obsidian 文档库（.gdignore 对引擎隐藏） | 各目录自持 AGENTS 规范 |
| `Doc/GameData` | 数据管线源头（DuoWei 多维表格）与工具 | `.duowei` 是唯一编辑源 |
| `Tests/KorloCore.Tests` | Core 单元测试（RollForward=Major） | 新公开类型须补测试 |
| `Native` | Rust 玩法算法层（待接入） | 引擎无关纯计算 |
| `Assets` | 美术/音频/剧情资产 | 制作规范文档在 Doc 库 |

## 常用命令

```bash
dotnet build Korlo.sln                              # 构建全部 C# 工程
dotnet test                                         # 单元测试
godot-mono --headless --path . --quit-after 95      # 无头跑 Demo 场景
python3 Doc/GameData/tools/Program/duowei_export.py # 数据管线导出（FAIL=0 才算过）
./scripts/gate.sh                                   # 全量门禁（构建+测试+导出+冒烟）
```

## 代码纪律

1. **依赖方向** `Game → KorloGodot → KorloCore`；Core 零引擎引用（程序集边界即约束）；
2. **分层规则**（框架设计文档 §二）：Controller 变更状态必须走 Command；状态变更通知必须走
   Event/BindableProperty；上层可直接获取下层，下层不能获取上层；
3. **场景脚本必须住在主程序集**：框架节点基类（KorloGodot 库）经游戏层具体子类（桩类形态）进入场景；
4. **引擎边界三铁律**（§九）：信号守引擎边界（关口翻译一次）、事件管架构内部；
   判断口诀"这是谁的事"——引擎的事用信号，业务的事用架构事件；
5. 事件订阅挂在节点上的必须配 `UnRegisterWhenNodeExitTree`；
6. **命名**：框架层节点形态带 `Node` 后缀（`ModuleNode`，区分纯 C# 形态）；游戏层自由短名
   （`GameManager`/`DamageSystem`，与场景节点名对应）；
7. 注释用中文 XML 文档注释；public API 行为变更同步框架设计文档。

## 数据管线纪律

- `.duowei` 是唯一编辑源；`Generated/` 与 `GameData/` 全是生成物，手改会被下次导出覆盖；
- 导出 FAIL=0 才算过，产物随 commit 提交；
- 运行时**懒灌装**：数据域挂 `RegisterLazyFill<T>`，系统声明的类型首次 `EnsureLoaded` 才读 json；
- 管线配置：`Doc/GameData/tools/config.json`（输出目录/命名空间 Korlo.Core/向量命名空间 Godot）。

## 文档体系与职责（多会话协作）

| 目录 | 职责 | 规范 |
|------|------|------|
| `Doc/GamePlan` | 策划需求 | `Doc/GamePlan/AGENTS.md`（模板在 `Doc/GamePlan/模板/`） |
| `Doc/新游戏起手式.md` | 新游戏项目起手步骤 | 清内容/留规范的处置清单 |
| `Doc/文档地图.md` | 全文档导航 + 演示层类型速查 | 框架类型速查在框架设计文档附录 A |
| `Doc/GameDD` | 详细设计（代码视角） | `Doc/GameDD/AGENTS.md`（状态流转：策划中 → 开发中 → 已实现 ⇄ 修复中） |
| `Doc/GameDM` | 开发管理与任务笔记 | `Doc/GameDM/模板/任务笔记模板.md` |
| `Framework/框架设计文档.md` | 框架宪法 | 改框架行为必须同步 |

设计文档必须标注来源策划（`来源: [[GamePlan/...]]`）；frontmatter `状态` 为跨会话唯一权威；
改文档必须同步更新 状态/版本/更新日期；策划变更时对应设计文档状态改 `修复中` 并同步内容。

## 任务流（AI 会话工作法）

1. **立项**：`Doc/GameDM/任务/` 建任务笔记（frontmatter：type/status/requester/start/depends，
   见模板），写清背景与拍板；
2. **实现**：按设计文档与本文纪律写码 + 测试；
3. **门禁**：`./scripts/gate.sh` 全绿（构建 + 测试 + 导出 + Demo 冒烟）；
4. **收尾**：任务笔记 `status: done` 并补交付物/验证记录；涉及框架行为的同步框架设计文档；
   未尽事项转新任务笔记。
