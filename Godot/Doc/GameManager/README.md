---
类型: 管理规范
状态: 基准
版本: 2.1
更新日期: 2026-09-11
---

# GameManager 开发管理

本域记录任务分配、证据与验收。仓库分支/提交/门禁纪律以 [根总纲](../../../AGENTS.md) 为准。

## 入口

- [[GameManager/开发管理]]：按 frontmatter 自动汇总策划、设计与任务。
- `任务/`：实际任务笔记；新任务复制 [[GameManager/模板/任务笔记模板]]。
- [[GameManager/模板/负责人终审单模板]]：仅用于需要负责人裁定的事项。
- Task Gantt：在 Obsidian 配置扫描 `GameManager/任务/`，排除 `GameManager/模板/`；模板本身不能当成工作任务。

## 维护与验收

1. 有任务协调者时按其分工协作；负责人可直接指派任一 AI 会话。
2. 已获指派的执行者可以创建并维护自己的任务笔记、更新证据和状态，不必为这些操作再经队长审批；不得擅自改他人任务范围或替负责人裁定。
3. `requester` 填实际需求/验收方（可为负责人或角色），不限定 plan/design。需求歧义、架构取舍、数值口径交负责人裁定。
4. 任务 `todo → in-progress → done`；返工改回 in-progress 或建立关联任务。`done` 依据任务边界内的验收条件和证据，不表示负责人已通过视觉/交互体验验收。
5. 技术完成记录门禁与关键观测；体验验收单列待人验/已验收，记录验收人和结论。若任务目标包含体验验收，待人验期间不能标 done；仅技术交付任务可 done 并明确链接待验收事项。

文档 `状态` 与任务 `status` 各管自己的对象；不要用任务完成覆盖策划/设计中尚未实现的范围。

## 文档职责与接续

本域每个任务一份笔记，同时承载待办、实施计划、分工、证据与交接。无需再建立同内容的 `TODO.md`、`PLAN.md`、`HANDOFF.md`；已有外部任务系统时，在笔记中链接并明确哪一处负责状态，避免双向独立维护。

| 内容 | 放置位置 |
|------|----------|
| 长期规则、操作前读取路由 | 根及各域 AGENTS.md |
| 可复用角色与做事方法 | 已安装技能的 SKILL.md |
| 本次目标、计划、当前进度与交接 | 本任务笔记 |
| 当前功能需求、实现和行为约束 | GameDesign / GameDevolope / 框架权威文档 |
| 重要架构选择的依据 | 现有权威设计；需要单独追溯时再建决策记录并引用 |

普通 Markdown 文件名不保证自动加载。由根规则路由到本域，再由任务分配明确本次任务笔记路径。不要将短期待办加入全局规则，或把项目具体进度塞进通用角色技能。

## Agent task protocol

- At assignment, identify the task note and its observable acceptance criteria. Read canonical inputs and preserve existing user decisions. Reuse an existing active note for the same objective; do not create a competing tracker.
- Keep `status` as the overall task state. Checkboxes track subtasks only. Record blocking details and the next action in the note; do not invent an unsupported frontmatter status.
- Before parallel work, assign editable paths, dependencies, interfaces, and one integration owner. The coordinator owns updates to the shared task note; workers report changes and evidence instead of concurrently rewriting it. A directly assigned solo agent owns its own note.
- Update after meaningful progress, a changed decision, failure, interruption, or handoff. Capture facts and the next executable action, not a transcript of every tool call.
- On resumption, read the note and its linked authorities, then compare the actual working tree, files, and recorded verification. Reconcile stale state before executing dependent work.
- Before `done`, satisfy the agreed acceptance criteria and required repository gate. Record actual evidence and unresolved limits. Separate technical completion from human experience acceptance; link follow-up work without silently narrowing the original task.
