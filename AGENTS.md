# AGENTS.md — Korlo 仓库协作总纲

> AI 会话与开发者的仓库级入口：目录地图、命令、纪律与文档职责。
> **框架行为规范的唯一权威是 [框架设计文档.md](框架设计文档.md)**——改框架行为必须同步该文档与测试。

## 游戏项目开发

Korlo（柯络）：多引擎游戏开发框架 = **KorloCore 纯核心** + **各引擎适配目录** + Obsidian 文档/数据体系。

**目录语义（硬约束）**：`KorloCore` 是唯一核心，排在最前；`Godot`、`Unity` 是它的适配目录，
之后新增引擎照此并列（如 `Unreal`）。适配目录只做引擎适配，不实现跨引擎机制。

当前承载：Godot 4.6 mono 演示游戏（鱼游戏，使用真实管线数据）与 Unity 适配包。

## 目录地图

| 路径                                                                                   | 内容                                                                       | 约束                                                                                           |
| -------------------------------------------------------------------------------------- | -------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------- |
| `KorloCore`                                                                            | 框架核心（纯 C#：架构中枢 / 分层 / 事件 / Gameplay 数据域 / 模块层 / Kit） | **禁止引用任何引擎类型**；公开类型须有单元测试                                                 |
| `Godot/KorloGodot`                                                                     | Godot 引擎适配（节点形态 / 更新分发）                                      | 只做引擎适配；通用机制下沉 KorloCore                                                           |
| `Godot/project.godot`、`Godot/Game`、`Godot/Assets`、`Godot/GameData`、`Godot/Scripts` | Godot 引擎工程（`Godot/` 即 Godot 项目根）                                 | Godot 的 C# 程序集必须与 `project.godot` 同树（`KorloGodot` 不能外移）；`res://` 相对 `Godot/` |
| `Unity`                                                                                | Unity 引擎适配（UPM 包 `com.loyssen.korlo`）                               | `Runtime/Core` 由 `scripts/port-core.py` 从 KorloCore 生成，**不手改**                         |
| `Tests/KorloCore.Tests`                                                                | Core 单元测试（RollForward=Major）                                         | 新公开类型须补测试                                                                             |
| `框架设计文档.md`                                                                      | 框架宪法                                                                   | 行为变更必须同步                                                                               |
| `Godot/Doc`                                                                            | Obsidian 文档库（`.gdignore` 对引擎隐藏）                                  | 各目录自持 AGENTS 规范                                                                         |
| `Godot/Doc/GameData`                                                                   | 数据管线源头与工具                                                         | `.duowei` 是唯一编辑源                                                                         |
| `Godot/Game/Data/{Actor,Core,Data,Enum,Event}`                                         | 数据管线生成类                                                             | **勿手改**（data_converter 生成）                                                              |
| `Godot/GameData`                                                                       | 管线 json 产物（res:// 运行时加载位）                                      | **勿手改**，随提交入库                                                                         |
| `Godot/Native`                                                                         | Rust 玩法算法层（P/Invoke，产物 so 在 `Native/lib/`）                      | 引擎无关纯计算；算法无状态、随机数由调用方传入                                                 |
| `Godot/Assets`                                                                         | 美术 / 音频 / 剧情资产                                                     | 制作规范在 Doc 库                                                                              |

## 常用命令

```bash
dotnet build Korlo.sln                                      # 构建全部 C# 工程
dotnet test                                                 # 单元测试
godot-mono --headless --fixed-fps 60 --path Godot --quit-after 800   # 无头跑 Demo
python3 Godot/Scripts/check_docs.py                         # 文档元数据 / 来源 / 链接检查
python3 Godot/Doc/GameData/tools/Program/data_converter.py  # 数据管线导出（FAIL=0 才算过）
python Godot/Scripts/gate.py                                # 全量门禁（构建 + 测试 + 导出 + 冒烟）
```

## 代码纪律

1. 依赖方向 `引擎工程 → 该引擎适配 → KorloCore`（Godot：`Godot/Game → Godot/KorloGodot → KorloCore`；Unity：`Unity → KorloCore`）。核心不得引用引擎类型；通用机制进 `KorloCore`，引擎适配进对应目录，具体玩法进该引擎的 `Game`。
2. 遵守分层契约（框架设计文档 §二）：Controller 改玩法状态走 Command，表现操作可直接调 System/Module；状态变化通知走 Event / BindableProperty。上层可调下层，下层不得反向获取上层。
3. 场景引用的脚本必须属于主游戏程序集，用适配层节点基类的具体游戏子类（§8.2-3）。
4. 引擎信号在引擎边界翻译一次；内部业务通信一律走架构事件（§九）。
5. 常驻节点的订阅与节点退出树绑定（`UnRegisterWhenNodeExitTree`）；池化实体的每次出场订阅用 `Lifetime.Track` 登记，回收即失效。
6. 适配层基类命名跟着引擎走：Godot 用 `Node` 后缀（`ControllerNode` / `ModuleNode` / `SystemNode`，它本来就有节点树）；Unity 用组件名（`Controller` / `ModuleHost` / `SystemBase`），不加 Node。游戏侧命名可以短（`GameManager`、`DamageSystem`），与场景对象一致。
7. XML 文档注释写中文；公共 API 行为变更必须同步框架文档与测试。

## 数据管线纪律

- 数据只在 `.duowei` 里改，它是唯一编辑源；生成物（`Generated/`、`GameData/`、`Game/Data/{Actor,Core,Data,Enum,Event}` 下的类）一律由导出器重建，**不手改**。
- 导出成功的判据是 `FAIL=0`；生成物必须与源表改动进同一个提交。
- 保持懒装载：数据域用 `RegisterLazyFill<T>` 登记，被声明的消费类型首次 `EnsureLoaded` 时读自己的 JSON。
- 管线配置在 `Godot/Doc/GameData/tools/config.json`（输出路径 / `Korlo.Core` 命名空间 / `Godot` 向量命名空间）。改管线前先读 GameData 目录的权威说明。

## 文档体系与职责（多会话协作）

| 目录                        | 职责                        | 规范                                                                              |
| --------------------------- | --------------------------- | --------------------------------------------------------------------------------- |
| `Godot/Doc/GameDesign`      | 策划需求                    | `Godot/Doc/GameDesign/AGENTS.md`（模板在 `模板/`）                                |
| `Godot/Doc/新游戏起手式.md` | 新游戏起手步骤              | 清内容 / 留规范的处置清单                                                         |
| `Godot/Doc/文档地图.md`     | 全文档导航 + 演示层类型速查 | 框架类型速查在框架设计文档附录 A                                                  |
| `Godot/Doc/GameDevolope`    | 详细设计（代码视角）        | `Godot/Doc/GameDevolope/AGENTS.md`（状态流转：策划中 → 开发中 → 已实现 ⇄ 修复中） |
| `Godot/Doc/GameManager`     | 开发管理与任务笔记          | `Godot/Doc/GameManager/模板/任务笔记模板.md`                                      |
| `框架设计文档.md`           | 框架宪法                    | 改框架行为必须同步                                                                |

设计文档必须标注来源策划；功能文档 frontmatter 的 `状态` 是跨会话实现状态的权威；具体设计统一写
`来源策划: "[[GameDesign/...]]"`；改文档必须同步更新 状态 / 版本 / 更新日期；策划变更时对应设计文档状态改
`修复中` 并同步内容。

## Git 规范（GitFlow 适配，多人标准）

> 按多人协作设计（AI 会话即员工，一个会话一个任务分支）；分支名英文，提交标题 ≤10 字中文。

### 分支模型

| 分支                                | 从      | 合到           | 命名示例                        | 规则                                                                                         |
| ----------------------------------- | ------- | -------------- | ------------------------------- | -------------------------------------------------------------------------------------------- |
| `main`                              | —       | —              | main                            | **发布线**：每个 commit 都可发布；只接受 release/hotfix 合入；不 force push / 不 rebase 历史 |
| `dev`                               | main    | —              | develop                         | **开发集成线**：日常合并目标；门禁全绿才进                                                   |
| `feat/*`                            | develop | develop        | `feature/kill-reward-two-stage` | 新功能                                                                                       |
| `fix/*`                             | develop | develop        | `fix/gameover-view-missing`     | 缺陷修复                                                                                     |
| `refactor/*` / `docs/*` / `chore/*` | develop | develop        | `refactor/move-core`            | 重构 / 文档 / 杂务（构建·工具·依赖）                                                         |
| `exp/*`                             | develop | （可弃）       | `experiment/damage-algo`        | **研发试验田**：允许门禁红、允许烂尾；结论必须写回任务笔记                                   |
| `release/<版本>`                    | develop | main + develop | `release/v0.5`                  | **发布预备**：只做版本收尾；完成 = 合 main 打 tag + 回合 develop                             |
| `hotfix/*`                          | main    | main + develop | `hotfix/score-overflow`         | **线上紧急修复**：完成 = 合 main 补 tag + 回合 develop                                       |

### 提交规范

- 标题 **≤10 字中文**，动词开头（`修复特效队列死锁`）；正文中文说清改了什么、为什么。
- 一个分支一个语义单元：分支内小步提交，合并用 `--no-ff`（保留任务边界与可回溯的文件清单）。
- 生成物（`GameData/`、`Game/Data/` 生成类）随分支一起走，合并时一起进。

### 发布流程

1. **研发**：`experiment/*` 验证方向，结论写任务笔记后分支可弃。
2. **开发**：任务分支实现 → 门禁全绿 → 合 `develop`；develop 常绿随时可发布。
3. **发布**：里程碑到点 → 从 develop 拉 `release/<版本>` 收尾 → 合 `main` + 打 tag
   （`v<主>.<次>-<里程碑名>`）→ 回合 develop。**tag 由负责人确认**（AI 可提议不代打）；
   框架行为破坏性变更主版本号 +1。

## AI 会话行为规范

1. **完成前先验证**：声称"完成/修好/通过"之前必须跑通一次完整的 `python Godot/Scripts/gate.py`，并检查退出码、测试数与冒烟标记；只构建过不算。无头环境验证不了的表现与手感，明确标为「待人验」。
2. **守住授权与用户的工作**：破坏性删除 / 覆盖 / 重置、以及推送 / 发布这类外部动作，先确认；AI 永不创建发布 tag。用户已有的明确授权继续有效。生成物一律经管线重建。只暂存本任务自己的改动。
3. **如实报证据**：失败、跳过的检查、不确定的地方都要写明；不把提议或子代理汇报说成已验证的实现。
4. **协调编辑器缓冲**：改文件前提醒用户关闭对应的 Godot 标签页，旧缓冲保存会覆盖外部修改；验证过的改动尽快提交。改动"消失"时先查旧缓冲写入。
5. **从文件恢复上下文**：依次读本文件 → `Godot/Doc/文档地图.md` → 相关时读框架宪法 → 当前任务笔记。跨会话进度写进任务笔记，其 frontmatter 是权威，不靠聊天记忆。
6. **维护自己那份工作**：被直接指派的 agent 可以维护自己的任务笔记。多角色协作按 `Godot/Doc/GameManager/README.md` 走；技术完成与负责人对体验的验收分开记录。
7. **范围内自行判断**：常规实现细节自己定；需求未定、架构取舍、数值语义、破坏性操作、对外发布要问；已经由用户拍板的决定不重开。

## 角色与交接

相关时使用已安装的角色技能：`game-designer`（玩法规则与数值）、`engineer`（实现与验证）、
`designer`（UI/视觉规范）、`artist-3d`（3D 资产）；`game-dev` 定义团队流程，
`task-coordinator` 负责被授权的派发与集成。角色分配不等于工具一定存在。

派发独立工作时写清：可改的文件、依赖、接口契约、验收证据。共享的场景 / 架构 / 配置文件只设一个写者，
其他角色交付独立资源或提案给集成人。使用当前真实的宿主工具，通过开启新回合的操作复用合适的空闲 agent。

面向机器的角色与任务指令用简洁英文写；对用户一律用中文回复。保留中文文件名、数据键、frontmatter 字段、
状态值与 XML 注释。面向人的策划 / 设计文档保持中文。英文只是指令书写约定，不代表切换了模型权重。

## 任务记录与接续

任务跟踪读 `Godot/Doc/GameManager/README.md`，用它的任务笔记模板。把计划、清单、归属、证据、交接都放在
`Godot/Doc/GameManager/任务/` 下的同一份笔记里，不要为同一件事另建 TODO/PLAN/HANDOFF。交接时给出确切的笔记路径；
接续时对照工作树与实际产物核实笔记里的说法。共享笔记只有一个写者，通常是协调者。

AGENTS.md 管长期约定；SKILL.md 管可复用方法；任务笔记管当前进度；设计文档管领域行为。
引用对应所有者，不复制它的内容。面向人的笔记保持中文；面向机器的派发契约可以用英文。
普通 Markdown 文件名不构成自动加载钩子。

## 设计图

- 流程 / 状态关系优先 Mermaid（Obsidian 原生渲染）；简单列表不必画图。
- 品牌化 SVG 按实际交付需求制作；diagram-design 是可选外部技能，用前确认可用，不作为写文档的前置依赖。
- 图示必须与正文契约一致，不另立一份权威；正式资源与程序接入规范见
  `Godot/Doc/GameDesign/模板/反馈资源接入策划模板.md`。

## 强制规则路由

> 进入下列范围前先读对应权威。嵌套规则不会自动注入，这一步必须手动执行。

| 操作范围                           | 必读规范                                         |
| ---------------------------------- | ------------------------------------------------ |
| `Godot/Doc/GameDesign/` 任何文件   | `Godot/Doc/GameDesign/AGENTS.md`                 |
| `Godot/Doc/GameDevolope/` 任何文件 | `Godot/Doc/GameDevolope/AGENTS.md`               |
| `Godot/Doc/GameData/` 任何文件     | `Godot/Doc/GameData/AGENTS.md`（含转换规则引用） |
| `KorloCore/` 或适配目录任何代码    | `框架设计文档.md`                                |
| `Godot/Game/Data/` 生成类          | `Godot/Doc/GameData/AGENTS.md`（生成物勿手改）   |
| `Godot/Native/` Rust 代码          | `Godot/Native/README.md`                         |

## AI 会话工作法

1. 在 `Godot/Doc/GameManager/任务/` 用现有模板建任务笔记（`type/status/requester/start/depends`），从 `develop` 拉对应前缀的任务分支。
2. 按设计与本约定实现并自测；试验分支允许门禁红，结论如实记录。
3. 跑 `python Godot/Scripts/gate.py`（文档、工具、导出、构建、单测、冒烟），看完整结果。
4. 门禁通过后用 `--no-ff` 合入本地 `develop`。
5. 交付范围内的事情做完才把任务 `status: done`，并记录产物与验证；行为变更同步框架宪法；剩余工作转后续任务。里程碑 tag 向负责人提议，不代打。
