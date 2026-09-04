---
类型: 系统设计
状态: 策划中
版本: 1.0
更新日期: 2026-08-31
来源策划: "[[GamePlan/玩法系统/伤害系统/数值框架]]"
所属模块: [Gameplay]
关联系统: [DamageSystem, WaveSystem, 鱼生成系统]
关联数据: [GameModel, PlayModel, FishWaveData, FishData, FishGroupData]
---

# Cloud 残留清理方案

> 负责人指示：「很多 Cloud 相关内容还没转换到玩法模块的 Damage 系统来，做好后把 Cloud 相关内容删掉」。
> 本文档为**逐项处置方案**（清点结论 + 三列定性 + 分批执行建议），只读代码产出，不改代码；执行由队长派 worker 按批落地。
> 前置背景：Cloud 内核已退役（CloudModule/Cloud.dll/监控脚本已删、SystemConfig 概率参数已删、全库 using ColorfulCloud=0）；
> 现行为 GameplayConfig（模板/实例双字典）+ DamageSystem（伤害判定）。历史「保留至波4」项到期。

---

## 一、总体结论

1. **云语义已全部有等价物或已死**：命中链等价物 = DamageSystem 直接引用（群/个体注册表）；数据域等价物 = GameplayConfig 模板/实例字典；云记账（Gather/Release）等价物 = **无**（消费方全灭，直接删）。
2. **当前工作区存在编译阻断**（FishGroup.cs 盲替换致 FixedFormationFish 调用点悬空），任何清理批次前必须先修复（见 §三 A1）。
3. **两个隐性存量问题**随清理浮出，需负责人裁定：
   - 9003/9008 两关解锁条件「炒场结束」依赖 `WarmingHasEnded`，而该标志在概率云退役后**永不为 true** → 两关当前**永久锁死**（§四 F2）。
   - 3 处炮台开炮门槛用桩表 `s_Levels[0]=10`（CloudModule cannonLevels 遗孤），实际扣费恒 1 → 门槛与消耗不一致（§四 D6）。
4. 预期保留项极少：仅 `FishWaveData.Volume` 切关价值链、`SceneData.WarmingHasEnded`（待裁定）、`LevelConfigWindow` 只读属性过滤逻辑三条真正存活（§五）。

---

## 二、清点范围与证据基线

清点命令基线（2026-08-31 工作区，含未提交改动）：

```text
grep -rln -i "cloud" Assets/Scripts/ --include="*.cs"   → 17 个代码文件
grep -rln -i "cloud" Assets/Prefab/ Assets/Scenes/      → GameManager.prefab / wcy.unity（残留空对象）
语义字段族 Gather/Release/Raindrops/WarmingActive/CycleProfile/WaterDict → 另涉 ~10 文件
数据侧 cfg_tbfishwavedata.json：30 行中 20 行含 PType/PRain（CycleProfile 列有值）；UnlockHuman 4 行
```

工作区未提交状态（清点以此为现状）：

| 项 | 状态 |
|---|---|
| Data/CloudWater/ 鱼数据类（FishData/FishGroupData/FishGroupConfig/FishGroupEnums/FishWaveData） | 已迁 Data/Fish/（未提交，内容等价平移） |
| Module/GameplayModule/GameplayDataExt.cs | 已删（GetTemplate&lt;T&gt; 泛型助手移入包仓 GameplayConfig.cs，包仓未提交） |
| FishGroup.cs | 存在「Cloud→config」盲替换改动（产生编译错，见 A1） |
| Packages/com.kframework | 独立 git 仓，GameplayConfig.cs 有未提交改动（+4 行泛型助手） |

---

## 三、阻断项（先修，批0）

### A1. FishGroup.cs 盲替换破损 —— 编译错误

- **现状**：未提交改动把 `RegisterGroupKillCloud` 机械改名为 `RegisterGroupKillconfig`，但调用方 `FixedFormationFish.cs:112` 仍调 `RegisterGroupKillCloud()` → CS0103 未定义。同时产生垃圾命名：局部变量 `configConfig`（2 处）、注释「查询 configConfig 填入的…」。
- **处置**：调用点与方法本属死写入族（C1），**直接删**调用行（FixedFormationFish.cs:112）+ 整个方法（FishGroup.cs:349-357）+ SpawnMembers 内联同义写入（FishGroup.cs:262-263）；`configConfig` 等盲替换名改回 `gameModel` 等正常命名。
- **注意**：此文件改动在负责人工作区，worker 执行前经队长知会负责人（方案即授权依据）。
- **涉及文件**：`Assets/Scripts/Actor/Character/Group/FishGroup.cs`、`Assets/Scripts/Actor/Character/Group/FixedFormationFish.cs`

### B1. 包仓泛型助手提交固化

- **现状**：`GameplayConfig.GetTemplate<T>()`（包仓未提交 +4 行）承接已删除的 GameplayDataExt.cs，全库 14 处调用点（FishGroup/WaveSystem/FishSpawnSystem/FixedFormationFish/FishInfoModule）依赖它。
- **处置**：**保留**（框架层类型化模板查询面，归属合理）；由负责人/授权在包仓 `Packages/com.kframework` 提交固化（注意包仓独立于主仓 git，双仓提交）。

---

## 四、逐项处置清单

定性三列：**转换**（有 Damage/玩法模块等价物，指明落点）/ **直接删**（死代码死写入）/ **保留**（仍在用，说明消费方）。
执行批号见 §六。

### C. 死写入 / 死代码族（直接删）

| # | 项 | 定性 | 依据与落点 | 涉及文件 | 批 |
|---|---|---|---|---|---|
| C1 | `RegisterGroupKillCloud`（现名 RegisterGroupKillconfig）及 `"start"` 键实例写入 | 直接删 | `gameModel[Data.Id+"start"]=Data` 写入实例字典，换基类后**全库无任何字符串键读取**（命中链走 DamageSystem 群注册表 + Fish.Group 直接引用）；SpawnMembers 内联同义写入一并删 | FishGroup.cs:262-263,349-357；FixedFormationFish.cs:112 | 0 |
| C2 | `WaveSystem.RegisterSceneLevels` 的 `"start"` 键写入 | 直接删（方法疑似整体死） | 同 C1 键规则，写后无读；方法仅此一句（场景关卡模式 LoadLevel 直接传 data 对象不走模板域）。worker 验证 useSceneLevels 调试路径后删方法+调用 | WaveSystem.cs:242-257 | 1 |
| C3 | 云记账写入：UsePoints 的 `Release/Gather += FixedLevel`、PointsRevenue 的 `Gather/Release += Volume` | 直接删 | 全库唯一写入点；读取方仅剩死统计（C4）与死比率（C5）。血量版现金流总账已由 TotalCoinIn/TotalTicketOut 承担，彩票对账由 LotteryValue 承担 | PlayerCommand.cs:74-76,211-212 | 1 |
| C4 | PlayModel 会话统计死面：SessionBaseGather/SessionBaseRelease/SessionSpent/SessionEarned/SessionStartTime/BeginSession | 直接删 | SessionSpent/SessionEarned/SessionStartTime 全库零消费；BeginSession 仅被 ThrowCoin 调用但其职责只剩喂死字段；SessionActive（Water>0‖Coins>0）不依赖 Gather/Release——随 BeginSession/isCheckRec 检查一并简化（行为等价） | PlayerModel.cs:77-116；PlayerCommand.cs:37-39 | 1 |
| C5 | 框架层 `AbstractPlayerData.Gather/Release` + `PlayerData` 比率族（GatherReleaseRaito/ReleaseGatherRaito/CanPour/ReCanPour）+ `RealtimeSumProperty` | 直接删 | C3/C4 删后全库零消费；RealtimeSumProperty 唯一消费方即 Gather/Release（框架层改动，主程审核）。ConstraintsProperty **保留**（Points/Lv/AmmoPoints 在用），仅改「复刻自 Cloud 源工程」出处注释为中性 | Packages/com.kframework/Runtime/Module/Gameplay/PlayerData.cs；Runtime/Kit/Properties/RealtimeSumProperty.cs（删文件）；ConstraintsProperty.cs（注释） | 1 |
| C6 | `Fish.GroupDataId` 属性 | 直接删 | 旧云命中链 targetId 遗物；DamageSystem 用 target.Group 直接引用，该属性只写不读（ApplyFishKillMode 两处赋值 + OnDespawn 清空） | Fish.cs:23,231；FishGroup.cs:337,344；FishGroupData.cs:15（注释同步） | 1 |
| C7 | `PoolRandomProperty` + `RandomProperty<T>` + `AwardFish.GetPoolHealth/PoolHealthStub` | 直接删 | 池控随机全链零消费（奖励参数已定值化 `RolledValue=Min`）；无 prefab/场景序列化引用（GUID 反查验证）；GetPoolHealth 唯一引用是注释行 | Data/Property/PoolRandomProperty.cs（删文件）、RandomProperty.cs（删文件）；AwardFish.cs:14,108-109,142-148 | 1 |
| C8 | `SceneData.WarmingActive` + WaveSystem 炒场轮询 | 直接删 | 概率云炒场退役后 WaveSystem.Update 每帧写恒 false；无 DataCondition 消费（关卡数据条件走 WarmingHasEnded 映射）；true→false 沿检测永不触发 | SceneData.cs:22-26；WaveSystem.cs:283-288 | 1 |
| C9 | `FishWaveData.Profile`（CycleProfile 嵌套类：Type/Intensity/TargetRaindropsOverride/DifficultyLevel） | 直接删（schema 联动） | 运行时零消费（周期生成随 CloudModule 退役）；但数据侧 20/30 行有值、defines.xml 有 bean + PType/PInt/PRain/PDiff 四列、关卡.duowei 有编辑列 → 全链删：代码字段+嵌套类+映射填充，schema/数据/生成物同步 | FishWaveData.cs:57-102；LubanDataMapper.cs:304-311；LubanPilot/Defines/defines.xml:97,111-114；GameData/DuoWei/关卡.duowei；GameData/Xlsx/WaveData.xlsx；Luban/Generated/CycleProfile.cs（重生成消除）；StreamingAssets/luban/cfg_tbfishwavedata.json（重导出） | 2 |
| C10 | 场景/预制体残留对象：GameManager.prefab「Cloud」空物体（missing script + cannonLevels 32 级序列化脏数据）、wcy.unity「CloudMonitor」 | 直接删（编辑器操作） | 脚本 GUID（4e5ec9cb…/2a132d4b…）已无对应 .meta（CloudModule/监控删除时未清场景引用）；建议 Unity 编辑器内删对象，不手改 YAML | Assets/Prefab/GameManager.prefab；Assets/Scenes/wcy.unity | 4 |

### D. 转换 / 改名族

| # | 项 | 定性 | 转换落点 | 涉及文件 | 批 |
|---|---|---|---|---|---|
| D1 | `FillWaterDict`/WaterDict/FishWaters 命名语义 | 转换（改名） | 方法名 → `FillTemplates`；注释「WaterDict/FishWaters」→「模板域」；GameModel.OnConfigInit 调用点同步。FishDataEditor 前缀唯一性校验**逻辑保留**（Id 前 4 位仍是数据段约定），提示文案去 WaterDict 表述 | LubanDataMapper.cs:12,222-231,366,397；GameModel.cs:127；FishDataEditor.cs:588,606 | 1 |
| D2 | 局部变量/注释 `cloud` 命名 | 转换（改名） | `cloud/cloudCfg/cloudModel` → `gameModel/config` 等；Game_Preview.cs:47 注释掉的 CloudModule 行删除；LevelConfigWindow.cs:979 历史过滤说明精简（过滤逻辑保留） | Fish.cs:176,202,209-210,219；FishSpawnSystem.cs:223,254,312 等 5 处；FishInfoModule.cs:275-276；WaveSystem.cs:248,340,436,558；Game_Preview.cs:47；LevelConfigWindow.cs:977-982 | 1 |
| D3 | DamageSystem「CloudSystem 保留位」注释（`对仗：概率玩法走 CloudSystem.GetCloudWater（辅助玩法·本版暂不介入）`） | 删保留位概念（**建议**，待负责人确认） | CloudSystem 类已不存在，保留位只剩此行注释；框架层 GameplayConfig 已承接数据域，血量版无概率辅助玩法规划落点 → 删行。若负责人欲留扩展叙事 → 改中性「概率玩法扩展位（未规划）」 | DamageSystem.cs:12 | 3 |
| D4 | LubanTablesLoader「并行共存」头注释 | 转换（改写） | Luban 已是唯一数据源（GameModel.OnConfigInit 直连），「与 Cloud WaterDict JSON 并共存」表述失真 → 改现行口径；框架层 `ImportJsonData`（无 override 无调用）随批删 | LubanTablesLoader.cs:7-11；Packages/.../GameplayConfig.cs:134-141 | 1 |
| D5 | `PlayModel.Water` 别名 → base.Points（波4 到期项） | 转换（机械改名） | 30 处 `.Water` → `.Points`（11 文件）+ 删别名属性；**Flow_Game.prefab 条件串 `GameModel*.Water` → `GameModel*.Points`**（1 处，YAML 字符串可直接文本替换，改后 Unity 内验证 Flow 条件生效）；GameModel.GetItem 注释同步 | PlayerModel.cs:23-28；BulletCommand/CannonFuncBase/Standard·Machine·LightningCannonFunc/PlayerCommand/GameModel/GameFlow/Game_Playing/Game_Exit/Game_Preview；Assets/Prefab/PlayerFlow/Flow_Game.prefab:314 | 1 |
| D6 | s_Levels 32 级桩表族（CloudModule cannonLevels 遗孤） | **待裁定** | 桩表仅供 MinLv/MaxLv/LvArr/level/SwitchLevel 不空；**行为注意**：3 处炮台 canShoot 门槛 `Water >= s_Levels[0]`（=10）vs 实扣 1——清理方向为门槛改 `PlayModel.FixedLevel`（Water≥1 即可开炮，**玩家可感知行为变化**，需负责人/策划裁定）；Lv 显示链（BulletSwitchEvent/UI）是否随删另评 | GameModel.cs:81-104；PlayerCommand.cs:89-106；PlayerData.cs:9-10；Standard/Machine/LightningCannonFunc canShoot | 3 |
| D7 | `FishWaveData.Volume`（原 CloudWater 基类字段，映射恒 0） | 保留+注释中性化 | WaveSystem._levelValue 消费（切关价值阈值链在用）；注释从「原 CloudWater 基类字段」改中性「切关价值余量（映射层暂不填充）」 | FishWaveData.cs:16-21 | 1 |

### E. 目录 / 结构族

| # | 项 | 定性 | 方案 | 批 |
|---|---|---|---|---|
| E1 | `Data/CloudWater/` 目录名与内容分流 | 转换（移动） | 鱼数据类已迁 `Data/Fish/`（未提交，随批0提交固化）。剩余文件分流：`GameModel.cs` → `Data/` 根（主域模型，与 PlayerModel/SceneData 平级）；`AbstractConfig/AllConfigModel/SystemConfig/HardwareConfig` + `PathConfig/CustomPathConfig/RandomPathConfig/FormationData` → `Data/Config/`（配置聚合+路径/阵型配置；该目录现仅 FishGlobalConfig，可容纳）。**必须连 .meta 移动保留 GUID**；均为纯 C# 类（[Serializable] 内嵌不走独立资产引用），无场景引用断裂风险；游戏层无 asmdef，无编译顺序影响。目录改名删除后全库 grep `CloudWater` 应仅剩历史注释（D 批清理） | 1 |
| E2 | `AbstractConfig`：namespace `ModularGame.Model` + 空壳 Read/WriteLocalConfig + 末行 `// namespace KFramework.Cloud` | 保留类 + 清注释（可选去 namespace） | 仍被 SystemConfig/HardwareConfig/AllConfigModel 继承，换基类牵连过广超本批；本批删失真尾注释；去 namespace（游戏层禁 namespace 规范）为低成本可选项，worker 可顺带 | 1/可选 |
| E3 | 设计文档《模块/奖池与概率云/奖池与概率云.md》 | 保留 | 已标「已退役」历史留档（frontmatter 已废弃），文档索引有载；设计文档内 `[换基类]` 历史注为项目留痕惯例，不改 | — |

### F. 保留 / 裁定族

| # | 项 | 定性 | 论证 | 批 |
|---|---|---|---|---|
| F1 | `SceneData.WarmingHasEnded` | **裁定项**（不能无条件删） | 消费方活着：cfg_tbfishwavedata.json 两行（9003 宝藏海域/9008 海底宝藏）UnlockHuman=「炒场结束」→ LubanDataMapper 映射 `SceneData.WarmingHasEnded==1`。但 C8 删 WarmingActive 后该标志**永不置 true → 两关永久锁死**（现行已是此状态）。选项：a) 数据侧删两关条件（.duowei 管线，策划域）；b) 映射层删「炒场结束」分支（未知识别人话会走告警兜底，需同步数据）；c) LoadLevel 时直接置 true（语义=炒场即时结束，零数据改动，行为=两关解锁）。**建议 a**（血量版无炒场概念，条件本身失真）。选定后：字段+LoadLevel 重置（WaveSystem.cs:367,409）+映射分支（LubanDataMapper.cs:185）随选 a/b 删 | 2/3 |
| F2 | `FishWaveData.Volume/_levelValue/VolumeForNext` 切关价值链 | 保留 | WaveSystem 消费在用（D7 已述） | — |
| F3 | `LevelConfigWindow` 只读属性过滤 | 保留 | 序列化兜底通用逻辑；注释精简归 D2 | — |
| F4 | 框架层 GameplayConfig 两处 cloud 注释 | 转换（注释中性化） | 框架层不应携带游戏史叙事（架构红线精神）：「等价旧 cloud[Data.Id]=Data」→ 删对照句；「沿 Cloud 语义保留」→「炮等级上限（血量版固定 1 级）」 | Packages/.../GameplayConfig.cs:52,78 | 1 |

---

## 五、预期保留项汇总（负责人问「还在用的」

| 项 | 消费方 |
|---|---|
| FishWaveData.Volume / _levelValue / VolumeForNext | WaveSystem 切关价值阈值链 |
| SceneData.WarmingHasEnded（待 F1 裁定） | 9003/9008 解锁条件（当前失效状态） |
| Id 前 4 位段约定（含 FishDataEditor 前缀唯一校验） | 数据格式约定 + LightningCannonFunc 类目扫描 + Fish.OnDespawn 模板 Id 剥离 |
| ConstraintsProperty（框架层） | Points/Lv/AmmoPoints/PlayerCount 等全部约束属性 |
| AbstractConfig/AllConfigModel/SystemConfig/HardwareConfig | DataModule 注册链 + FishGlobalConfig.AllConf 聚合 |

---

## 六、执行分批建议

```mermaid
%% Cloud 残留清理执行批次依赖
graph LR
    B0["批0 阻断修复<br/>A1+B1"] --> B1["批1 代码死删+改名<br/>C1-C8/C11·D1/D2/D4/D5/D7·E1/E2·F4"]
    B0 --> B3["批3 负责人裁定<br/>D3/D6/F1 选项"]
    B3 --> B2["批2 schema/管线联动<br/>C9·F1 落地"]
    B0 --> B4["批4 编辑器场景清理<br/>C10"]
```

| 批 | 内容 | 执行者 | 前置 |
|---|---|---|---|
| 批0 | A1 编译修复（顺带 C1）+ B1 包仓提交固化 | worker（A1）/负责人（B1 提交） | 负责人知会（涉其工作区文件） |
| 批1 | 纯代码死删+机械改名+注释清理+目录分流：C2-C8、D1/D2/D4/D5/D7、E1/E2、F4 | worker（C5 框架层部分主程审核） | 批0 完成、编译通过 |
| 批2 | schema/数据管线联动：C9 CycleProfile 全链删（defines.xml→关卡.duowei→duowei_sync→xlsx→gen→validate→StreamingAssets/Generated 重导）、F1 选定项数据落地 | eng-tools + 策划域 | 批1 完成、F1 裁定 |
| 批3 | 负责人裁定项：D3 CloudSystem 保留位（建议删）、D6 s_Levels/canShoot 门槛（行为变化）、F1 选项、E2 namespace | 负责人 → worker | 无（可与批1 并行裁定） |
| 批4 | 场景/预制体残留对象清理（C10，Unity 编辑器内操作） | worker（编辑器）| 批0 |

### 批1 验收口径（worker 完成标准）

```text
1. 编译零错误零警告（新增）
2. 全库 grep -ri "cloud" Assets/Scripts/ 仅剩：设计留痕注释（[换基类]/[血量版] 历史注）或零命中
3. grep "RegisterGroupKill\|WarmingActive\|CycleProfile\|PoolRandomProperty\|GroupDataId\|RealtimeSumProperty\|SessionSpent\|Gather\|\.Water\b" 语义族零命中（Water 按 D5 改 Points 后）
4. Flow_Game.prefab 条件串已改 Points 且 Unity 运行验证投币→开局流转正常
5. 目录 Data/CloudWater/ 不存在，剩余文件连 .meta 落位 Data/ 根与 Data/Config/
```

### 批2 管线口径

```bash
# 关卡.duowei 删 Profile 四列（策划域编辑）后全链重导（repo 根执行）
uv run LubanPilot/Adapt/duowei_fullchain.py
# 等价核对绿（0 差异）后 Unity 菜单：工具/Luban/生成并同步
# 产物随 commit（StreamingAssets/luban/ + Generated/）
```

---

## 七、风险与注意

| # | 风险 | 缓解 |
|---|---|---|
| 1 | 当前工作区不可编译（A1），一切验证前提失效 | 批0 先行，单独提交点 |
| 2 | D5 Water→Points 触及 prefab 序列化条件串（Flow 条件反射按字符串取属性） | 仅 1 处（Flow_Game.prefab:314），改后 Unity 内跑投币→Enter 流转验证；漏改即 Flow 条件失效开局卡死 |
| 3 | C9 动 Luban schema 走 gen/validate 全链，漏环=编辑源与运行产物漂移 | 严格按 §六批2 管线口径；equivalence_check 必须绿 |
| 4 | D6 门槛 10→1 是玩家可感知行为变化（低余额更快能开炮） | 必须负责人+策划裁定后动；否则只清桩表不动门槛为不成立组合（门槛读 s_Levels[0]） |
| 5 | F1 两关永久锁死是**现存隐性 bug**（非本方案引入） | 本方案暴露并给三选项；不处理则维持现状（两关不可达） |
| 6 | E1 目录移动漏移 .meta = 脚本 GUID 重生成（[Serializable] 数据类无资产引用，实际影响小，但违反惯例） | 移动清单逐文件含 .meta；移动后 grep .meta GUID 抽查 |
| 7 | C5/B1 框架层改动在独立包仓（Packages/com.kframework），主仓不跟踪其内部改动 | 双仓分别提交；主仓侧无 gitlink 变化，负责人提交时留意 |
| 8 | 鱼数据类迁移（CloudWater→Fish）+ GameplayDataExt 删除均未提交，与后续批次混在同一工作区 | 批0 时建议将既有迁移改动先行提交固化（负责人操作），后续批次增量清晰 |

---

## 八、变更记录

| 版本 | 日期 | 说明 |
|---|---|---|
| 1.0 | 2026-08-31 | 首版：全库清点（17 代码文件+2 场景资产+数据侧）+ 逐项三列定性 + 五批执行方案 + 4 项裁定请求 |
