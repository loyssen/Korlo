---
类型: 模块设计
状态: 已实现
版本: 1.4
更新日期: 2026-09-02
来源策划: "[[GamePlan/总体策划]], [[GamePlan/流程与视觉/流程/玩家流程/playing]]"
关联模块: [DataModule, FlowModule, 对象模块, 流程与视觉]
关联系统: [DamageSystem, 鱼生成系统, WaveSystem]
关联数据: [GameModel, PlayModel, FishData, FishGroupData]
关联文档: "[[血量版本/血量版架构总体设计]]（§2.4 设计定案）"
---

# Gameplay玩法

> KFramework 框架层玩法模块（`Packages/com.kframework/Runtime/Module/Gameplay/`）——**被动玩法的交互动作中枢 + 数据再组织中枢**。
> 设计定案见 [血量版架构总体设计 §2.4](血量版本/血量版架构总体设计.md)；本文件为模块级的实现基准文档。

## 一、架构位置

```mermaid
%%{init: {'theme': 'base', 'themeVariables': {
    'primaryColor': '#15607A', 'primaryBorderColor': '#0D4659', 'primaryTextColor': '#ffffff',
    'lineColor': '#2A9D8F', 'secondaryColor': '#F0F7FA', 'secondaryBorderColor': '#2A9D8F',
    'secondaryTextColor': '#0D4659', 'tertiaryColor': '#FFF3D6', 'tertiaryBorderColor': '#D4A843',
    'tertiaryTextColor': '#0D4659', 'clusterBkg': '#E8F2F7', 'clusterBorder': '#2A9D8F',
    'edgeLabelBackground': '#ffffff' }}}%%
%% GameplayModule架构位置：模块自建主Config+每系统从实例，游戏层玩法系统挂子GO，玩家面经DataModule注册
graph TD
    subgraph KF["KFramework 框架层（Packages/com.kframework）"]
        GP["GameplayModule : Module<br/>模块壳（自建主 Config / 注册注销释放 API /<br/>从实例分配 / 校验 / 可见性）"]
        GPC["GameplayConfig : AbstractData<br/>数据域聚合容器基类<br/>（主实例=模块数据底座；<br/>从实例=系统查询视图）"]
        GPS["GameplaySystem / GameplaySystem&lt;T&gt;<br/>双层玩法系统基类<br/>（持 DataConfig 直查）"]
        KIT["Kit/Properties<br/>ConstraintsProperty / RealtimeSumProperty"]
    end
    subgraph GAME["游戏层（Assets/Scripts）"]
        DM["GameModel : GameplayConfig<br/>（玩家面主域：玩家槽/Flow 条件，<br/>DataModule 注册；不再承担模板/实例域）"]
        DS["DamageSystem : GameplaySystem&lt;GameModel&gt;<br/>（首发系统，挂 Gameplay 子 GO「Damage」）"]
        CONS["非 GameplaySystem 消费方<br/>（FishSpawnSystem/WaveSystem/<br/>FishInfoModule/Fish/FishGroup 等）"]
    end
    GP -->|"子 GO 自动扫描注册 + 按声明分配从实例"| DS
    DS -->|"OnInit GetModel 自绑玩家面"| DM
    DS -->|"标准 API 直查 DataConfig"| GPC
    GP -->|"模板注册/注销/释放：主 Config 转发+从实例扁平同步推送<br/>实例注册/注销：主 Config O(1)，从实例零参与（共享索引桶）"| GPC
    CONS -->|"GetModule&lt;GameplayModule&gt;().Config 只读直查"| GP
    GPC -.基类.-> DM
    GPS -.基类.-> DS
    KIT -.属性基建.-> GPC
```

- **两层玩法论**（本模块的定位边界）：

| 层 | 数据流形态 | 承载模块 | 典型交互 |
|----|-----------|---------|---------|
| 主动玩法 | 玩家 → 游戏物体（单向简单流） | FlowModule / GameFlow（玩家流程五状态） | 按发炮键→子弹发射；按能量键→炮等级/道具切换；投币、出票、状态流转 |
| **被动玩法（本模块）** | 玩家 ↔ 主动影响物体 ↔ 被动影响物体（三方引用，非单向） | GameplayModule | 子弹碰撞鱼引发的伤害判定；未来的概率玩法判定；回合制等一切"物体间影响"玩法 |

  主动玩法在对应 GameFlow 流程中以信号驱动主动影响物体即可，不复杂；被动玩法因三方数据引用且非单向而复杂——本模块以数据域聚合容器（玩家槽+物体注册表+全局）+ 玩法系统插件化（多域路由）解决其数据流通道路问题。

- **零游戏层引用**：框架层只提供壳/容器/基类；具体数据灌装经静态委托反转（`GameplayModule.DataFiller`），玩法系统在游戏层经子 GO 挂载接入。

## 二、关键依赖

| 依赖 | 方向 | 用途 |
|------|------|------|
| DataModule（IData 预加载链） | 玩家面注册 | GameModel 经 preInitTypes 注册（玩家槽位/Flow 条件）；其 OnConfigInit 顺带注册灌装委托（`GameplayModule.DataFiller`） |
| QF Architecture | GetModel/GetSystem/GetModule | 系统 OnInit 自绑玩家面；非系统消费方 GetModule 取模块主 Config |
| Module 基类自动扫描 | 系统注册 | GameplayModule 壳 Init 扫描子级 GameplaySystem 组件注册（无需手写注册代码） |

**时序约束**：Gameplay GO 在场景层级中位于 **DataModule 宿主之后**（硬约束）——灌装委托注册（GameModel.OnConfigInit，随 DataModule.OnInit）先于 GameplayModule OnInit 拉取；玩家面 GetModel 自绑也依赖此序。灌装与模块就绪的先后由此闭环，无死锁无空窗（推演见 §5.4）。

## 三、核心接口与继承关系

```mermaid
%%{init: {'theme': 'base', 'themeVariables': {
    'primaryColor': '#15607A', 'primaryBorderColor': '#0D4659', 'primaryTextColor': '#ffffff',
    'lineColor': '#2A9D8F', 'secondaryColor': '#F0F7FA', 'secondaryBorderColor': '#2A9D8F',
    'secondaryTextColor': '#0D4659', 'tertiaryColor': '#FFF3D6', 'tertiaryBorderColor': '#D4A843',
    'tertiaryTextColor': '#0D4659', 'clusterBkg': '#E8F2F7', 'clusterBorder': '#2A9D8F',
    'edgeLabelBackground': '#ffffff' }}}%%
%% GameplayModule类图：容器主从双角色/系统双层基类与游戏层实现
classDiagram
    class AbstractData {
        <<QF AbstractModel + IData>>
    }
    class GameplayConfig {
        +TemplateDict 模板字典$
        +DataDict 实例字典$（从实例约定为空）
        -m_TemplateTypeIndex（List）
        -m_InstanceTypeIndex（Dictionary 实例Id键）
        -m_IsSlave 从实例标记
        +OnInit() → OnConfigInit()
        主实例=模块数据底座(全量)
        从实例=系统查询视图(声明子集)
        从实例实例面=类型索引视图
    }
    class PlayerData {
        +s_Levels$
        +Points 生存点数
        +Lv / Gather / Release
    }
    class ActorData {
        +Id / Name
    }
    class GameplayModule {
        <<GameplayModule : Module 模块壳>>
        +Config 主 GameplayConfig
        +DataFiller$ 灌装委托
        +RegisterTemplate / UnregisterTemplate
        +RegisterInstance / UnregisterInstance
        +TryRelease（模块包装）
        +CollectAndValidate()
    }
    class GameplaySystem {
        <<abstract 非泛型>>
        +ConfigType* 路由键
        +UsedActorTypes* 数据声明
        +DataReady
        #DataConfig 从实例（模块注入）
    }
    class GameplaySystem~T~ {
        <<abstract 泛型>>
        #Config : T（玩家面）
        +OnInit() GetModel 自绑域
    }
    class GameModel { <<游戏层 玩家面主域>> }
    class DamageSystem { <<游戏层 首发系统>> }

    AbstractData <|-- GameplayConfig
    AbstractData <|-- PlayerData
    AbstractData <|-- ActorData
    GameModule.System <|-- GameplaySystem
    GameplaySystem <|-- GameplaySystem~T~
    GameplayConfig <|-- GameModel
    GameplaySystem~T~ <|-- DamageSystem
    GameplaySystem~T~ ..> GameplayConfig : T 玩家面绑定
    GameplayModule *-- GameplayConfig : 主实例（模块 new）
    GameplayModule ..> GameplayConfig : 从实例 ×N（按系统声明构建）
    GameplaySystem o-- GameplayConfig : DataConfig（从实例引用）
```

## 四、公开 API

### 4.1 GameplayConfig（数据域聚合容器，主从双角色）

| API | 面 | 说明 |
|-----|-----|------|
| `OnInit()`（生命周期接线） | — | 框架内 `OnInit() → OnConfigInit()`（仅 QF 注册的实例走此链，如 GameModel 玩家面；模块主/从实例不经 QF 注册，不触发） |
| `InitPlayer()`（protected virtual，单点） | 玩家 | 玩家槽位创建：`PlayerData[0]`=全局、`[1..PlayerCount]`=玩家——**全系统共享同一批，不做按系统分发** |
| `this[int index]` | 玩家 | 玩家槽位访问（[0]=全局） |
| `InitData<C[]>()` / `RegisterTemplate(data)` | 模板 | 批量/单个模板注册（同步维护类型索引；覆盖时旧模板移出；**从实例拒绝写入**） |
| `UnregisterTemplate(id)` | 模板 | 注销单个模板（含类型索引维护；从实例拒绝写入）——供模块转发 |
| `GetTemplate(id)` / `GetTemplate<T>(id)` / `TryGetTemplate` / `HasTemplate(id)` | 模板 | 模板访问（缺失抛 KeyNotFound / 泛型与 bool 形态 null 安全 / 判存）——**主从实例语义一致**（从实例经扁平字典 O(1)，仅含声明类型（含子类）条目） |
| `this[string id]` | 实例 | 实例读写（物体生成注册；从实例拒绝写入；读为主实例语义——从实例 DataDict 约定为空，实例按 Id 查询仅主实例支持（经模块 Config/API），从实例实例面=类型索引视图） |
| `UnregisterInstance(id)` | 实例 | 实例注销（物体回收；实例字典 + 索引内层 Dictionary 按 Id 移除均 O(1)；从实例拒绝写入） |
| `HasAny<TActor>()` / `GetTemplates<TActor>()` | 类型 | 模板面类型查询（走类型索引，含子类匹配）——从实例索引含声明键与可见数据的具体子类键（Sync 口补挂，口径与主实例对齐） |
| `GetAll<TActor>()` | 类型 | 实例面类型查询（场上活物体；索引内层为 Dictionary（实例 Id→实例）且主从共享同引用桶——从实例与主实例同口径自动一致） |
| `RegisterLazyFill<TActor>(fill)` | 按需灌装 | 注册懒灌装器（注册不执行；首次 EnsureLoaded 执行一次） |
| `EnsureLoaded<TActor>()` | 按需灌装 | 确保已灌装（模块校验在主实例上执行，在从实例构建之前） |
| `TryRelease<TActor>()` | 安全释放 | 清模板+空桶回收；活实例拒绝+告警；从实例拒绝调用（会清共享列表）；主实例侧释放经模块 `TryRelease` 包装（同步推送从实例扁平移除） |

主从角色：**主实例**（模块 new）= 全量数据底座，公共 API 全量可用；**从实例**（internal `CreateSlave` 工厂）= 系统查询视图——模板索引内层 List 与主实例同引用（含 Sync 口补挂的可见子类桶）、模板扁平字典由模块按声明类型（含子类）过滤同步推送；**实例索引内层 Dictionary（实例 Id 键）与主实例同引用、分配时刻按「声明含子类」一次挂全，实例扁平字典（DataDict）约定保持空（从实例实例面=类型索引视图，实例按 Id 查询仅主实例支持——经模块 Config/API）**；**写口全部拒绝**（LogError；直写会绕过主实例且污染共享索引）。

### 4.2 GameplaySystem 双层基类

| API | 说明 |
|-----|------|
| `GameplaySystem`（非泛型） | 壳的枚举/校验/分发点：`ConfigType`（路由键，typeof(T)）、`UsedActorTypes`（数据声明）、`DataReady`（校验结果）、`DataConfig`（protected，模块分配注入的从实例） |
| `DataConfig`（protected） | 本系统从实例——**标准 GameplayConfig API 直查**（GetTemplate(id) O(1)、GetTemplates/GetAll 走索引）；仅含声明类型及其子类；未分配（注册前/释放后）取用 → 一次性 Warning + null。**时序陷阱：不得在系统 OnInit 消费**——模块收集（CollectAndValidate）必然晚于系统 OnInit（Module.Init 先扫描注册子级系统再跑模块自身 OnInit），最早可用点=模块收集完成后（Start/首个查询） |
| `GameplaySystem<T> : GameplaySystem` | `OnInit()` 经 `GetModel<T>()` 自绑**玩家面**（T=玩家数据域类型；模板/实例数据不再经 T 承载） |
| `UsedActorTypes`（public virtual） | 系统的数据依赖面声明——壳据此构建从实例（索引含声明类型及其子类；模板扁平同步含子类；实例扁平约定为空——从实例实例面=类型索引视图）+ 按需灌装 + 启动期校验 + 调试可见性 |

### 4.3 GameplayModule 模块壳

| API | 说明 |
|-----|------|
| `Config`（public 只读） | 模块自建主 GameplayConfig（唯一数据底座）——非 GameplaySystem 消费方共享只读面（`GetModule<GameplayModule>().Config`）；**主实例写入口（注册/注销/释放）一律经模块 API，禁直调**（直调无从实例同步，必然主从分叉） |
| `DataFiller`（public static） | 灌装委托静态注册点（游戏层在模块 OnInit 前注册，如 GameModel.OnConfigInit）；模块 OnInit 拉取执行一次即清空 |
| `RegisterTemplate(data)` / `UnregisterTemplate(id)` | 模板注册/注销（外界唯一写入口）：主 Config 转发 + 从实例扁平字典同步推送（含子类口径，可见子类桶补挂） |
| `RegisterInstance(id, data)` / `UnregisterInstance(id)` | 实例注册/注销（物体生成/回收挂接）：主 Config 写入/移除（实例字典 + 类型索引内层 Dictionary 均 O(1)），**从实例零参与**——实例索引桶主从同 Dictionary 引用（分配时刻已按声明含子类挂全）自动可见/不可见，无扇出无扁平推送；从实例 DataDict 约定为空 |
| `TryRelease<TActor>()` / `TryRelease(Type)` | 模板释放模块包装（玩法退场唯一入口）：主 Config 转发（活实例拒绝 + 懒灌标记复位）+ 按主侧实际移除的 Id 集推送各从实例扁平移除 |
| `OnInit()` | 自建主 Config → 拉取执行 DataFiller（一次即清）→ `CollectAndValidate()` |
| `CollectAndValidate()`（public 可重跑） | 收集子级系统 → 声明类型 EnsureLoaded 按需灌装（**在从实例构建之前**）→ 每系统**重建从实例**（模板索引引用分配 + 实例索引按「声明含子类」一次挂全 + 模板含子类扁平初始化同步）→ 注入 DataConfig → 就绪汇总 |
| `OnDeinit()` | 模块注销：释放全部子系统 DataConfig（注销即释放三路之一，见 §5.4） |
| `SystemDataReport`（Odin） | 每系统一行：`DamageSystem | 就绪（2 类型）` / `缺数据: ...` |

## 五、主从 Config 数据分发机制（模块自建 + 从实例同步）

### 5.1 主实例（数据底座）

模块 `OnInit` 自建 `new GameplayConfig()`（**纯框架实例**：不经 QF 注册、不触发 OnConfigInit——
无玩家槽位副作用），作为全模块唯一数据底座：模板/实例双扁平字典 + 类型索引全量（实例索引内层
Dictionary，实例 Id 键）。数据灌装经 `DataFiller` 委托拉取（§5.4 时序）；运行期写（模板回写/
实例注册注销/退场释放）经模块 API 转发（主实例写入口一律经模块 API，禁直调；
实例注册/注销转发为主实例 O(1) 操作）。

### 5.2 从实例（系统查询视图）

系统注册进模块时（`CollectAndValidate`），壳按 `UsedActorTypes` 为每系统构建一个从实例
（`GameplayConfig.CreateSlave`）并注入 `DataConfig`：

| 特性 | 说明 |
|------|------|
| 索引同引用 | 从实例 m_TemplateTypeIndex 内层 List = **主 Config 对应类型条目的同 List 引用**（GetOrAdd 预建占位空列表，后续灌装/注册复用同一列表）；m_InstanceTypeIndex 内层 **Dictionary（实例 Id→实例）** = 主 Config 同 Dictionary 引用——主侧索引增删**自动可见**，无同步无快照无分叉 |
| 扁平同步推送（仅模板面） | 从实例扁平字典不含主字典引用（protected 各自独立），由模块在**模板数据注册/注销/释放时遍历已分配系统清单推送**：条目 = 同 ActorData 引用，声明类型（含子类）过滤在 SyncTemplate 口内执行（索引键集中存在声明类型 t 使 t.IsAssignableFrom(数据具体类型) 即可见）——保 `GetTemplate(id)` O(1) 且从实例即时可见。**实例面无扁平推送**——从实例 DataDict 约定保持空（实例按 Id 查询仅主实例支持，经模块 Config/API），从实例实例面=类型索引视图（GetAll 走共享桶） |
| 子类桶补挂 | 模板面：可见数据的具体类型桶若未挂（声明的是基类、数据是子类，如 FishGroupData 声明下的 SchoolFishData），Sync 口即时从主实例补挂该具体类型的**同 List 引用**桶——从实例 `GetTemplates<子类>` 与主实例语义一致，索引与扁平两口径同含同删。**实例面补挂在分配环节**：分配时刻按「声明含子类」一次挂全（声明类型 + 其全部具体子类的同 Dictionary 引用桶，GetOrAdd 预建主侧占位空桶），运行期注册不补挂——封闭集假设：实例具体类型=编译期静态（ActorData 派生类均为静态代码/Luban 生成类型，运行期无动态类型生成；新增类型=重编译=域重载=重收集重分配） |
| 初始化同步 | 从实例分配时对主实例**现存模板条目**做一次扁平初始化填入（同含子类过滤同引用；EnsureLoaded 在构建之前执行，灌装产物一并吃到）。实例面不做扁平初始化（DataDict 约定为空，实例可见性全部走共享索引桶） |
| 声明隔离 | 索引+模板扁平**均含声明类型及其子类**（IsAssignableFrom 口径，与主实例 HasAny/GetTemplates/GetAll 契约对齐）：声明外类型 GetTemplate 返回 null/GetTemplates/GetAll 遍历不到，天然隔离；声明基类时其子类数据可见（DamageSystem 声明 FishGroupData 可见 School/Formation/FixedFormation 三子类）；实例面同口径（分配时刻挂全声明+全部具体子类桶） |
| 只读视图 | 从实例写口全部拒绝并 LogError——**五个直接写口**（RegisterTemplate/UnregisterTemplate/实例索引器 set/UnregisterInstance/TryRelease）**+ 一个批量口**（InitData 亦拒绝）——直写会绕过主实例（主从分叉）且污染共享索引 |
| 多系统并存 | 多系统声明同一类型时共享同一内层容器引用（同源，无冲突）；每系统从实例扁平字典独立同步，互不影响 |

### 5.3 查询口径

| 规则 | 行为 |
|------|------|
| 系统 DataConfig 查询 | 标准 GameplayConfig API：`GetTemplate(id)`/`GetTemplate<T>(id)` 走模板扁平字典 O(1)；`GetTemplates<T>`/`HasAny<T>` 走模板类型索引（共享 List，含子类匹配）；`GetAll<T>` 走实例类型索引（共享 Dictionary 桶，含子类匹配）。**实例按 Id 查询（`this[string]` get）仅主实例支持**——从实例 DataDict 约定为空，按 Id 查实例的消费方走主实例（`GetModule<GameplayModule>().Config` 或模块 API） |
| DataConfig 未分配 | 注册进模块前/释放后取用 → 一次性 Warning + null（防高频刷屏） |
| 非 GameplaySystem 消费方 | `GetModule<GameplayModule>().Config` 只读直查（主实例全量面，约定级软隔离） |
| 空声明系统（纯玩家数据玩法） | 类型查询全拒（索引无键），一切物体数据不可见 |

### 5.4 时序与释放

**灌装新时序**（推演，无死锁无空窗）：

```mermaid
%%{init: {'theme': 'base', 'themeVariables': {
    'primaryColor': '#15607A', 'primaryBorderColor': '#0D4659', 'primaryTextColor': '#ffffff',
    'lineColor': '#2A9D8F', 'secondaryColor': '#F0F7FA', 'secondaryBorderColor': '#2A9D8F',
    'secondaryTextColor': '#0D4659', 'tertiaryColor': '#FFF3D6', 'tertiaryBorderColor': '#D4A843',
    'tertiaryTextColor': '#0D4659', 'clusterBkg': '#E8F2F7', 'clusterBorder': '#2A9D8F',
    'edgeLabelBackground': '#ffffff' }}}%%
%% 灌装与分配时序：DataModule(DataFiller 注册) → GameplayModule.OnInit(拉取灌装) → CollectAndValidate(从实例分配) → 运行期注册注销
sequenceDiagram
    participant AV as ArchitectureView（按层级序注册模块）
    participant DM as DataModule.OnInit
    participant GM as GameModel.OnConfigInit
    participant GP as GameplayModule.OnInit
    participant CO as CollectAndValidate
    participant RT as 运行期（物体生成/回收）
    AV->>DM: 注册 DataModule（层级在前）→ OnInit
    DM->>GM: RegisterModel → Init → OnConfigInit
    GM->>GM: 玩家槽创建 + Luban 表加载
    GM-->>GP: GameplayModule.DataFiller = 委托（静态注册，先于模块就绪）
    AV->>GP: 注册 GameplayModule（层级在后）→ Init
    Note over GP: 子系统先注册（OnInit 绑玩家面 GetModel；DataConfig 此时未分配，不可消费）
    GP->>GP: new GameplayConfig()（主实例）
    GP->>GP: 拉取 DataFiller 灌装主 Config（一次即清空委托）
    GP->>CO: CollectAndValidate
    CO->>CO: 声明类型 EnsureLoaded 按需灌装（在从实例构建之前）
    CO->>CO: 每系统建从实例（索引同引用：模板 List/实例 Dictionary 按声明含子类挂全<br/>+ 模板含子类扁平初始化同步）→ 注入 DataConfig
    CO->>CO: 就绪汇总 → SystemDataReport
    RT->>GP: RegisterTemplate / UnregisterTemplate / TryRelease（低频）
    GP-->>RT: 主 Config 写入 + 从实例模板扁平同步推送（索引同引用自动可见）
    RT->>GP: RegisterInstance / UnregisterInstance（高频：鱼生成/回收）
    GP-->>RT: 主 Config O(1) 写入/移除，从实例零参与（共享实例索引桶自动可见）
```

要点：

- **灌装早于模块就绪的处理**：灌装触发点（GameModel.OnConfigInit，随 DataModule.OnInit）先于
  GameplayModule OnInit——故灌装**改经静态委托注册**（`GameplayModule.DataFiller`），模块 OnInit 拉取执行
  （执行一次即清空，防重复灌装与委托残留）；框架层零游戏层引用（委托反转）。委托缺失时模块
  LogWarning + 校验报缺数据（可见失败，不崩不空转）
- **DataConfig 不得在系统 OnInit 消费**：模块收集（CollectAndValidate）必然晚于
  系统 OnInit——Module.Init 先扫描注册子级系统（触发其 OnInit）再执行模块自身 OnInit，系统 OnInit
  时刻从实例尚未分配（取用只得缺配 Warning + null）；**最早可用点 = 模块收集完成后（Start/首个查询）**
- **EnsureLoaded 在从实例构建之前执行**（主 Config 侧）——
  懒灌装 fill() 写主实例后，从实例扁平字典初始化同步才能吃到；若后置则共享索引桶「索引可见」而
  扁平字典错过初始化填入（两口径分叉且休眠到下一次注册推送才补上）
- **运行期注册晚于从实例分配**：无需关心先后——模板面：分配前灌的数据走「扁平初始化同步」
  进入从实例，分配后注册的数据走「模块推送」（索引同引用+扁平同步双路径，均含子类口径），
  两路收敛一致；实例面：可见性全部走共享索引桶（分配时刻已按
  声明含子类挂全），注册/注销只写主实例即全从实例即时一致，无先后问题
- **释放（注销即释放，三路幂等，从实例整体丢弃即可——共享 List 不动）**：

| 释放路径 | 触发时机 |
|---------|---------|
| 重收集 | 重跑 `CollectAndValidate` 时为每系统**重建**从实例（旧实例整体丢弃换新） |
| 系统 OnDestroy | `protected virtual` → 自释放 DataConfig（置 null）；**派生类 override 须调 `base.OnDestroy`** |
| 模块 OnDeinit | GameplayModule 壳注销 → 释放全部子系统 DataConfig |

系统销毁后的残留清单条目由模块在下次数据推送时顺手清除（Unity 假 null 判定；推送仅模板面触发——
残留清单只影响模板同步目标集，实例面从实例零参与无影响，清除时机推迟到下一次模板操作无害）。

### 5.5 约定条目

- **系统内物体数据取数一律走 DataConfig**（标准 GameplayConfig API；仅声明类型及其子类可见，防跨系统串档）
- **数据注册/注销/释放一律经模块 API**（RegisterTemplate/UnregisterTemplate/RegisterInstance/UnregisterInstance/TryRelease）——直接调主/从 Config 写入口无同步保障（从实例侧直接拒绝；主实例侧直调漏从实例同步，禁止）
- **非 GameplaySystem 消费方**（FishSpawnSystem/WaveSystem/FishInfoModule/Fish/FishGroup/
  FixedFormationFish/LightningCannonFunc 等）经 `GetModule<GameplayModule>()` 走模块：查询用 `.Config` 只读面，
  鱼实例登记/注销用模块 RegisterInstance/UnregisterInstance（Actor/System/Module 层 GetModule 合法）
- **HasAny 未声明类型静默 false**：与 GetTemplate 的 Warning 口径差异为有意设计（就绪判据高频轮询不刷屏）
- **从实例实例面 = 类型索引视图**：从实例 DataDict 约定为空，
  实例按 Id 查询（`this[string]` get）仅主实例支持（经模块 Config/API）——需按 Id 查实例的
  消费方走主实例；从实例 GetAll 走共享桶与主实例同口径（当前零按 Id 实例查询消费方，
  DamageSystem 键控自己的 m_FishHp/m_GroupHp）
- **RemoveFromIndex 清空后保留空容器条目**：模板桶保留空列表 / 实例桶保留空字典（实例键=Id，
  O(1) 移除）——防该类型再次注册时新建容器导致从实例侧引用断链；所有消费方均按 Count 判定，
  公共行为不变
- **DamageSystem 参照**：无模板直查（数据经 Fish/FishGroup.Data 实例携带），DataConfig 管线自动生效零迁移

## 六、生命周期

| 阶段 | 行为 |
|------|------|
| 玩家面注册（DataModule.OnInit，preInitTypes） | `RegisterModel(GameModel)` → QF Init → `OnConfigInit()`：玩家槽创建 + Luban 表加载 + 注册灌装委托（`GameplayModule.DataFiller`） |
| 模块注册（ArchitectureView 按 Hierarchy 顺序） | GameplayModule 壳注册；`Module.Init` 扫描子 GO 系统组件 → `RegisterSystem`（注册即 Init）→ 系统 `OnInit` 自绑玩家面（GetModel；**DataConfig 此刻未分配，不得消费**） |
| 壳 OnInit | 自建主 Config → 拉取灌装委托（一次即清）→ `CollectAndValidate`：声明类型按需灌装（在从实例构建之前）→ 从实例分配（索引同引用+含子类扁平初始化同步）→ 就绪汇总 |
| 运行时 | 实例注册/注销随物体生成回收经模块 API（T5 四挂接：Fish.SetData/OnDespawn、模板回写 FishSpawnSystem.BuildFishDataCache）——主 Config O(1) 写入/移除、从实例零参与（共享索引桶自动可见）；模板注册/注销/释放经模块 API 时推送同步各从实例模板扁平字典 |
| 玩法退场 | 模块 `TryRelease`（主 Config 转发 + 从实例扁平移除推送；活实例拒绝）；重进 `CollectAndValidate` 重建从实例 + `EnsureLoaded` 重灌 |
| 注销 | DataConfig 释放三路幂等（重收集重建/系统 OnDestroy/模块 OnDeinit，见 §5.4） |

## 七、配置与数据

- **数据灌装链时序**：GameModel.OnConfigInit（LubanTablesLoader.Load）→ 注册
  `GameplayModule.DataFiller` 委托 → GameplayModule.OnInit 拉取 → `LubanDataMapper.FillTemplates(tables, 主Config)`
  （.duowei 唯一编辑源管线，见 GameData/README）；模板键=数据 Id（Id 前 4 位仅为
  格式约定，不参与键结构）。WaveSystem（事件库）/SplinePathSystem（路径+阵型）仍各自直连
  LubanTablesLoader 填自有注册表（不经模块数据域）。
- **属性基建**：`Kit/Properties/ConstraintsProperty`（约束写入=拒绝语义）/`RealtimeSumProperty`（时序累计+窗口查询），复刻自 Cloud 源工程，KFramwork namespace。
- **GameModel 职责**：仅玩家槽位/GetItem/NeedPoints 等游戏面（继承 GameplayConfig 保留——玩家面在基类侧），不承担模板/实例数据域。

## 八、扩展指南

**新玩法系统接入四步**（以 DamageSystem 为参照）：

```csharp
// ① 玩法系统：继承泛型基类 + 声明数据依赖面，挂 Gameplay 子 GO
public class MySystem : GameplaySystem<GameModel>   // T=玩家面域（GetModel 绑定）
{
    public override System.Type[] UsedActorTypes => new[] { typeof(FishData) };
    protected override void OnInit() { /* base 已绑玩家面 Config；DataConfig 由壳分配（晚于本 OnInit，勿在此消费） */ }

    void SomeQuery(string id)
    {
        var tpl = DataConfig.GetTemplate<FishData>(id);   // 标准 API 直查从实例（声明类型内 O(1)）
    }
}

// ②（可选）玩家面新域=新 GameplayConfig 子类，系统换泛型参数即完成路由
// ③ 数据注册/注销走模块 API（勿直写 Config）
this.GetModule<GameplayModule>()?.RegisterInstance(data.Id, data);
// ④ 非系统消费方共享读：GetModule<GameplayModule>().Config.GetTemplate<...>(...)
```

- **玩法切换**：激活集变化重跑 `CollectAndValidate`（重建从实例）；退场域走模块 `TryRelease`（安全约束防拆活数据；禁直调主 Config TryRelease——漏从实例同步）。
- **取数口径**：系统内物体数据（模板/实例）取数一律走 DataConfig（标准 API，仅声明类型及其子类可见）；非 GameplaySystem 消费方经模块 `.Config` 共享读（约定级软隔离，见 §5.5）。
- **禁止**：直写主/从 Config（从实例写直接拒绝——五直接+一批全部拦截；主实例直写绕过同步推送）；在系统 OnInit 消费 DataConfig（模块收集晚于系统 OnInit）；在框架层引用游戏层类型（红线）。
- **概率玩法（CloudSystem）**：波4 降级接入位——`CloudSystem : GameplaySystem<CloudGameModel>` 子 GO 挂载即路由到玩家面域（辅助玩法，本版暂不介入）。

## 九、相关文档

- 设计定案：[血量版架构总体设计 §2.4](血量版本/血量版架构总体设计.md)
- 首发系统实现：[血量版实现设计](血量版本/血量版实现设计.md)（DamageSystem API/算法/命中链）
- 框架基座：[框架设计文档](框架设计文档.md) §4.7
- 数据管线：`DragonBreakSeaHPGamepaly/GameData/README.md`（.duowei→xlsx→Luban→游戏）
