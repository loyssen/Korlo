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
| `Framework/KorloGodot` | 引擎适配层（节点形态/更新分发） | 只做引擎适配；通用机制下沉 Core，具体玩法归 Game |
| `Framework/框架设计文档.md` | 框架宪法 | 行为变更须同步（§8.2 多工程装配 / §九 引擎边界约定尤须遵守） |
| `Game` | 游戏层（节点/数据/场景） | 场景引用的脚本必须位于主程序集（桩类形态，§8.2-3） |
| `Game/Data/{Actor,Core,Data,Enum,Event}` | 数据管线生成类 | **勿手改**（data_converter 生成） |
| `GameData` | 管线 json 产物（res:// 运行时加载位） | **勿手改**，随 commit 提交 |
| `Doc` | Obsidian 文档库（.gdignore 对引擎隐藏） | 各目录自持 AGENTS 规范 |
| `Doc/GameData` | 数据管线源头与工具 | `Doc/GameData/AGENTS.md`（含转换规则引用）；`.duowei` 是唯一编辑源 |
| `Tests/KorloCore.Tests` | Core 单元测试（RollForward=Major） | 新公开类型须补测试 |
| `Native` | Rust 玩法算法层（P/Invoke，产物 so 提交在 `Native/lib/`） | 引擎无关纯计算；算法无状态、随机数调用方传入 |
| `Assets` | 美术/音频/剧情资产 | 制作规范文档在 Doc 库 |

## 常用命令

```bash
dotnet build Korlo.sln                              # 构建全部 C# 工程
dotnet test                                         # 单元测试
godot-mono --headless --fixed-fps 60 --path . --quit-after 800   # 无头跑 Demo（自跑模式）
python3 Doc/GameData/tools/Program/data_converter.py # 数据管线导出（FAIL=0 才算过；--only json|cs 单侧）
./Scripts/gate.sh                                   # 全量门禁（构建+测试+导出+冒烟）
```

## 代码纪律

1. **依赖方向** `Game → KorloGodot → KorloCore`；Core 零引擎引用（程序集边界即约束）；
2. **分层规则**（框架设计文档 §二）：Controller 修改玩法状态必须走 Command；表现操作可直调系统/模块；状态变更通知必须走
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

## Git 规范（GitFlow 适配，多人标准）

> 按多人协作设计（AI 会话即员工，一个会话一个任务分支）；分支名英文，提交标题 ≤10 字中文。

### 分支模型

| 分支 | 从 | 合到 | 命名示例 | 规则 |
|------|----|------|---------|------|
| `main` | — | — | main | **发布线**：每个 commit 都可发布；只接受 release/hotfix 合入；不 force push / 不 rebase 历史 |
| `develop` | main | — | develop | **开发集成线**：日常合并目标；门禁全绿才进 |
| `feature/*` | develop | develop | `feature/kill-reward-two-stage` | 新功能 |
| `fix/*` | develop | develop | `fix/gameover-view-missing` | 缺陷修复 |
| `refactor/*` / `docs/*` / `chore/*` | develop | develop | `refactor/move-core` | 重构 / 文档 / 杂务（构建·工具·依赖） |
| `experiment/*` | develop | （可弃） | `experiment/damage-algo` | **研发试验田**：允许门禁红、允许烂尾；结论必须写回任务笔记 |
| `release/<版本>` | develop | main + develop | `release/v0.5` | **发布预备**：只做版本收尾（版本号/文档同步/小修）；完成 = 合 main 打 tag + 回合 develop |
| `hotfix/*` | main | main + develop | `hotfix/score-overflow` | **线上紧急修复**：完成 = 合 main 补 tag + 回合 develop |

### 提交规范

- 标题：**≤10 字中文**，动词开头（`修复特效队列死锁`）；正文中文说清改了什么+为什么（标题已尽可省）；
- 一个分支一个语义单元：分支内小步提交，合并用 `--no-ff`（保留任务边界与可回溯的文件清单）；
- 生成物（`GameData/`、`Game/Data/` 生成类）随分支一起走，合并时一起进。

### 发布流程（研发 → 开发 → 发布）

1. **研发**：`experiment/*` 验证方向，结论写任务笔记后分支可弃；
2. **开发**：任务分支实现 → 门禁全绿 → 合 `develop`；develop 常绿随时可发布；
3. **发布**：里程碑到点 → develop 拉 `release/<版本>` 收尾 → 合 `main` + 打 tag（`v<主>.<次>-<里程碑名>`）
   → 回合 develop。**tag 由负责人确认**（AI 可提议不代打）；框架行为破坏性变更主版本号 +1。

## AI 会话行为规范

1. **验证纪律**：声称"完成/修复/通过"前必须自证——`./Scripts/gate.sh` 全绿 + 关键输出摘录
   （测试数/冒烟日志）；只 build 不 test 不算验证；无头验证不了的（视觉/交互）明确标注"待人验"；
2. **修改安全**：删除/覆盖/重置类操作先确认；对外副作用（push/发布/tag）先确认且 AI 不代打 tag；
   不可逆操作加倍谨慎；生成物按管线纪律处置（重新生成而非手修）；
3. **诚实汇报**：失败说失败、跳过说跳过、不确定标注不确定；不粉饰输出；测试红了如实贴；
4. **编辑器协作**：负责人的 Godot 编辑器可能开着文件（旧缓冲保存会覆写外部修改）——
   动手前提醒关同名标签页，改完即时提交；负责人改完保存应知会 AI；
   发现"改了但没生效"先排查缓冲覆写；
5. **上下文恢复**：新会话阅读顺序 = 本文 → `Doc/文档地图.md` →（涉及框架）框架设计文档 →
   对应任务笔记；跨会话状态一律写任务笔记（frontmatter 状态为权威），不依赖聊天记忆；
6. **决策边界**：自决 = 实现细节、符合纪律的常规选择；必问 = 需求歧义、架构取舍、
   数值口径、破坏性操作、对外发布。

## 设计图（diagram-design 技能）

- 技能已安装：`~/.agents/skills/diagram-design/`（39 种图表类型，HTML+SVG 自包含输出）
- Korlo 品牌配置：项目根 `.diagram-design` 标记 → `~/.diagram-design/profiles/korlo.json`（深色 + 蓝色主强调）
- 产出验证：`python3 ~/.agents/skills/diagram-design/scripts/self_check.py <file>.html`
- **工作流**：Mermaid 代码块做草稿（Obsidian 原生秒渲染）→ 结构稳定后 diagram-design
  重绘为品牌化 SVG → `![[图名.svg]]` 嵌入正式文档
- 适合场景：架构图 / 流程图 / 状态机 / ER 图 / 时序图（GameDD 设计文档的可视化载体）
- 不适合场景：简单列表 / 一句话能说清的（技能哲学："最高质量的移动通常是删除"）

## 强制规则路由

> AI 在以下目录操作前，**必须先读对应的 AGENTS.md**（子目录规范不自动注入，
> 靠本表路由——跳过即违规）：

| 操作范围 | 必读规范 |
|---------|---------|
| `Doc/GamePlan/` 任何文件 | `Doc/GamePlan/AGENTS.md` |
| `Doc/GameDD/` 任何文件 | `Doc/GameDD/AGENTS.md` |
| `Doc/GameData/` 任何文件 | `Doc/GameData/AGENTS.md`（含转换规则引用） |
| `Framework/` 任何代码 | `Framework/框架设计文档.md` |
| `Game/Data/` 生成类 | `Doc/GameData/AGENTS.md`（生成物勿手改） |
| `Native/` Rust 代码 | `Native/README.md` |

## 任务流（AI 会话工作法）

1. **立项**：`Doc/GameDM/任务/` 建任务笔记（frontmatter：type/status/requester/start/depends，
   见模板）+ 从 develop 拉对应类型分支（分支名 = 前缀 + 任务英文名）；
2. **实现**：按设计文档与本文纪律在分支上写码 + 测试（experiment 分支门禁可红）；
3. **门禁**：`./Scripts/gate.sh` 全绿（构建 + 测试 + 导出 + Demo 冒烟）；
4. **合并**：`--no-ff` 合回 develop；
5. **收尾**：任务笔记 `status: done` 并补交付物/验证记录；涉及框架行为的同步框架设计文档；
   未尽事项转新任务笔记。里程碑到点时 AI 提议打 tag，负责人确认。
