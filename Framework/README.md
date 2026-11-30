# Framework（C# 框架层）

**一份核心 + 多个引擎适配**，依赖单向：

```text
Game（引擎工程）
  → Framework/KorloGodot   ← Godot 4.6 mono 适配
  → Framework/KorloUnity   ← Unity 适配（UPM 包）
  → KorloCore              ← 纯 C# 核心，禁止引用任何引擎类型
```

| 工程 | 职责 | 约束 |
|------|------|------|
| `KorloCore` | 框架核心：架构中枢（注册/获取）、Controller/Module/System 分层能力、Command/Query/Event、数据层、模块层（Data/Device/Pawn/View/Flow/Inventory/Debug）、Kit 工具 | **纯 C#，禁止引用任何引擎类型**；必须有单元测试 |
| `KorloGodot` | Godot 适配：Node 化基类（Controller/Module/ArchitectureView）、场景结构模板、生命周期桥接、对象池/UI 适配 | 只做适配，业务规则一律下沉 KorloCore |
| `KorloUnity` | Unity 适配：UPM 包 `com.loyssen.korlo`（`ModuleNode`/`SystemNode`/`ControllerNode`、`DataModule` 等模块组件、`ArchitectureBootstrap`、编辑器装配校验） | 同上；`Runtime/Core` 是 KorloCore 的**生成物**，不手改 |

## 新增一个引擎适配

1. `Framework/<引擎>/` 建工程，只依赖 `KorloCore`。
2. 适配层只做：节点/MonoBehaviour 基类、装配入口、生命周期桥接、引擎资源工厂。
3. 通用机制发现要下沉 Core 时，先改 `KorloCore`（带测试），再改各适配。
4. 各适配有独立门禁（如 Unity 用 `Framework/KorloUnity/ci/*`；Godot 用 `Tests/KorloCore.Tests`）。

设计基准：[框架设计文档.md](./框架设计文档.md)（架构唯一权威）。
