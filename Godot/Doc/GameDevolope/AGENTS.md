---
类型: 设计规范
状态: 基准
版本: 2.1
更新日期: 2026-09-10
---

# 详细设计文档规范

本目录记录游戏代码如何实现策划。框架行为唯一权威是 [框架设计文档](../../../框架设计文档.md)，代码纪律见 [仓库总纲](../../../AGENTS.md)，任务维护见 [[GameManager/README]]。这里不复制框架 API、术语词典或任务审批流程。

## 一、目录与职责

| 入口 | 内容 |
|------|------|
| [[GameDevolope/总体设计]] | 游戏场景树、数据域、初始化次序、核心循环实现映射 |
| [[GameDevolope/文档索引]] | 策划 → 设计 → 实现映射 |
| `玩法系统/` | 系统职责、规则实现、事件与数据依赖 |
| `实体/` | 实际继承链、实例数据、生命周期与池化 |
| `流程与视觉/` | 流程状态、输入关口、视图与反馈时序 |
| `数据配置/` | 游戏侧数据消费与装载契约；导出规则引用 GameData |
| `模板/` | 新设计的起点；按需填写，无关章节可省略 |

保留现有目录；新域按业务需要建立，不为了凑模板建立系统或配置表。

## 二、元数据与状态

设计实例必填：

```yaml
---
类型: 系统设计
状态: 策划中
版本: 0.1
更新日期: 2026-09-10
来源策划: "[[GameDesign/玩法系统/击杀奖励系统]]"
---
```

- Choose `类型` from the existing document categories: 总体设计、模块设计、系统设计、配置说明、对象说明、流程设计、项目框架定制说明. Indexes and standards do not require a source plan.
- Set `来源策划` to a quoted Wiki-link to the corresponding plan. Write Wiki-links from the Doc vault root, such as `[[GameDevolope/实体/鱼]]`; resolve Markdown relative links from the current file.
- Include related modules, systems, data, ownership, and inheritance only when useful. Describe actual types and implementation; do not report a planned migration as current behavior.
- Preserve `状态`: 策划中 → 开发中 → 已实现 ⇄ 修复中, with 已废弃 available. Templates start at 策划中; indexes/standards use 基准.
- Review status and update `版本` / `更新日期` when editing. Formatting or link changes alone do not change implementation status. If changed planning semantics invalidate implementation, mark the affected design 修复中.
- 已实现 requires technical verification evidence; it does not establish visual/interaction acceptance. Record 待人验/已验收 separately with evidence and reviewer.
- Describe current behavior; Git owns history. Add or rename documents together with their index and overall-design entry points.

## 三、设计内容

| 文档 | 最小内容 |
|------|------|
| 总体设计 | 场景树、模块职责、Utility/Data 初始化顺序、循环映射、域索引 |
| 模块/系统 | 归属、数据消费声明、接口、规则、事件、关键验证 |
| 实体 | 实际基类、数据来源、生成/运行/回收、移动、交互与中断 |
| 流程/视觉 | 输入归属、转换条件、目标对象、触发时机、反馈及中断行为 |
| 配置 | 源表、产物、消费者、装载入口、类型/键与失败行为 |

For feedback, specify the trigger, target, timing, numerical and presentation actions, interruption/recycle outcomes, duplicate-trigger protection, and acceptance assertions. Both ordinary and effect entities may be Controllers. Controllers change gameplay values through Commands; presentation operations may call Systems/Modules directly. Fire timed feedback only when its agreed moment is reached; early recycling must not emit missed feedback. Choose table configuration according to tuning and reuse needs.

The current `Fish : PawnNode2D` is a non-generic Demo implementation. Framework support for generic entities is not evidence that Fish has migrated. Reference the framework authority for contracts; document only game-specific choices and wiring here.

## 四、模板与表达

模板包括总体设计、模块设计、系统设计、对象说明、配置说明与项目框架定制说明。保留 [[GameDevolope/模板/框架设计文档模板]] 仅记录游戏侧扩展/偏差，不建立第二份框架规范。

使用中文、一个一级标题、带语言名的代码块。图表只在能澄清关系时添加：先 Mermaid 草稿，正式图按根总纲的图表规范。代码示例注释遵循根总纲。占位符只允许保留在模板中，实际文档须填写或明确标注未决问题。

## 五、交付检查

- [ ] 来源策划、状态、版本、日期齐全，链接可解析
- [ ] 描述与当前代码一致，框架/管线规则引用各自权威
- [ ] 正常路径及触发、中断、回收路径有可执行验收口径
- [ ] 技术验证证据回写任务；视觉/交互体验仍需人验的明确列出
