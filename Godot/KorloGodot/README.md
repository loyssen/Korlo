# Godot 适配层（KorloGodot）

命名空间 `Korlo.GodotGame`。本文件是 Godot 侧的**适配细节权威**：组件清单、多工程装配要点、
引擎边界约定。框架的通用分层与规则见 [`../../框架设计文档.md`](../../框架设计文档.md)。

依赖方向：`Godot/Game → Godot/KorloGodot → KorloCore`。本目录不得引用任何游戏类型。

## 零、接入到你的 Godot 项目

本仓库的 `Godot/` 是完整工程，直接打开就能跑。要把框架用到**自己的** Godot 项目：

1. 把 `KorloCore/` 和本目录（`KorloGodot/`）复制或 symlink 进你的项目树，例如 `addons/korlo/`。
2. 在游戏的 `.csproj` 里引用：`<ProjectReference Include="addons/korlo/KorloGodot/KorloGodot.csproj" />`。
3. 场景里挂 `ArchitectureViewNode` 作为装配根，按 §二 的节点结构建模块与系统。

**不要跨目录引用项目树外的 `KorloGodot`**：Godot 的 .NET SDK 靠向上查找 `project.godot`
决定输出目录，树外的 `KorloGodot` 会自建 `.godot`、程序集分家，运行期所有 C# 脚本报
`associated class could not be found`（实测过）。`KorloCore` 是普通 .NET 工程，跨树引用没有这个问题，
但为了少踩坑，建议两者一起放进树内。

## 一、组件清单

| 组件                                        | 职责                                                                                                                                                                    |
| ------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `ControllerNode`                            | 表现层节点基类（IController 全量能力，走 `Architecture.Interface`）                                                                                                     |
| `SystemNode` / `ModuleNode`                 | 系统/模块 Node 形态；模块 `_Ready` 按场景树顺序收集后代 SystemNode（嵌套模块子树除外）；`OnBeforeRegisterChildren` 编排点与 Core 对等                                   |
| `GameplaySystemNode` / `<T>`                | 玩法系统节点形态（实现 `IGameplaySystem`；泛型版 OnInit 密封防覆盖丢绑定）                                                                                              |
| `GameplayModuleNode`                        | 玩法模块节点形态（组合 `GameplayModuleCore`，与 Core 的 GameplayModuleBase 共用同一逻辑核）                                                                             |
| `UpdateDispatcherNode`                      | 逐帧分发（合并委托；LateUpdate 经高 `process_priority` 子节点同帧末尾驱动）                                                                                             |
| `FlowModuleNode`                            | 流程模块：收集子级流程线并初始化；类型聚合 GetFlowlines<T>（同类型多条并存——每玩家一条；注册在模块自有类型表而非架构容器）                                              |
| `FlowLineNode<TState>` / `<TState,TActor>`  | 流程线节点：收集子级状态构建状态机（§8.3 转换双轨制），\_Process 自驱动；Actor 版以玩法主体为上下文（主体经 ActorPath 或子树自动解析）                                  |
| `FlowStateNode<TState>`                     | 流程状态节点：状态值与转换声明（数据条件/代码条件）；泛型类不可 [Export]——具体子类可重新导出具体枚举                                                                    |
| `ViewNode` / `ViewModuleNode`               | 视觉模块：区域扫描（Global/P1~PN）注册视图，OpenView/CloseView/GetView/IsViewOpen（生命周期语义见 ViewModuleCore）；CreateEffect 经池租借、EnqueueEffect 按序播放       |
| `EffectNode`                                | 池化特效基类（Ready/Ended/Play/Recycle 回池）                                                                                                                           |
| `ViewModuleCore` / `EffectQueue`（Core）    | 视觉模块逻辑核：视图登记与开合生命周期（Closed→OnOpen、重复→OnShow…）；特效队列（前一结束出队下一个——奖励演出不并发）                                                   |
| `NativeLoader`（+ Core `NativeAlgorithms`） | Rust 算法库装载与绑定：装配根显式加载（res:// 路径属引擎知识）→ 句柄注入 Core → GetExport 委托调用（绕开 DllImport 名字探测）；库缺失告警不阻断启动，算法调用抛清晰异常 |
| `UnRegisterExtensions`                      | `RegisterEvent(...).UnRegisterWhenNodeExitTree(node)`——补齐委托不随节点死亡断开的短板                                                                                   |
| `KorloLog` 桥接                             | `ArchitectureViewNode._Ready` 把 Core 日志接管为 `GD.Print/PushWarning/PushError`                                                                                       |

Core 侧配套：`IGameplaySystem` 契约接口 + `GameplayModuleCore` 逻辑核（纯 C# 宿主与节点宿主共用，单一逻辑所有者）。

**系统归属约定**：系统并非只有玩法系统——各模块挂各自领域的系统（场景树：系统节点挂所属模块子树）。
Gameplay 模块下挂**玩法系统**（`GameplaySystemNode`：消费数据域、承载被动玩法交互判定，如伤害系统）；
对象生成/回收等**对象管理职责**归 Pool 模块的普通 `SystemNode`；流程线归 Flow 模块。
判定口诀：先问"这是哪个模块的职责"，再选系统形态（需要数据域 → 玩法系统形态；否则普通系统）。
## 二、多工程装配要点

主 csproj 在子目录的多工程结构在 Godot 下需要三件套配置，缺一不可：

1. **project.godot `[dotnet]`**：

   ```ini
   [dotnet]
   project="Game/KorloDemo.csproj"
   project/assembly_name="KorloDemo"
   ```

   引擎游戏模式按 `dotnet/project/assembly_name`（缺省回退项目名）在
   `res://.godot/mono/temp/bin/Debug/` 找主程序集——**名称必须与 csproj 程序集名一致**；

2. **`GodotProjectDir` 输出重定向**（源码见 `godot.net.sdk/Sdk/Sdk.props`）：
   - 两工程的 `GodotProjectDir`（res:// 脚本路径基准）与输出/中间路径统一在各工程目录的
     **`Directory.Build.props`** 声明（SDK props 前求值的正规位置）：主工程产物输出到根
     `.godot/mono/temp/bin`（引擎游戏模式装配位）；库工程输出留在本工程目录
     （避免共享 obj 的 project.assets.json 冲突）；

3. **场景引用的脚本必须位于主程序集**：游戏模式 `GodotPlugins.Main.LoadProjectAssembly`
   只对主程序集调用 `ScriptManagerBridge.LookupScriptsInAssembly`（源码 modules/mono/glue/
   GodotSharp/GodotPlugins/Main.cs）——库程序集（KorloGodot）中的节点类**不可直接挂场景**。
   采用**桩类形态**：游戏层为用到的框架节点声明具体子类（如 `GameManagerNode :
ArchitectureViewNode`，`[GlobalClass]`，一类一文件），场景引用桩类。运行期手动补注册
   （模块初始化器/Autoload）不可靠：注册时机晚于场景装载或与主扫描重入，已实测放弃。

附带：Godot 生成器要求一个脚本文件一个同名类、泛型类不可 `[GlobalClass]`
（`GameplaySystemNode<T>` 拆独立文件且不带标记，场景挂具体子类）。
## 三、引擎边界约定（Godot 特性 × 框架规则）

### 3.1 信号与架构事件的三铁律

两套观察者机制各管一摊：**信号是引擎对象系统级**（C++ 源头、Variant marshalling、编辑器可连线、
节点销毁自动断连），**委托/事件是 .NET 语言级**（纯 C# 对象可用、强类型、直接 IL 调用、热路径友好）。

1. **信号进架构，在关口（ControllerNode）翻译一次**：引擎信号（输入/碰撞/UI/动画完成）到达的
   第一个 C# 代码即翻译为 Command/Event，信号语义到此为止；
2. **架构事件出引擎，也在关口翻译**：ControllerNode 订阅架构事件后调用引擎 API（必要时再发
   自定义信号供场景内 Inspector 连线）；
3. **判断口诀"这是谁的事"**：引擎的事（按钮被按）用信号；业务的事（扣了 10 发弹药）用架构
   事件/命令。跨 Node 世界与纯 C# 世界的分界线必须翻译，且只翻译一次。

选择速查：源头在引擎→信号；纯 C# 架构内部→委托（Data/System 层物理上只有委托）；
跨 C#↔GDScript→信号；都在 C# 时按频率（高频→委托）与维护方式（需编辑器连线→信号）取舍。
框架要替委托补的账：节点死亡自动断订阅（`UnRegisterWhenNodeExitTree`，已实现）。

### 3.2 [Export] 与编辑器暴露

- `[Export]` + `[ExportGroup]`/`[ExportRange]`
  把成员暴露到 Inspector，值序列化进 .tscn/.tres，运行时覆盖代码默认值；
- 只支持 Godot 可序列化类型（基元/枚举/Vector/NodePath/Resource/数组）——`Type[]` 等不可导出：
  `UsedActorTypes` 保持纯代码声明（virtual override），需要编辑器配置时正确解法是 EditorPlugin
  下拉而非手填类型全名字符串；
- 引擎白送（不再手搓）：`_Process` 分发、`await ToSignal/CreateTimer`（替代协程等待）、
  内置调试器（替代 NativeConsole）；对象池（PawnModule）仍需自建。

### 3.3 引擎能力边界与已知限制

- **`[Export]` 的声明位置限制**：源生成器要求 `[Export]` 字段声明在「基类链全引擎原生」的类型上。
  流程状态节点必经自定义泛型基类（`FlowStateNode<TState>`），因此**转换声明一律纯代码**
  （代码 override `Transitions`），Inspector 结构化配置经探针实证不可达，不再尝试。
- **无 Odin 级序列化生态**：复杂结构（数组/字典/嵌套）的 Inspector 编辑能力有限，
  配置类数据走多维表格管线，不走 Inspector。
- **主程序集探针**：`-- --actor-contract-probe` 检查泛型实体与池生命周期接线，
  验证内容与 Core 的 `ActorContractTests` 对齐。

### 3.4 纪律

1. System/Data 层禁止出现 Node/信号引用（下层不获取上层）；引擎回调一律经 ControllerNode 关口；
2. 框架节点基类（KorloGodot 库）不直接挂场景——游戏层声明桩类子类（§8.2 第 3 条）；
3. 事件订阅挂在节点上的必须配 `UnRegisterWhenNodeExitTree`。
