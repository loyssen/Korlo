# Godot 适配概念 → Unity 对应物

本文件说明 Unity 适配层（`Runtime/Unity/`，命名空间 `Korlo.UnityGame`）如何承载 Godot 适配层
（`KorloGodot/`，命名空间 `Korlo.GodotGame`）的职责，以及哪些部分刻意不同、哪些还没做。

依赖方向不变：**Game（业务层） → 适配层（Korlo.UnityGame） → Korlo.Core**。
`Runtime/Core/**` 的公共 API 与行为未做任何修改。

## 1. 总览映射

| Godot（KorloGodot） | Unity（Korlo.UnityGame） | 状态 | 说明 |
|---------------------|----------------------|------|------|
| `ArchitectureViewNode`（场景根节点，`_Ready` 装配） | `ArchitectureBootstrap`（MonoBehaviour，`Awake` 装配） | 已实现 | 都持有 `Architecture` 实例并挂 `Architecture.Interface` |
| `Node`（场景树里的对象） | `GameObject` + 组件 | 概念对应 | Unity 用「组件」而不是「节点继承」，所以一条脚本一个组件 |
| 场景树顺序 = 注册顺序 | Inspector 显式列表顺序 = 注册顺序 | **刻意不同** | 见 §2 |
| `ControllerNode` | `Controller` | 已实现 | 表现层基类，转发 `Get*` / `SendCommand` / `SendQuery` / `SendEvent` / `RegisterEvent` |
| `ModuleNode` | `Module` | 已实现 | 含 `AddSystem` / `ChildSystems` / `OnBeforeRegisterChildren` / `OnInit` / `OnDeinit`，与核心 `ModuleBase` 时机一致；Unity 不用 Node 后缀（`Module` 会撞 `System.Reflection.Module`） |
| `SystemNode` | `SystemBase` | 已实现 | 与核心 `AbstractSystem` 对等；`System` 是命名空间，故用 `SystemBase` |
| `UpdateDispatcherNode`（`_Process` 分发 + 高优先级子节点做 LateUpdate） | `UpdateDispatcher`（`Update` / `LateUpdate` / `FixedUpdate` 三路合并委托） | 已实现 | 逐帧不遍历列表；`Instance` 静态口 + `RegisterTick` / `UnregisterTick` 扩展 |
| `ITick` 的 `IUpdate` / `ILateUpdate` | 同核心接口；另加适配层 `IFixedUpdate` | 已实现 | 核心没有固定步长概念，物理步长属于引擎知识 → 契约放适配层 |
| `NativeLoader.EnsureLoaded()`（Godot 启动即加载） | `NativeLoader`（**显式选择加载**） | 已实现（语义有意改变） | 见 §4 |
| `UnRegisterWhenNodeExitTree(Node)` | `UnRegisterWhenDestroyed(Component \| GameObject)` | 已实现 | Unity 没有「即将销毁」事件，用一个内部 `DestroyNotifier` 组件挂到同一个 GameObject 上 |
| `KorloLog` → `GD.Print / PushWarning / PushError` | `UnityLog.TakeOver()` → `Debug.Log / LogWarning / LogError` | 已实现 | 由装配入口调用，可 `Release()` 还原 |
| `[GlobalClass]` + 场景脚本桩类（主程序集限制） | 普通 MonoBehaviour + `Korlo.UnityGame.asmdef` | 已实现 | Unity 没有「脚本必须在主程序集」的限制，无需桩类 |
| `[Export]` / `[ExportGroup]` | `[SerializeField]` / `[Tooltip]` | 已实现 | 只暴露可序列化类型 |
| `Type[] UtilityTypes`（`[Export]` 不支持 → 代码声明） | 同：`protected virtual Type[] UtilityTypes` | 已实现 | Inspector 里看不到；编辑器校验会用反射读出来做提示 |
| 信号（Signal）↔ 架构事件的关口翻译 | C# `event` / `UnityEvent`（`Button.onClick` 等）↔ Command/Event | 已实现（模式） | 示例 `CounterView` 演示：`onClick` → `SendCommand` |
| 内置调试器 | Unity Console + 编辑器校验工具 | 部分 | 装配校验已做；运行时观测面板未做 |
| `GameplayModuleNode` | `GameplayModule` | 已实现 | 组合 `GameplayModuleCore`，灌装早于子级系统注册 |
| `FlowModuleNode` / `FlowStateNode<TState>` | `FlowModule`（流程线由代码构造挂入） | 已实现 | 三路驱动转发；流程状态无需组件形态 |
| `ViewModuleNode` / `ViewNode` / `EffectNode` | `ViewModule`（视图由 Inspector 声明） | 已实现 | 视图开合与特效队列复用核心逻辑核 |
| `PawnNode` / `PawnModuleNode`（对象池宿主） | —— | **待实现** | 核心 `TypedPoolHub` / `ObjectPool` 已就绪，缺 Unity 的 Prefab 工厂与回收宿主 |
| `ArchitectureViewNode` 的角色/玩家分区扫描 | —— | 明确不做（当前） | 先按显式列表走，等 Gameplay/View 适配层落地时再定 |
| 场景树自动收集（递归 `GetChildren`） | 显式列表 + 编辑器校验 | **明确不做运行期扫描** | 见 §2 |
| GDScript 互操作 | —— | 明确不做 | Unity 侧不存在该需求 |

## 2. 注册方式：从「场景树扫描」到「显式声明 + 编辑器校验」

Godot 侧靠 `_Ready` 递归扫描场景树收集模块与系统，顺序 = 场景树顺序。Unity 侧刻意不这么做：

- 运行期反射扫全场景（`FindObjectsOfType` 路线）无法表达顺序、会把未启用对象也拉进来，
  出错时只留下难以定位的异常；
- 场景层级顺序在 Unity 里不算稳定的语义（预制体、`DontDestroyOnLoad`、Additive 场景都会打乱它）。

因此：

- **模块**：`ArchitectureBootstrap` 的 Inspector 列表，**列表顺序 = 注册顺序**；
- **系统**：模块 Inspector 里的 Systems 列表，**列表顺序 = 子级系统注册顺序**；
- **代码装配通道**：`ConfigureArchitecture(IArchitecture)` 直注册 Data / System，
  `ModuleNode.AddSystem(ISystem)` 追加代码构造的系统；
- **编辑器期校验**（`Editor/`）：`Tools/Korlo/校验当前场景装配` + 进入播放前自动体检，
  检查重复/缺失装配入口、空槽位、模块没被收集、系统没人认领或被两个模块抢、缺 GameParams 源、
  多分发器、原生库开关与文件不符等——把「运行期才炸」的问题搬到编辑器里说清楚。

核心的非泛型注册通道（`RegisterModule(Type, instance)` 等）正是为这条通道准备的：装配层用它按运行时类型注册。
适配层另外补了「适配层基类别名」注册（沿用 Godot 侧做法）：游戏模块若继承自适配层基类，
框架代码用基类型 `GetModule<TBase>()` 也能拿到；别名只沿适配层命名空间内的基类链走，止于基类本身，避免撞键。

## 3. 生命周期桥接

| Unity 回调 | 桥接到核心 |
|-----------|-----------|
| `Awake`（`UpdateDispatcher`，`[DefaultExecutionOrder(-10100)]`） | 先于装配入口置位 `Instance`，让系统的 `OnInit` 里 `RegisterTick()` 能立刻生效 |
| `Awake`（`ArchitectureBootstrap`，`[DefaultExecutionOrder(-10000)]`） | 建架构 → Utility → GameParams 装载 → `ConfigureUtilities` → 场景模块 → `ConfigureArchitecture` → `Initialize` → `OnAssembled` |
| `Update`（`UpdateDispatcher`） | 合并委托 → 全部 `IUpdate.OnUpdate(delta)`（`Time.deltaTime`） |
| `LateUpdate` | 合并委托 → 全部 `ILateUpdate.OnLateUpdate(delta)` |
| `FixedUpdate` | 合并委托 → 全部 `IFixedUpdate.OnFixedUpdate(Time.fixedDeltaTime)`（适配层契约） |
| `OnDestroy` / `OnApplicationQuit`（装配入口） | `Architecture.Deinit()` + 清空 `Architecture.Interface`（幂等，两者都调也只执行一次） |
| `OnDestroy`（任意组件） | `UnRegisterWhenDestroyed(this)` 让事件订阅随组件销毁断开 |
| 模块/系统的框架生命周期 | 与核心一致：注册即初始化；`Deinit` 逆序（Module → System → Data） |

`delta` 由适配层喂入（核心 `ITick` 的契约就是「引擎把 delta 传进来」）。Unity 侧用 `Time.deltaTime`
而不是自己算帧间隔，逻辑帧与渲染帧的解耦交给引擎。

## 4. 原生算法库：从「启动即加载」改为「显式选择」

- 核心 `NativeAlgorithms` 只认句柄，未注入时调用抛清晰异常（既定语义，适配层不做托管兜底实现）；
- `NativeInterop.Load(path)` / `GetExport(handle, symbol)` 是 `Korlo.Core` 的 internal 类型，
  经 `InternalsVisibleTo("Korlo.UnityGame")` 对适配层可见——适配层是唯一认识「库放哪」的地方；
- `NativeLoader.TryLoad(path?)`：失败告警返回 false（启动不阻断）；`Load(path)`：失败直接抛
  （算法是必需能力时用这个，缺能力就该在装配期炸）；
- `ArchitectureBootstrap` 的 Inspector 开关 `_loadNativeAlgorithms` **默认关闭**：
  加载与否由游戏侧显式决定（Godot 侧是启动即尝试加载，语义有意改变，见「需要决策」）。
- 默认探测路径（`ResolveDefaultLibraryPath`）：`StreamingAssets/Korlo|korlo|根`、
  `Application.dataPath/Plugins/<架构>|Plugins`，文件名按平台 `libkorlo_algorithms.so` /
  `libkorlo_algorithms.dylib` / `korlo_algorithms.dll`。**探测结果未在 Editor/真机上验证**。

## 5. 验证状态（诚实清单）

已验证：

- 适配层 `Runtime/Unity/**` 与 `Editor/**` 用 Roslyn（`netstandard2.1` + `LangVersion 9`，
  分别按 Unity 的编译档位：Nullable 开/关两种配置）对 **Unity 6000.3.29f1（Unity 6.3）自带的
  `UnityEngine*.dll` / `UnityEditor*.dll`** 编译通过（0 错误）；
  `InternalsVisibleTo("Korlo.UnityGame")` 的 internal 访问（`NativeInterop`）在上述编译中确认可用。
- `Samples~/MinimalDemo/Scripts/**` 同样编译通过（`UnityEngine.UI` 用临时 stub 顶替）。
  stub 不是交付物，只为在没有 UGUI 程序集的环境里做语法/API 校验。
- 本机 Unity 自带模板包 `com.unity.template.3d-8.1.3.tgz` 的实际目录结构（用于 `ProjectTemplate~/README.md` 的 Hub 模板说明）。

未验证：

- **没有启动过 Unity Editor**：没有在 Editor 内编译、没有进 Play、没有真机/打包。
  所有 MonoBehaviour 行为（`Awake` 顺序、`DefaultExecutionOrder`、`OnDestroy` 时序、
  `AddComponent` 落位、序列化字段拖拽、菜单项效果）都**只经过代码审查与静态编译**。
- 尤其未验证：两条执行顺序常量（分发器 -10100 / 装配入口 -10000）是否真的保证了
  「分发器 awake → 装配入口 awake → 其余脚本 awake」；系统在 `OnInit` 里注册 tick 的写法依赖这个前提。
- Unity 的编译配置（Nullable 关闭）下会有 `CS8632`（可空批注）警告 —— 与核心 `Runtime/Core` 的
  既有风格一致（同一配置下核心有 208 处、适配层 38 处），不是新增错误类别。
- `ProjectTemplate~` 作为 Hub 模板的集成（`"type": "template"` + `ProjectData~`）、
  `file:` 相对路径解析基准、`packages-lock.json` 生成行为。

## 6. 需要决策的点（不自行扩大范围）

1. **注册方式是否最终定为「显式列表」**：目前是列表 + 编辑器校验。若更想要「拖一个根对象、子树自动收集」，
   可以再提供一个可选的扫描模式（明确标注顺序语义 = 层级顺序），但那会重新引入顺序不稳定问题。
2. **Update 分发粒度**：现在是场景级单实例（三路合并委托，每帧三次调用）。若游戏需要
   「多套架构 / 多场景各自分发」或「编辑期时间缩放分组」，需要把 `Instance` 静态口改成可注入的分发器句柄。
3. **tick 的自动注销**：目前要求 `OnDeinit`（或 `OnDisable`）里显式 `UnregisterTick()`；
   组件被销毁而架构还活着时，分发器仍持有该委托。要不要给 `SystemNode` / `ControllerNode`
   做「随组件销毁自动注销」？这是隐式行为，需要你拍板。
4. **原生库默认值**：现在默认不加载（显式选择）。要不要跟随 Godot 侧的「启动尝试加载、失败告警」？
5. **后续适配层范围**：Gameplay / Flow / View / Pool 的 Unity 宿主组件是否要做、按什么优先级做
   （核心逻辑核都已就绪，缺的只是宿主组件与 Prefab/池工厂接线）。
6. **项目模板归属**：模板是否单独成包（`com.unity.template.korlo`），还是就作为本仓库的 `ProjectTemplate~/` 骨架发布。
