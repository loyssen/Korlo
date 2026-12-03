# Changelog

本文件记录 Korlo Unity 适配（UPM 包 com.loyssen.korlo）的变更。版本号遵循 SemVer。

## [0.2.1] — 2026-12-03

### 变更（破坏性，重命名）
Unity 适配层不再使用 Godot 的 `Node` 命名（Unity 是组件模型，没有节点树）：

| 旧名 | 新名 | 原因 |
| --- | --- | --- |
| `ControllerNode` | `Controller` | — |
| `SystemNode` | `SystemBase` | `System` 是命名空间，不能直接用 |
| `ModuleNode` | `Module` | `Module` 会与 `System.Reflection.Module` 冲突 |

模块组件名（`DataModule`/`PawnModule`/…）不变。示例与映射文档已同步。

## [0.2.0] — 2026-11-30

### 新增
- **模块层补齐**（对齐 KFramework 的模块划分，Core 与 Unity 两层同时提供）：
  - 数据：`DataModuleCore`/`DataModuleBase`/`DataModule`——预加载清单在子级系统注册前灌入架构，
    子系统 OnInit 与条件系统（propertyPath 解析）立即可用。
  - 对象池：`IPawn`/`PawnModuleCore`/`Pawn`/`PawnModule`——池边界上触发 OnSpawn/OnDespawn，
    代次经 `PawnLifetime` 失效；分组随机与精确名语义沿用 `TypedPoolHub`。
  - 视觉：`ViewModuleBase`/`ViewModule`——视图开合复用 `ViewModuleCore`，特效顺序播放复用 `EffectQueue`。
  - 流程：`FlowModuleCore`/`FlowModuleBase`/`FlowModule`——一个宿主容纳多条流程线，
    Update/LateUpdate/FixedUpdate 三路统一转发。
  - 玩法：`GameplayModule`——`GameplayModuleCore` 的组件形态（灌装时机在子级注册之前）。
  - 设备：`DeviceType`/`IDevice`/`ButtonState`/`AxisState`/`PlayerDevice`/`DeviceModuleCore`/
    `DeviceModuleBase`/`BaseInputSystem<TDevice>`/`DeviceModule`——语义动作层（三态、轴值、
    长按、动作回调、控制命令下发），平台差异由实现 `IDevice` 的适配层吞掉，框架不绑定输入后端。
- 编辑器校验新增**模块顺序约束**（池化 → 玩法 → 流程），把「注册顺序错位导致的运行期空值」提前到编辑器说清楚。
- **背包模块**：`ItemPrototype`/`ItemData`/`ItemDatabase`/`InventorySlotDefinition`/`InventoryConfig`/
  `PawnInventory`/`InventoryModel`/`InventorySystemBase` + `InventoryModule`（Unity），
  事件 `ItemAddedEvent`/`ItemRemovedEvent`/`ItemMovedEvent`/`InventoryFullEvent`。
- **调试模块**：`DebugModuleCore`（通道/等级两道闸门）+ `DebugModule`（Unity，文件日志写
  `persistentDataPath`，按键绑定留给游戏层）。
- 核心同步工具 `scripts/port-core.py`：上游 File-scoped namespace ↔ Unity 块级 namespace 的机械转换，
  往返 `diff` 为空；语义差异文件（JSON/判空/随机数/原生库）脚本直接拒绝并要求人工处理。
- 测试：新增 27 项（模块容器 10 + 设备 9 + 背包/调试 8），合计 **193 项通过**。

### 变更
- `ButtonState.Tick` 返回「本帧刚触发长按」，按住期间不再每帧重复触发 `PlayerDevice.LongPressed`。
- **Unity 层公开类型改名（破坏性）**：去掉 `Korlo` 前缀与 `Behaviour` 后缀——
  `KorloModuleBehaviour`→`ModuleNode`、`KorloSystemBehaviour`→`SystemNode`、`KorloBehaviour`→`ControllerNode`、
  `KorloDataModuleBehaviour`→`DataModule`、`KorloPawnModuleBehaviour`→`PawnModule`、
  `KorloGameplayModuleBehaviour`→`GameplayModule`、`KorloFlowModuleBehaviour`→`FlowModule`、
  `KorloViewModuleBehaviour`→`ViewModule`、`KorloDeviceModuleBehaviour`→`DeviceModule`、
  `KorloPawn`→`Pawn`、`KorloUpdateDispatcher`→`UpdateDispatcher`、`KorloNativeLoader`→`NativeLoader`、
  `KorloUnityLog`→`UnityLog`、`KorloTickExtensions`→`TickExtensions`、`KorloDestroyNotifier`→`DestroyNotifier`。

### 未完成
- `InventoryModule` 的 Unity 侧只有容器录入；拾取物/挂点等表现件（KFramework 的
  `ItemCollectable`/`ItemPickupEffect`/`InventoryAnchor`）留给游戏层按需实现。
- Kit 的 `ViewUI`（链式 UI 操作）与 `WaitForSecondsHelper`（无 GC 等待）未移植。
- `Runtime/Unity` 新组件仍**未在 Unity Editor 内运行验证**（仅通过 `ci~/Korlo.UnityGame.Compile` 离线编译）。

## [0.1.0] — 2026-09-14

### 新增
- 从 Godot 版 Korlo 移植**纯 C# 核心**（`Runtime/Core`，41 个文件 / 约 3900 行），
  公共 API 与行为保持不变：分层架构与容器、模块/系统/数据/工具、Command/Query/Event、
  绑定属性、对象池与类型池、移动与状态机等 Kit。
- 为 Unity 档位（C# 9 + netstandard2.1 + 无隐式 using）完成等价改写：
  块级命名空间、显式 `using`、`Kit/Json/MiniJson.cs` 取代 `System.Text.Json`、
  显式判空取代 `ThrowIfNull`、线程静态 `Random` 取代 `Random.Shared`、
  `Native/NativeInterop.cs` 取代 `NativeLibrary.GetExport`。
- `ci/` 门禁工程：按 Unity 档位编译核心 + 运行上游 xUnit 测试（166 项通过）。
- UPM 包骨架：`package.json`（`com.loyssen.korlo`，unity 2022.3）、asmdef
  （核心 `noEngineReferences`）、`Editor/`、`Tests/`、`Samples~/`、`ProjectTemplate~/`、
  `Documentation~/`。

### 未完成
- Unity 适配层（`Runtime/Unity`）与编辑器工具：实现中，**尚未在 Unity Editor 内验证**。
- Unity Test Framework 测试尚未编写（当前以 `ci/` 的 xUnit 套件作为核心门禁）。
- 许可证未定。
