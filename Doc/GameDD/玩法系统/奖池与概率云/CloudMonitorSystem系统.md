---
类型: 系统设计
关联模块:
  - CloudModule
关联系统: []
关联数据:
  - GameModel
  - PlayModel
状态: 已实现
版本: 3
更新日期: 2026-09-02
---

# CloudMonitorSystem 云监控系统

> 概率云运行时数值监控系统。以 OnGUI 调试面板形式实时展示池数据、命中概率分解、会话统计与真实现金流（硬币投入/出票结算/实际抽水率），回答"玩家不结算时是否完全抽水"这类局内 RTP 无法回答的问题。
> 纯调试用途：打包时删除 `Assets/Scripts/Module/CloudModule/Monitor/` 目录即可整体移除。

---

## 一、系统概述

### 1.1 架构位置

```mermaid
%% CloudMonitorSystem 架构位置：挂在 CloudModule 同物体，被自动扫描注册
%%{init: {'theme': 'base', 'themeVariables': {
    'primaryColor': '#15607A','primaryBorderColor': '#0D4659','primaryTextColor': '#ffffff',
    'lineColor': '#2A9D8F','secondaryColor': '#F0F7FA','secondaryBorderColor': '#2A9D8F',
    'secondaryTextColor': '#0D4659','tertiaryColor': '#FFF3D6','tertiaryBorderColor': '#D4A843',
    'tertiaryTextColor': '#0D4659','clusterBkg': '#E8F2F7','clusterBorder': '#2A9D8F',
    'edgeLabelBackground': '#ffffff'
}}}%%
graph TD
    subgraph "CloudModule GameObject"
        CM["CloudModule<br/>模块"]
        CMS["CloudMonitorSystem<br/>系统"]
    end
    subgraph "Monitor/ 纯 C# 面板类"
        MP["MonitorPanel<br/>面板基类"]
        P6["Global / Player / Compare<br/>PvsGlobal / LastShot / CashFlow"]
        MS["MonitorStyles<br/>样式与绘制工具"]
    end
    Cloud["ColorfulCloud.Cloud<br/>概率引擎（DLL）"] 
    Native["CloudNative.dll<br/>C++ 概率核心"]
    CM -->|自动扫描注册| CMS
    CMS --> MP --> P6
    CMS --> MS
    P6 -.->|只读轮询| Cloud
    CMS -.->|SetDebugMode| Native
    Cloud -.->|P/Invoke| Native
```

### 1.2 所属 Module

| 所属 Module | 挂载方式 | 获取方式 |
|------------|---------|---------|
| CloudModule | 同一 GameObject，`Module.Init` 用 `GetComponentsInChildren<System>(true)` 自动扫描注册 | `this.GetSystem<CloudMonitorSystem>()` |

### 1.3 关键依赖

| 依赖 | 获取方式 | 用途 |
|------|---------|------|
| CloudModule | `this.GetModule<CloudModule>()` | 取 `Cloud` 引擎与 `Config`（GameModel） |
| Cloud.Model（CloudConfig） | `Module.Cloud.Model` | GlobelModel / 各玩家 PlayModel 数据源 |
| Cloud.LastPourOut（静态） | 直接访问 | 最后一发命中判定快照（LastShot 面板） |
| CloudNative.dll | P/Invoke `CloudEngine_SetDebugMode` | C++ 调试模式开关（显示池控修正值） |

---

## 二、公开 API

系统本身不对外提供业务 API，仅提供监控交互能力：

| 成员 | 类型 | 说明 |
|------|------|------|
| `SelectedPlayer`（面板基类属性） | `int` | 当前查看的玩家索引（0 起），Ctrl+←/→ 切换 |
| 面板开关 | 快捷键 | Ctrl+F1~F7 独立开关 6 个面板，见 [七、调试方法](#七调试方法) |
| C++ 调试模式 | 快捷键 | Ctrl+F6 切换，开启后 LastShot 显示池控修正值 |

调用示例（在其他 System/Controller 中控制监控）：

```csharp
/// <summary>
/// 获取监控系统引用（一般由调试代码使用）。
/// </summary>
var monitor = this.GetSystem<CloudMonitorSystem>();
```

---

## 三、核心实现

### 3.1 生命周期

```mermaid
%% CloudMonitorSystem 生命周期：扫描注册 → 绑模块 → 每帧快捷键/轮询绘制
%%{init: {'theme': 'base', 'themeVariables': {
    'primaryColor': '#15607A','primaryBorderColor': '#0D4659','primaryTextColor': '#ffffff',
    'lineColor': '#2A9D8F','secondaryColor': '#F0F7FA','secondaryBorderColor': '#2A9D8F',
    'secondaryTextColor': '#0D4659','tertiaryColor': '#FFF3D6','tertiaryBorderColor': '#D4A843',
    'tertiaryTextColor': '#0D4659','clusterBkg': '#E8F2F7','clusterBorder': '#2A9D8F',
    'edgeLabelBackground': '#ffffff'
}}}%%
graph LR
    A["Module.Init<br/>扫描注册"] --> B["OnInit<br/>GetModule+创建面板"]
    B --> C["Update<br/>快捷键/玩家切换"]
    C --> D["OnGUI<br/>轮询 Model 绘制"]
    D --> C
```

| 阶段 | 回调 | 说明 |
|------|------|------|
| 注册 | `Module.Init` 扫描 | 与 CloudModule 同物体，自动 `RegisterSystem<CloudMonitorSystem>` |
| 初始化 | `OnInit()` | `GetModule<CloudModule>()` 绑引用并创建 6 个面板。注意此时 CloudModule.OnInit 尚未执行、`Cloud` 未创建，面板绘制时才访问（有 null 保护） |
| 运行时 | `Update()` | Ctrl+F1~F7 开关、Ctrl+←/→ 切换玩家、Ctrl+F6 调试模式 |
| 绘制 | `OnGUI()` | 每帧轮询 Model `.Value`（调试面板不引入事件订阅） |

### 3.2 面板类体系

| 类 | 职责 |
|----|------|
| `CloudMonitorSystem` | 管理器：面板注册表（ViewFlags→面板）、快捷键、窗口布局、调试模式 |
| `MonitorPanel`（抽象） | 窗口 chrome（标题/拖拽/提示行）、`SafeGetPlayer` 防越界 |
| `MonitorStyles`（静态） | GUIStyle 缓存、调色板、`DrawRow/DrawSection/DrawCol/RTPColor/CorrColor` |
| `GlobalPanel` | 全局池数据 + 当前天气周期（Ctrl+F1） |
| `PlayerPanel` | 单玩家池数据 + 会话统计（Ctrl+F2） |
| `ComparePanel` | 全玩家横向对比表 + 全局汇总行（Ctrl+F3） |
| `PlayerVsGlobalPanel` | 单玩家 vs 全局两列对比（Ctrl+F4） |
| `LastShotPanel` | 最后一发命中判定分解（Ctrl+F5） |
| `CashFlowPanel` | 现金流总账：投币/出票/余额/实际抽水率（Ctrl+F7） |

### 3.3 关键技术点

- **只读原则**：监控系统不修改任何 Model 数据（System 也不能 SendCommand），所有展示值来自轮询 `BindableProperty.Value` 与计算属性
- **GUID 保留迁移**：由旧 `CloudMonitorOverlay`（普通 MonoBehaviour）改造而来，文件与 .meta 一同 `git mv`，场景组件引用不断
- **打包移除**：整个 `Monitor/` 目录为调试代码，无任何业务代码引用它

---

## 四、数值由来

本章逐个解释面板显示值的公式与代码出处。数据流总览：

```mermaid
%% 数值数据流：投币/发炮/命中/出票四类 Command 写入 Model，面板只读
%%{init: {'theme': 'base', 'themeVariables': {
    'primaryColor': '#15607A','primaryBorderColor': '#0D4659','primaryTextColor': '#ffffff',
    'lineColor': '#2A9D8F','secondaryColor': '#F0F7FA','secondaryBorderColor': '#2A9D8F',
    'secondaryTextColor': '#0D4659','tertiaryColor': '#FFF3D6','tertiaryBorderColor': '#D4A843',
    'tertiaryTextColor': '#0D4659','clusterBkg': '#E8F2F7','clusterBorder': '#2A9D8F',
    'edgeLabelBackground': '#ffffff'
}}}%%
graph TD
    ThrowCoin["ThrowCoin<br/>投币"] -->|Water+分 Coins+币 TotalCoinIn+币| PM["PlayModel"]
    UsePoints["UsePoints<br/>发炮"] -->|Water−炮分 Release+炮分| PM
    UsePoints -->|Gather+炮分| GM["GlobelModel"]
    Revenue["PointsRevenue<br/>命中"] -->|Water+奖分 Gather+奖分| PM
    Revenue -->|Release+奖分| GM
    Print["PrintTickets<br/>出票"] -->|TotalTicketOut+票| PM
    Print -->|TotalTicketOut+票| GM
    PM --> Panels["监控面板"]
    GM --> Panels
```

### 4.1 池数据（Global / Player / Compare / PvsGlobal 面板）

**Gather / Release 的语义在玩家与全局之间是镜像的**，这是理解所有池数据的前提：

| 模型 | Gather（聚集池） | Release（释放池） |
|------|----------------|------------------|
| 玩家 PlayModel | 累计**获得**（命中得分，`PointsRevenue` 写入） | 累计**消耗**（发炮扣分，`UsePoints` 写入） |
| 全局 GlobelModel | 全场**总投入**（Σ 所有玩家发炮） | 全场**总产出**（Σ 所有玩家命中） |

| 显示值 | 公式 | 出处 |
|--------|------|------|
| 目标抽水率 | `Raindrops%`，后台配置的抽水点（约束 0<v≤20） | `CloudModel.Raindrops` |
| 目标 RTP | `1 − Raindrops/100` | 面板计算 |
| 实际 RTP（玩家） | `Gather/Release`（获得/消耗） | 面板计算，与 C++ 池控同口径 |
| 实际 RTP（全局） | `Release/Gather`（总产出/总投入） | 面板计算 |
| 实时抽水率 | `(1 − Gather/Release) × 100` | `CloudModel.RealTimeRaindrops` 计算属性 |
| CanPour | `Gather − Release`（玩家=净赢，全局=净收） | `CloudModel.CanPour` |
| 玩家修正系数 | 冷启动（消耗≤100）为 1.0；否则 `clamp(目标RTP/max(实际RTP,0.01), 0.2, 4.0)` | 面板按 C++ 同逻辑复算做对照 |
| GatherReleaseR | `Gather/Release` 原始比率 | `CloudModel.GatherReleaseRaito` |

`Gather`/`Release` 类型为 `RealtimeSumProperty<long>`（DLL 内）：除累计值外还带每秒快照（默认 16 小时）、`LastestIncrement`、区间增量与平均速率查询；由 `CloudModule.Update()` 每帧 `Tick(deltaTime)` 推进快照。

**当前周期区**（Global 面板）：`Cloud.CurrentCycle` 来自 `CloudModule.GnerateCloudCycle()` 按当前关卡 `FishWaveData.Profile.Type` 分支生成——Standard 为固定预算摆幅+正负交替天气组（修复了旧版 `Random.Range(x,x)` 占位 bug），Variation 在标准基础上 ×Intensity 放大预算/缩短时限，FishTide 为短周期全面偏晴（负 raindrops）；周期队列由 `TimeFSMQueue` 限时轮换，快空时自动再生（新 profile 下一批自然生效）；完成条件（`TimeCondition`）：`|RealTimeRaindrops − cycle.raindrops| < 0.15`。

### 4.2 概率链（LastShot 面板）

一次命中判定从 `CloudModule.GetCloudWater(playerId, waterId, magnification)` 进入，完整链路：

```text
C# 侧（Cloud.GetWater）：
  cycleFactor  = clamp(1 − CurrentCycle.raindrops/40, 0.5, 1.0)   ← 天气周期修正
  targetRTP    = 1 − GlobelModel.Raindrops/100                    ← 目标 RTP
  categorySeed = int.Parse(waterId前4位) × 100000 + Random(0~99999)

C++ 侧（ProbabilityEngine.cpp ShouldHit）：
  baseProb  = BaseCoef / Volume^ProbExponent                       ← 基准命中率（SystemConfig 可配）
  playerCorr = clamp(targetRTP/max(实际玩家RTP,0.01), 0.5, 2.0)    ← 消耗>100 才启用
  globalCorr = clamp(targetRTP/max(实际全局RTP,0.01), 0.5, 2.0)
  poolCorr  = globalCorr×0.6 + playerCorr×0.4                     ← 池控修正
  raw       = clamp(baseProb × cycleFactor × poolCorr, 0.0001, 0.95)
  missBoost = min(1 + 连败数×0.15, 3.0)                            ← 连败补偿
  hit       = MT19937.NextDouble() < raw × missBoost              ← 每类鱼独立种子
  返回      = hit ? Volume × magnification : 0
```

LastShot 面板字段与之一一对应（`Cloud.LastPourOut` 静态快照）：基准命中率=baseProb、周期系数=cycleFactor、玩家/全局/综合池修正=三个 Corr、最终命中概率=raw×missBoost、随机值=NextDouble 结果、结果=是否命中及 Volume。

**基准概率曲线**（`baseCoef / Volume^probExponent`，SystemConfig 可配，默认 0.459/1.2）：

| Volume | 基准概率 | 经 clamp(0.0001, 0.95) 后 |
|-------:|---------:|--------------------------:|
| 1 | 45.9% | 45.9% |
| 2 | 20.65% | 20.65% |
| 5 | 6.86% | 6.86% |
| 10 | 2.89% | 2.89% |
| 50 | 0.424% | 0.424% |
| 100 | 0.182% | 0.182% |
| 500 | 0.0202% | 0.0202% |
| 1000 | 0.00857% | **0.01%（触底）** |
| 5000 | 0.00104% | **0.01%（触底）** |
| 10000 | 0.000421% | **0.01%（触底）** |

要点：Volume 超过约 1000 后基准概率全部触底 0.01%，实际命中只能靠连败补偿（最高 ×3）与池控修正（最高 ×2）抬升到约 0.06%（约 1667 发中一次）。随机数精度不是问题：MT19937 的 `NextDouble() = y/2^32`，分辨率为 2.3e-10，远小于 0.0001 阈值。

### 4.3 会话统计（Player 面板"会话"小节）

会话用于回答"当前这位玩家坐下以来的表现"，换人自动重开，**只重置会话基线、不动机位累计池**：

| 显示值 | 公式 | 出处 |
|--------|------|------|
| 状态 | `SessionActive = Water>0 \|\| Coins>0`；出票 ResetStatus 或输光后自动空闲 | `PlayModel.SessionActive` |
| 会话起点 | 空闲状态下首次投币时 `BeginSession()` 记录基线 | `PlayerCommand.ThrowCoin` |
| 会话消耗 | `Release.Value − SessionBaseRelease` | `PlayModel.SessionSpent` |
| 会话获得 | `Gather.Value − SessionBaseGather` | `PlayModel.SessionEarned` |
| 会话 RTP | `会话获得 / 会话消耗` | 面板计算 |
| 会话时长 | `Time.time − SessionStartTime` | `PlayModel.SessionStartTime` |
| 累计投币/出票 | `TotalCoinIn`（币）/ `TotalTicketOut`（票），机位历史总账，不随换人清零 | `PlayerCommand.ThrowCoin / PrintTickets` 写入 |

设计要点：会话统计不需要定时器检测换人——余额和币数同时归零即视为机位空闲，下次投币自动成为新会话起点。

### 4.4 现金流（CashFlow 面板）

局内 RTP 只看"发炮↔命中"循环，看不到硬币进、彩票出的资金主线。现金流区把两端补齐：

| 显示值        | 公式                                                           | 说明                       |
| ---------- | ------------------------------------------------------------ | ------------------------ |
| 累计投币       | `TotalCoinIn` 币 → `× PointsRate`（几分一币，默认 10）= 投入分            | `ThrowCoin` 写入玩家+全局总账    |
| 累计出票       | `TotalTicketOut` 票 → `× PointToLotteryRate`（几分一票，默认 10）= 出票分 | `PrintTickets` 写入玩家+全局总账 |
| 场上余额       | `Σ 各玩家 Water`                                                | 尚未出票的沉淀分                 |
| **实际抽水率**  | `(投入分 − 出票分) / 投入分`                                          | 真实现金流抽水，着色对比目标抽水点        |
| 局内 RTP（对照） | `Release/Gather`（全局口径）                                       | 不含余额沉淀，仅供对照              |
| 资金效率（对照）   | `Release / (Gather + 场上余额)`                                  | 每元沉淀+消耗产生多少回报            |

为什么需要两个口径：玩家投 100 分、打到 0 分不结算走人时，局内 RTP 显示"获得30/消耗130 ≈ 23%"，而实际抽水率是 `(100−0)/100 = 100%`——余额沉淀被消耗光的部分正是游乐场的真实利润，局内口径完全看不到这一层。

### 4.5 已知边界

- **Cloud.dll 索引器 off-by-one**：`CloudConfig` 的 `Models` 列表含 GlobelModel 共 `PlayerCount+1` 项，但索引器上界为 `index < PlayerCount`，末位玩家（P11）经索引器不可达。所有面板统一走 `MonitorPanel.SafeGetPlayer` 钳制到 `[1, PlayerCount−1]`，不会抛"玩家索引越界"。如需修复须改 Cloud 项目源码重编 DLL
- **池控修正值默认隐藏**：C++ 侧 `debugMode` 关闭时 `PlayerCorrection/GlobalCorrection/PoolCorrection` 输出 0（防泄漏池控策略），Ctrl+F6 开启后 LastShot 才显示真实值
- **会话时长精度**：基于 `Time.time`（本局运行时间），不做跨断电持久化

---

## 五、配置与数据

### 5.1 配置字段

| 字段 | 所在模型 | 类型 | 说明 |
|------|---------|------|------|
| `PointsRate` | GameModel | `BindableProperty<int>`（默认 10） | 几分一币，现金流"投入分"换算 |
| `_targetRaindrops` | SystemConfig | `ConfigProperty<int>`（默认 10） | 全局目标抽水点，按关可被 FishWaveData.Profile 覆盖 |
| `_baseCoef` | SystemConfig | `ConfigProperty<float>`（默认 0.459） | 基准概率系数，`× Volume^(-ProbExponent)`，运行时下发 C++ |
| `_probExponent` | SystemConfig | `ConfigProperty<float>`（默认 1.2） | 概率衰减指数，`BaseCoef × Volume^(-ProbExponent)` |
| `PointToLotteryRate` | GameModel | `BindableProperty<int>`（默认 10） | 几分一票，现金流"出票分"换算 |
| `Raindrops` | GlobelModel | `ConstraintsProperty<int>`（0<v≤20） | 目标抽水点，全局与玩家同步广播 |
| `TotalCoinIn` | PlayModel | `BindableProperty<long>` | 累计投币（币），机位总账 |
| `TotalTicketOut` | PlayModel | `BindableProperty<long>` | 累计出票（票），机位总账 |
| `SessionBaseGather/Release` | PlayModel | `long` | 会话基线快照 |
| `SessionStartTime` | PlayModel | `float` | 会话起点（Time.time） |

### 5.2 数据来源

| 数据 | 来源 | 说明 |
|------|------|------|
| 池数据 | `Cloud.Model.GlobelModel` / `Cloud.Model[玩家]` | Gather/Release/Water/Raindrops/CanPour |
| 概率分解 | `Cloud.LastPourOut`（静态 ShotSnapshot） | C++ 每次判定后回填 |
| 天气周期 | `Cloud.CurrentCycle` | TimeFSMQueue 当前周期 |
| 现金流 | PlayModel `TotalCoinIn/TotalTicketOut` + GameModel 汇率 | Command 写入 |

---

## 六、扩展指南

### 6.1 新增一个监控面板

1. 在 `Monitor/` 下新建 `XxxPanel.cs`，继承 `MonitorPanel`
2. 实现 `WindowId`（0xC1xx 段取未用值）、`Title`、`OnDraw()`
3. 绘制统一用 `MonitorStyles.DrawSection/DrawRow/DrawCol`，着色用 `RTPColor/CorrColor`
4. 在 `CloudMonitorSystem` 的 `ViewFlags` 加开关位、`OnInit` 面板列表注册、`Update` 加快捷键
5. 玩家相关面板用 `SafeGetPlayer(cloud.Model, index)` 访问玩家模型

### 6.2 代码示例

```csharp
/// <summary>
/// 示例面板：显示全场连败分布。
/// </summary>
public class MissStatPanel : MonitorPanel
{
    /// <inheritdoc/>
    public override int WindowId => 0xC107;
    /// <inheritdoc/>
    public override string Title => "CLOUD MONITOR  |  MissStat";

    /// <inheritdoc/>
    protected override void OnDraw()
    {
        var cloud = Module?.Cloud;
        if (cloud == null) return;
        MonitorStyles.DrawSection("连败统计");
        var s = ColorfulCloud.Cloud.LastPourOut;
        MonitorStyles.DrawRow("最近连败", $"{s.ConsecutiveMisses}");
    }
}
```

---

## 七、调试方法

### 7.1 快捷键

| 快捷键      | 功能                  |
| -------- | ------------------- |
| Ctrl+F1  | Global 全局池数据 + 天气周期 |
| Ctrl+F2  | Player 单玩家 + 会话统计   |
| Ctrl+F3  | Compare 全玩家对比表      |
| Ctrl+F4  | 单玩家 vs 全局对比         |
| Ctrl+F5  | LastShot 最后一发概率分解   |
| Ctrl+F6  | C++ 调试模式（显示池控修正值）   |
| Ctrl+F7  | CashFlow 现金流总账      |
| Ctrl+←/→ | 切换查看的玩家             |

### 7.2 打包移除

删除 `Assets/Scripts/Module/CloudModule/Monitor/` 目录（含本系统与全部面板），场景中 CloudModule 物体上的组件随脚本一并移除，无业务代码引用。

---

## 相关文档

- [奖池与概率云](奖池与概率云.md)
- [鱼与关卡数据配置说明](../../鱼关卡/鱼与关卡数据配置说明.md)
- [游戏参数配置说明](../../数据配置/游戏参数配置说明.md)
