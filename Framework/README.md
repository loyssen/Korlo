# Framework（C# 框架层）

三工程分层，依赖单向：`Game → KorloGodot → KorloCore`。

| 工程 | 职责 | 约束 |
|------|------|------|
| `KorloCore` | 框架核心：架构中枢（注册/获取）、Controller/Module/System 分层能力、Command/Query/Event、数据层、Kit 工具 | **纯 C#，禁止引用 Godot 或任何引擎类型**；必须有单元测试 |
| `KorloGodot` | 引擎框架层：Node 化基类（Controller/Module/ArchitectureView）、场景结构模板、生命周期桥接、对象池/UI 适配 | 只做适配，业务规则一律下沉 KorloCore |

设计基准：[框架设计文档.md](./框架设计文档.md)（Korlo 版架构基准）。
Unity 原版设计文档参考：`Doc/GameDD/框架设计文档.md`；原版源码已移出仓库，存于仓外 `../UnityKFramework/`。
