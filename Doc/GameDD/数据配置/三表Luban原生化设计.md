---
类型: 配置数据
状态: 已实现
版本: 0.3
更新日期: 2026-08-25
来源策划: "[[GamePlan/鱼关卡/鱼潮关卡/鱼潮关卡设计规范]]"
所属模块: [LubanDataMapper]
关联系统: [WaveSystem, GameModel]
关联数据: [FishData, FishGroupData, FishWaveData, FishEvent]
---

# 三表 Luban 原生化设计

> 目的：把当前"Excel 编辑 + PowerShell 转换"的临时方案，改为 **Luban 官方机制原生支持**的正式方案。本文档解释清楚"是什么、为什么、怎么做"，供负责人决策与工程师执行。

---

## 一、现状与问题（我们现在的做法）

```mermaid
%%{init: {'theme': 'base', 'themeVariables': {
  'primaryColor': '#15607A','primaryBorderColor': '#0D4659','primaryTextColor': '#ffffff',
  'lineColor': '#2A9D8F','secondaryColor': '#F0F7FA','secondaryBorderColor': '#2A9D8F',
  'secondaryTextColor': '#0D4659','clusterBkg': '#E8F2F7','clusterBorder': '#2A9D8F'}}}%%
graph LR
    A[三张 xlsx<br/>策划编辑] -->|from_xlsx.ps1 ×3<br/>Name→GUID 映射| B[Output JSON<br/>原格式]
    B --> C[Luban gen]
    C --> D[StreamingAssets/luban]
    style A fill:#FFF3D6,stroke:#D4A843
```

现状：三张 xlsx **不是** Luban 的输入。真正读入 Luban 的还是中间 JSON，中间隔了一层自研 PowerShell 转换（3 个 `from_xlsx` 脚本 + merge 接入，~600 行）。

问题：

| # | 问题 | 后果 |
|---|------|------|
| 1 | Name→GUID 映射逻辑是**自研**，Luban 不知道引用关系 | 断链校验靠 validate.ps1 兜底，防线分散；Luban 生成期不查引用 |
| 2 | Timeline 按关卡归组是脚本手写 | Luban 侧无 `GetByLevelId` 索引，运行时仍全表扫 |
| 3 | 嵌套条件（DataConditions×2/ListenEvents×2/chain×3）拍平成 27 列 | 超 2 组条件/超 3 链就**装不下**，是硬天花板 |
| 4 | 6 个 PS 脚本长期维护 | 每张表两份（to/from），改 schema 要同步改脚本 |

而 FishData.xlsx 那张表是**真原生**（Luban 直接读，`bye~` 即验证），三表却享受不到同等待遇——因为三个需求点过去被我判定为"Luban 做不了"，实际上 Luban 都有官方机制，是我当时不熟。

---

## 二、Luban 官方机制讲解（三个概念，配我们的例子）

### 2.1 `ref` —— 引用别的表（解决"GUID 隐形"）

> **⚠️ v0.3 机制纠偏（两批实战核实）**：v0.1 原描述"ref 生成期自动把名字替换成 Id"**不准确**。Luban ref 的真实机制是 **"引用列的值 = 目标表主键"的校验**，不做替换。想填人话名，就必须把**目标表的主键定义成那个名字列**（Id 降为普通列，运行时由映射层反查）。落地语法与三处纠偏见 §2.1.1。

**是什么**：schema 里给字段类型加 `#ref=表名` 后缀，声明"这一列的值必须是目标表主键集合中的值"。策划在 Excel 里填**主键值**（我们把它定义成人话名），Luban 生成时校验命中、不命中直接 FAIL。

```xml
<!-- 正确语法（v0.2 落地版）：ref 是类型后缀，不是 XML 属性 -->
<var name="FishRef" type="string#ref=cfg.TbFishData"/>
```

策划填 `XiaoJianYu`（它就是 TbFishData 的主键 RefName）→ 产物里原样输出 `XiaoJianYu`，映射层反查成运行时 Id。

- 填错名字（表里没有）→ Luban **生成直接 FAIL**，不用等 validate ✓（第 1 批实测活捉过断链）
- 多表 ref：`type="string?#ref=cfg.TbCustomPathConfig,cfg.TbRandomPathConfig"`（逗号并列）
- nullable + ref 组合：`string?#ref=...` 空值跳过校验 ✓

#### 2.1.1 落地纠偏记录（供后人少走弯路）

| # | 原以为 | 实际 |
|---|--------|------|
| 1 | `ref="表.列"` 是 XML 属性 | 是**类型后缀** `type="string#ref=表名"`，写属性直接报"未知属性 ref" |
| 2 | ref 可以指向任意列（如 RefName 列） | 只能指向**表主键**；要填人话名就得让名字列成为主键（`<table index="RefName"/>`），Id 变普通列 |
| 3 | sep 写在元素类型后 `list,string,sep=|` | 写在**容器**上 `(list#sep=|),string` |

**主键换名的连锁**（第 1/2 批已全部落地）：FishData→RefName、FormationData/CustomPath/RandomPath/GroupData/FishWaveData/FishEvent→Name。生成代码 `DataMap` 键即人话名（`Get("XiaoJianYu")`），运行时数字 Id/GUID 由 LubanDataMapper 反查还原——游戏对象模型零改动。
### 2.2 多级表头 + `sep` —— 嵌套结构（解决"条件/白名单"）

**是什么**：Luban Excel 表头支持三层：`##var`（字段名）/ `##type`（类型）/ `##`（中文注释）。嵌套 bean 或数组有两种官方填法：

**A. 数组用 `sep`**（一个格子装多个值）：

```
##var    | NextLevelIds       |
##type   | list,string,sep=\| |
##       | 白名单关卡          |
（数据行）  9009|9007|9006      ← 一格填完
```

**B. bean 数组用多级表头**（`##var` 下面再加一行子字段名，每组占几列）：

```
##var    | DataConditions                     | DataConditions2                  |
##var    | propertyPath | op | value | isOr    | propertyPath | op | value | isOr |
##type   | list,DataCondition                 | ...
```

**C. 多行读取**（字段名前加 `*`，一行一个元素）——条件数量**无上限**，这正是我们拍平成 27 列做不到的。

### 2.3 独立表 + `<index>` —— 一对多明细（解决 Timeline）

**是什么**：一对多（一关 N 个事件）不塞主表，拆成独立表，声明索引列：

```xml
<table name="TbWaveTimeline" value="WaveTimelineEntry" index="LevelName" .../>
```

Luban 生成代码自动带 `GetByLevelName("龙宫海域")` ——返回该关全部事件列表。**运行时聚合是引擎给的**，不用脚本归组、不用全表扫。

对比：我现在 from_xlsx.ps1 里手写的"按关卡名归组 + 写回主表 Timeline 数组"，就是在模拟这个 index。

---

## 三、目标态（改完后的样子）

```mermaid
%%{init: {'theme': 'base', 'themeVariables': {
  'primaryColor': '#15607A','primaryBorderColor': '#0D4659','primaryTextColor': '#ffffff',
  'lineColor': '#2A9D8F','secondaryColor': '#F0F7FA','secondaryBorderColor': '#2A9D8F',
  'secondaryTextColor': '#0D4659','clusterBkg': '#E8F2F7','clusterBorder': '#2A9D8F'}}}%%
graph LR
    A[三张 xlsx<br/>策划只填人话名] -->|Luban 原生读取<br/>ref/index/多级表头| B[Luban gen]
    B --> C[StreamingAssets/luban]
    B --> D[生成代码<br/>含 ref 校验 + GetByLevelName]
    style A fill:#DFF5E1,stroke:#4CAF50
```

自研转换层（3 个 from_xlsx + merge 接入）**整体退役**，merge.ps1 回归"只拷贝 xlsx 到 Output/"的薄管道。

---

## 四、Schema 改造清单（defines.xml diff 预览）

### 4.1 被引用表：声明唯一名

```xml
<!-- FishData：Name 变为引用目标（须唯一） -->
<bean name="FishData">
  <var name="Id" type="int"/>
  <var name="Name" type="string"/>  <!-- +唯一名治理（见 §6） -->
  ...
</bean>

<!-- FormationData / PathConfig / FishEvent 同理：Name 均须唯一 -->
```

### 4.2 GroupData：FishId/FormationId/PathId 加 ref

```xml
<bean name="FishGroupData">
  <var name="Id" type="string"/>
  <var name="FishId" type="string" ref="TbFishData.Name"/>          <!-- 改：填鱼名 -->
  <var name="FormationId" type="string?" ref="TbFormationData.Name"/> <!-- 改：填阵型名 -->
  <var name="PathId" type="string?" ref="TbCustomPathConfig.Name,TbRandomPathConfig.Name"/> <!-- 跨两表 ref -->
  ...
</bean>
```

### 4.3 WaveData：NextLevelIds 加 sep + Timeline 拆独立表

```xml
<var name="NextLevelIds" type="list,string,sep=|"/>   <!-- 一格 9009|9007 -->
<var name="UnlockConditions" type="list,DataCondition"/> <!-- 多级表头，无上限 -->

<!-- 新表：Timeline 明细（替代主表 Timeline 字段） -->
<bean name="WaveTimelineEntry">
  <var name="LevelName" type="string" ref="TbFishWaveData.Name"/>  <!-- 关卡名引用 -->
  <var name="EventName" type="string" ref="TbFishEvent.Name"/>     <!-- 事件名引用 -->
  <var name="TriggerTime" type="float"/>
</bean>
<table name="TbWaveTimeline" value="WaveTimelineEntry" index="LevelName" input="WaveData.xlsx@Timeline" mode="list"/>
```

### 4.4 ConditionEvent：嵌套全部原生化

```xml
<var name="DataConditions" type="list,DataCondition"/>   <!-- 多级表头 -->
<var name="ListenEvents" type="list,EventCondition"/>    <!-- 二层嵌套：多级表头 y1 级 -->
<var name="TriggerEventIds" type="list,string,sep=," ref="TbFishEvent.Name"/>  <!-- 逗号分隔填事件名 -->
<var name="FishRef" type="string?" ref="TbFishData.Name"/>   <!-- 鱼种名（含排队变体行） -->
<var name="GroupRef" type="string?" ref="TbFishGroupData.Name"/> <!-- 组名 -->
```

### 4.5 运行时映射层改动（LubanDataMapper）

- `FillWaterDict`：GroupData 生成字段从 `FishId/FormationId`（GUID 字符串）→ 已是解析后 Id（ref 在生成期已替换），**映射层基本不变**
- `FillFishEvents`：TriggerEventIds 同上
- `FillWaterDict` 的 Timeline：改从 `TbWaveTimeline.GetByLevelName()` 聚合进 FishWaveData.Timeline（或游戏层直接持索引，二选一，实现时定）
- WaveSystem/游戏代码**零改动**（仍读旧对象模型）

---

## 五、Excel 表头样张（策划视角预览）

### GroupData.xlsx（改造后）

| ##var | SubType | Id | Name | **FishId** | Count | ... | **FormationId** | **PathId** |
|---|---|---|---|---|---|---|---|---|
| ##type | string | string | string | **string(ref鱼)** | int | | **string(ref阵型)** | **string(ref路径)** |
| ## | 子类 | 组ID | 组名 | **鱼种名** | 数量 | | **阵型名** | **路径名** |
| 行1 | FormationFishData | 6421 | 龙宫鱼潮_矩形 | **小剑鱼** | 14 | | **矩形_56条** | **随机_内3外2** |

策划全程看到/输入的都是人话名；**没有任何 GUID**。下拉仍用引用 sheet 做数据验证（Excel 层体验不变）。

### WaveData.xlsx（主表 + Timeline 明细双 sheet）

主表：

| ##var | Id | Name | Duration | ... | NextLevelIds | UnlockConditions… |
|---|---|---|---|---|---|---|
| ##type | string | string | float | | **list,string,sep=\|** | 多级表头… |
| 行1 | 9001 | 龙宫海域 | 600 | | **9009\|9007\|9006** | （每组条件 4 列，无上限） |

Timeline 明细 sheet（一关多行，`*` 多行字段）：

| ##var | *LevelName | *EventName | *TriggerTime |
|---|---|---|---|
| ##type | string | string | float |
| 行1 | 龙宫海域 | 小剑鱼 循环 | 0 |
| 行2 | 龙宫海域 | 凤尾鱼 循环 | 2 |

---

## 六、唯一名治理（前置硬条件，最大工作量）

`ref` 要求被引用列**全局唯一**。现网数据现状与治理量：

| 表 | 现状 | 治理动作 | 量 |
|---|------|---------|---|
| FishData | 64 条中 CiTun 等变体与本体同名（FishId 1010 vs 1310） | 变体改名（如 `CiTun_FX`）；改名需同步 FishSpawnSystem 前缀匹配逻辑确认（`_` 前缀分组语义） | ~27 条变体 |
| FishData（新增） | 8 个排队预制体（`XiaoJianYu_Path` 等）无 FishData 行，事件靠预制体名引用 | **注册 8 行变体**（Id 1xxx 段新号 + Name=预制体名，同 Effect 变体先例）；8 条存量事件改填数字 Id | +8 行 |
| FormationData | 315 条中 12 处重名（形状生成 vs 摆位同名） | 重名阵型改名（策划 5 分钟级） | 12 处 |
| ConditionEvent | 396 条中 63 处事件名重复（不同关的 w1/w2 同名） | 事件名加关卡前缀（如 `9201_w1`）——**语义上也更清晰** | 63 处 |
| PathConfig | 无重名 | 无需治理 | 0 |

> 治理原则：**改名不改 Id**——Id（GUID/数字）是运行时键，改名只影响人读与 ref 解析。改名后旧 JSON 基线同步重新生成。

---

## 七、TriggerId 两态化（已定案 v0.2，负责人裁决）

ConditionEvent.TriggerId 现状是一个字符串装三种值：鱼种 Id（388 条）/ 组 Id / 预制体名（8 条排队事件，如 `XiaoJianYu_Path`）。

**定案：排队预制体注册进 FishData，TriggerId 收敛为纯两态。**

- 依据：`xxx_Path` 排队变体本质就是一条鱼——路径烤进预制体的变体。FishData 已有**同模式先例**：Effect 变体行（CiTun 本体 1010 + 特效变体 1310 并存）。排队变体照此注册 8 行（自有 Id + Name=`XiaoJianYu_Path` 等），即可被数字 Id 引用
- schema：两列 nullable ref，无自由字符串列——**全部引用受 Luban 生成期校验**

```xml
<var name="FishRef" type="string?" ref="TbFishData.Name"/>
<var name="GroupRef" type="string?" ref="TbFishGroupData.Name"/>
```

- 合并：映射层 `FishRef ?? GroupRef` → TriggerId（数字字符串），FishSpawnSystem 的 Spawn() 数字分发**零改动**
- 运行时小改（工程师，关卡系统侧）：SpawnFishById 对排队变体行应用与 SpawnByName 相同的 SetData 反查（排队缓存按鱼名索引的坑，见 FishSpawnSystem L68-70 注释）；SpawnByName 降级为内部实现细节，不再是配置填值方式
- 8 条存量事件数据迁移：预制体名 → 对应变体行 Id（一次性改数据，随第 2 批执行）

---

## 八、实施步骤（建议 2 批）

| 批次 | 内容 | 预估 |
|---|------|------|
| **第 1 批：治理 + GroupData** | ① 唯一名治理（FishData 27 + Formation 12 + Event 63）② FishData/Formation/Event 表 Name 唯一性进入 validate.ps1 常态校验 ③ GroupData ref 化（FishId/FormationId/PathId）④ Excel 表头改造 + 等价验证（旧 PowerShell 链 vs 新原生链产物对比） | 1-1.5 人日 |
| **第 2 批：WaveData + ConditionEvent** | ⑤ WaveData：sep + UnlockConditions 多级表头 + Timeline 拆表 index ⑥ ConditionEvent：嵌套多级表头 + 链 sep + FishRef/GroupRef 两列 ⑦ 排队预制体注册 FishData 8 行 + 存量 8 条事件改数字 Id + SpawnFishById 排队 SetData 适配（工程师）⑧ 映射层适配（GetByLevelName 聚合 / TriggerId 两态合并）⑨ 3 个 from_xlsx + merge 三表接入**退役** ⑩ 全链等价 + 游戏回归 | 1-1.5 人日 |

每批结束跑：等价验证（产物对比）+ validate 0 FAIL + Loader PASS + 游戏冒烟。

---

## 九、风险与边界

| 风险 | 应对 |
|---|---|
| 唯一名治理牵动 FishSpawnSystem 前缀匹配（`_` 分组语义） | 治理改名规则避开 `_`（用 `-FX` 后缀），或先跑 B1 规则预检 |
| 跨两表 ref（PathConfig Custom+Random）Luban 支持度 | 文档已确认多表 ref 语法；若不稳，退化为合并 PathConfig 引用 sheet 单表（Excel 层不变） |
| Timeline 拆表后产物结构变化 | 等价验证以**映射层输入后对象**为准对比（产物文件结构允许差异，游戏语义等价即可） |
| 旧 PowerShell 链退役时机 | 新链等价 + 游戏回归通过后才删（双源期，同 FishData 模式） |
| WaveData.xlsx 当前已提交（118da96f） | 保留作为编辑入口成果，表头按本设计第 2 批重做 |

---

## 十、决策记录（v0.2 已全部定案）

1. **方案总方向** ✅ 统一 Luban 原生化（ref/index/多级表头），PowerShell 适配层验证通过后退役
2. **TriggerId** ✅ 两态化：排队预制体注册为 FishData 变体行（Effect 先例），FishRef/GroupRef 双 nullable ref，无自由字符串列（§7）
3. **数据治理分工** ✅ 游鱼系统负责鱼种/阵型/路径数据治理（FishData 变体改名 + 排队 8 行注册、Formation 12 处）；关卡系统负责事件数据治理（Event 63 处重名）+ TriggerId 运行时适配
4. **批次** ✅ 两批执行（§八）：第 1 批治理+GroupData → 第 2 批 WaveData+ConditionEvent
