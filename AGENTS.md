# AGENTS.md — Korlo 仓库协作总纲

> AI 会话与开发者的仓库级入口：项目地图、命令、纪律与文档职责。
> **框架行为规范的唯一权威是 [框架设计文档.md](框架设计文档.md)**——改框架行为必须同步该文档与测试。

## 项目是什么（一句话）

一份纯 C# 核心 + 多个引擎适配（Godot / Unity / 以后其他 C# 引擎），同一仓库维护。

## 项目是什么

Korlo（柯络）：多引擎游戏开发框架 = **KorloCore 纯核心** + **各引擎适配目录** + Obsidian 文档/数据体系。

**目录语义（硬约束）**：`KorloCore` 是唯一核心，排在最前；`Godot`、`Unity` 是它的适配目录，
之后新增引擎照此并列（如 `Unreal`）。适配目录只做引擎适配，不实现跨引擎机制。

当前承载：Godot 4.6 mono 演示游戏（鱼游戏，使用真实管线数据）与 Unity 适配包。

## 目录地图

| 路径                                                               | 内容                                                      | 约束                                                                                                             |
| ------------------------------------------------------------------ | --------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------- |
| `KorloCore`                                                        | 框架核心（纯 C#：架构中枢/分层/事件/Gameplay 数据域/Kit） | **禁止引用任何引擎类型**；公开类型须有单元测试                                                                   |
| `Godot`                                                            | Godot 引擎适配层（节点形态/更新分发）                     | 只做引擎适配；通用机制下沉 Core，具体玩法归 Game                                                                 |
| `Unity`                                                            | Unity 引擎适配层（UPM 包 `com.loyssen.korlo`）            | 同上；`Runtime/Core` 由 `scripts/port-core.py` 从 KorloCore 生成，**不手改**；包内 `.gdignore` 让 Godot 跳过扫描 |
| `Godot/project.godot` / `Game` / `Assets` / `GameData` / `Scripts` | **Godot 引擎工程**（`Godot/` 即 Godot 项目根）               | Godot 的 C# 程序集必须与 `project.godot` 同树（`Godot/KorloGodot` 因此不能外移）；`res://` 相对 `Godot/`                  |
| `框架设计文档.md`                                                  | 框架宪法                                                  | 行为变更须同步（§8.2 多工程装配 / §九 引擎边界约定尤须遵守）                                                     |
| `Godot/Game`                                                       | Godot 游戏层（节点/数据/场景）                            | 场景引用的脚本必须位于主程序集（桩类形态，§8.2-3）                                                               |
| `Godot/Game/Data/{Actor,Core,Data,Enum,Event}`                     | 数据管线生成类                                            | **勿手改**（data_converter 生成）                                                                                |
| `Godot/GameData`                                                   | 管线 json 产物（res:// 运行时加载位）                     | **勿手改**，随 commit 提交                                                                                       |
| `Godot/Doc`                                                        | Obsidian 文档库（.gdignore 对引擎隐藏）                   | 各目录自持 AGENTS 规范                                                                                           |
| `Godot/Doc/GameData`                                               | 数据管线源头与工具                                        | `Doc/GameData/AGENTS.md`（含转换规则引用）；`.duowei` 是唯一编辑源                                               |
| `Tests/KorloCore.Tests`                                            | Core 单元测试（RollForward=Major）                        | 新公开类型须补测试                                                                                               |
| `Godot/Native`                                                     | Rust 玩法算法层（P/Invoke，产物 so 提交在 `Native/lib/`） | 引擎无关纯计算；算法无状态、随机数调用方传入                                                                     |
| `Godot/Assets`                                                     | 美术/音频/剧情资产                                        | 制作规范文档在 Doc 库                                                                                            |

## 常用命令

```bash
dotnet build Korlo.sln                              # 构建全部 C# 工程
dotnet test                                         # 单元测试
godot-mono --headless --fixed-fps 60 --path Godot --quit-after 800   # 无头跑 Demo（自跑模式）
python3 Godot/Scripts/check_docs.py                 # 文档元数据/来源/链接检查
python3 Godot/Doc/GameData/tools/Program/data_converter.py  # 数据管线导出（FAIL=0 才算过）
python Godot/Scripts/gate.py                        # 全量门禁（构建+测试+导出+冒烟）
```

## Code contracts / 代码纪律

1. Keep dependencies `引擎工程 → 该引擎适配 → KorloCore`（Godot: `Godot/Game → Godot/KorloGodot → KorloCore`；Unity: `Unity → KorloCore`）。Core must not reference engine types. Put generic mechanisms in `KorloCore`, engine adaptation in `Godot/KorloGodot` or `Unity`, and game-specific rules in the engine's `Game`.
2. Follow the framework's layering contract (§二): Controllers mutate gameplay state through Commands; presentation operations may call Systems/Modules directly. Notify state changes through Events/BindableProperty. Upper layers may access lower layers; lower layers must not acquire upper layers.
3. Scene-referenced scripts must belong to the main game assembly. Use concrete game subclasses of the adapter's node base classes (§8.2-3).
4. Translate engine signals once at the engine boundary; use architecture events for internal business communication (§九).
5. Tie persistent node subscriptions to `UnRegisterWhenNodeExitTree`. Track per-spawn subscriptions of pooled entities with `Lifetime.Track`; recycling ends that lifetime.
6. Framework node forms use the `Node` suffix, such as `ModuleNode`. Game names may be short, such as `GameManager` and `DamageSystem`, and match scene nodes.
7. Write XML documentation comments in Chinese. Public API behavior changes require corresponding framework documentation and tests.

## Data pipeline contracts / 数据管线纪律

- Edit data in `.duowei`, the sole editable source. Regenerate `Generated/`, `GameData/`, and generated classes under `Game/Data/{Actor,Core,Data,Enum,Event}`; never hand-edit generated outputs.
- Export succeeds only with `FAIL=0`. Include generated artifacts with their source changes in the same task commit.
- Preserve lazy filling: data domains register `RegisterLazyFill<T>`; the first `EnsureLoaded` for a declared consumer type reads its JSON.
- Pipeline configuration lives in `Doc/GameData/tools/config.json` (output paths, `Korlo.Core` namespace, `Godot` vector namespace). Follow the GameData authority before changing the pipeline.

## 文档体系与职责（多会话协作）

| 目录                        | 职责                        | 规范                                                                  |
| --------------------------- | --------------------------- | --------------------------------------------------------------------- |
| `Doc/GamePlan`              | 策划需求                    | `Doc/GamePlan/AGENTS.md`（模板在 `Doc/GamePlan/模板/`）               |
| `Doc/新游戏起手式.md`       | 新游戏项目起手步骤          | 清内容/留规范的处置清单                                               |
| `Doc/文档地图.md`           | 全文档导航 + 演示层类型速查 | 框架类型速查在框架设计文档附录 A                                      |
| `Doc/GameDD`                | 详细设计（代码视角）        | `Doc/GameDD/AGENTS.md`（状态流转：策划中 → 开发中 → 已实现 ⇄ 修复中） |
| `Doc/GameDM`                | 开发管理与任务笔记          | `Doc/GameDM/模板/任务笔记模板.md`                                     |
| `框架设计文档.md` | 框架宪法                    | 改框架行为必须同步                                                    |

设计文档必须标注来源策划；功能文档 frontmatter `状态` 为跨会话实现状态权威；具体设计统一用 `来源策划: "[[GamePlan/...]]"`；
改文档必须同步更新 状态/版本/更新日期；策划变更时对应设计文档状态改 `修复中` 并同步内容。

## Git 规范（GitFlow 适配，多人标准）

> 按多人协作设计（AI 会话即员工，一个会话一个任务分支）；分支名英文，提交标题 ≤10 字中文。

### 分支模型

| 分支                                | 从      | 合到           | 命名示例                        | 规则                                                                                         |
| ----------------------------------- | ------- | -------------- | ------------------------------- | -------------------------------------------------------------------------------------------- |
| `main`                              | —       | —              | main                            | **发布线**：每个 commit 都可发布；只接受 release/hotfix 合入；不 force push / 不 rebase 历史 |
| `develop`                           | main    | —              | develop                         | **开发集成线**：日常合并目标；门禁全绿才进                                                   |
| `feature/*`                         | develop | develop        | `feature/kill-reward-two-stage` | 新功能                                                                                       |
| `fix/*`                             | develop | develop        | `fix/gameover-view-missing`     | 缺陷修复                                                                                     |
| `refactor/*` / `docs/*` / `chore/*` | develop | develop        | `refactor/move-core`            | 重构 / 文档 / 杂务（构建·工具·依赖）                                                         |
| `experiment/*`                      | develop | （可弃）       | `experiment/damage-algo`        | **研发试验田**：允许门禁红、允许烂尾；结论必须写回任务笔记                                   |
| `release/<版本>`                    | develop | main + develop | `release/v0.5`                  | **发布预备**：只做版本收尾（版本号/文档同步/小修）；完成 = 合 main 打 tag + 回合 develop     |
| `hotfix/*`                          | main    | main + develop | `hotfix/score-overflow`         | **线上紧急修复**：完成 = 合 main 补 tag + 回合 develop                                       |

### 提交规范

- 标题：**≤10 字中文**，动词开头（`修复特效队列死锁`）；正文中文说清改了什么+为什么（标题已尽可省）；
- 一个分支一个语义单元：分支内小步提交，合并用 `--no-ff`（保留任务边界与可回溯的文件清单）；
- 生成物（`GameData/`、`Game/Data/` 生成类）随分支一起走，合并时一起进。

### 发布流程（研发 → 开发 → 发布）

1. **研发**：`experiment/*` 验证方向，结论写任务笔记后分支可弃；
2. **开发**：任务分支实现 → 门禁全绿 → 合 `develop`；develop 常绿随时可发布；
3. **发布**：里程碑到点 → develop 拉 `release/<版本>` 收尾 → 合 `main` + 打 tag（`v<主>.<次>-<里程碑名>`）
   → 回合 develop。**tag 由负责人确认**（AI 可提议不代打）；框架行为破坏性变更主版本号 +1。

## Agent execution contract / AI 会话行为规范

1. **Verify before completion.** Require a successful full `python Scripts/gate.py` run before claiming complete/fixed/passing; inspect exit status plus test counts and smoke markers. Build alone is insufficient. Report visual or interaction checks that headless execution cannot establish as `待人验`.
2. **Preserve authorization and user work.** Confirm destructive deletion, overwrite, or reset operations and external actions such as push/release; the AI never creates release tags. Existing explicit user authorization remains valid. Regenerate outputs through the pipeline. Stage only task-owned changes.
3. **Report evidence faithfully.** State failures, skipped checks, and uncertainty explicitly. Do not turn a proposal or an agent report into a claim of verified implementation.
4. **Coordinate editor buffers.** Before editing, remind the user to close matching Godot tabs; stale saves can overwrite external edits. Commit verified edits promptly. If a change disappears, check for stale-buffer writes first.
5. **Recover context from files.** Read this file → `Doc/文档地图.md` → framework authority when relevant → the current task record. Persist cross-session progress in the task record; its frontmatter is authoritative, not chat memory.
6. **Maintain assigned work.** A directly assigned agent may maintain its own task record. Multi-role work follows `Doc/GameDM/README.md`; record technical completion separately from owner acceptance of the experience.
7. **Use judgment within scope.** Decide routine implementation details locally. Ask about unresolved requirements, material architecture tradeoffs, numerical semantics, destructive actions, or external publication; do not reopen decisions already made by the user.

## Role routing and handoff / 角色与交接

Use installed role skills when relevant: `game-designer` for gameplay rules/numerical design, `engineer` for implementation and verification, `designer` for UI/visual specifications, and `artist-3d` for 3D assets. `game-dev` defines the team workflow; `task-coordinator` owns authorized delegation and integration. A role assignment does not guarantee a tool exists.

Delegate independent work with explicit editable files, dependencies, interface contracts, and acceptance evidence. Assign one writer to each shared scene/schema/configuration file; other roles deliver independent resources or proposals to its integration owner. Use the actual host tools and reuse suitable idle agents through an operation that starts a new turn.

Write machine-facing role/task instructions in concise English. Respond to the user in Chinese unless requested otherwise. Preserve Chinese filenames, data keys, frontmatter fields, status values, and XML comments. Keep human-facing planning/design documents in Chinese. English wording is an instruction convention, not proof of model-weight activation.

## Task records and resumption / 任务记录与接续

For task tracking, read `Doc/GameDM/README.md` and use its task-note template. Keep the task's plan, checklist, ownership, evidence, and handoff in one note under `Doc/GameDM/任务/`. Do not create parallel TODO/PLAN/HANDOFF files for the same work. At handoff, identify the exact note path; on resumption, verify its claims against the working tree and actual artifacts. Shared notes have one writer, normally the coordinator.

AGENTS.md owns persistent instructions; SKILL.md owns reusable methods; task notes own current progress; design documents own domain behavior. Reference the relevant owner instead of copying its content. Human-facing notes remain Chinese; machine-facing dispatch contracts may be English. Ordinary Markdown names are not automatic loading hooks.

## 设计图

- 流程/状态关系优先 Mermaid（Obsidian 原生渲染）；简单列表无需图。
- 品牌化 SVG 按实际交付需求制作；diagram-design 为可选外部技能，使用前确认可用，不作为文档编写的前置依赖。
- 图示必须与正文契约一致，不独立维护另一份权威；正式资源与程序接入规范见 `Doc/GamePlan/模板/反馈资源接入策划模板.md`。

## 强制规则路由

> Before operating in a routed area, read the listed authority. Nested rules are not automatically injected; this routing step is required.

| 操作范围                 | 必读规范                                   |
| ------------------------ | ------------------------------------------ |
| `Doc/GamePlan/` 任何文件 | `Doc/GamePlan/AGENTS.md`                   |
| `Doc/GameDD/` 任何文件   | `Doc/GameDD/AGENTS.md`                     |
| `Doc/GameData/` 任何文件 | `Doc/GameData/AGENTS.md`（含转换规则引用） |
| `KorloCore/` 或适配目录任何代码 | `框架设计文档.md` |
| `Game/Data/` 生成类      | `Doc/GameData/AGENTS.md`（生成物勿手改）   |
| `Native/` Rust 代码      | `Native/README.md`                         |

## Task workflow / AI 会话工作法

1. Create a task note in `Doc/GameDM/任务/` using the existing template (`type/status/requester/start/depends`). Start a matching task branch from `develop` using the repository's branch prefixes.
2. Implement and test against the design and this contract. Experimental branches may have failing gates, with findings recorded honestly.
3. Run `python Scripts/gate.py` (documents, tools, export, build, unit tests, and smoke checks); inspect the complete result.
4. Merge into local `develop` with `--no-ff` after the gate passes.
5. Set task `status: done` only when the assigned scope is delivered; record artifacts and verification. Synchronize framework authority for behavior changes. Carry remaining work into a follow-up task. Propose milestone tags to the owner; do not create tags.
