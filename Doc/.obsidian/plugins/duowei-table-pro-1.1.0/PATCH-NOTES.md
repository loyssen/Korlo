# duowei-table-pro 1.1.0 本地补丁：飞书关联字段（link）同步支持

> 2026-08-28 针对本仓库需求打的本地 patch。版本号保持 1.1.0 不动（避免更新检查冲突）；
> 注意：日后若在 Obsidian 内更新此插件，main.js 会被覆盖，本补丁需重打（备份在 main.js.bak）。

## 问题

飞书多维表格的关联字段（link，字段类型码 18 单向关联 / 19、22 双向关联）同步到 Obsidian 后完全缺失：
导入时整列被跳过（列都不建），映射也无法建立。根因链（main.js 内）：

1. `feishuFieldType()` 把 18/19/22 归到 `default → "unsupported"`；
2. `compatibleExternalFieldTypes()` 对 "unsupported" 一律不兼容 → 字段映射建立不起来；
3. `localTypeForRemote2()` 没有对应 case → 导入建列时返回 null → 整列跳过；
4. `feishuValueFromRaw()` 没有 18/19/22 case → 即使映射存在，值也返回 undefined（单元格空）。

## 改动点（main.js，均以 "duowei-patch" 语义定位）

| # | 位置 | 改动 |
|---|---|---|
| 1 | `feishuFieldType()` | 新增 `case "18"/"19"/"22" → "multiSelect"`（归一化远端类型） |
| 2 | `feishuValueFromRaw()` | 新增 `case "18"/"19"/"22"` → `feishuLinkRecordIds(raw)` 提取 record_id 数组（兼容 `[{id}]`、`[{record_ids:[...]}]`、`[{link_record_ids:[...]}]` 三种格式） |
| 3 | `feishuValueToRaw()` | 新增 `case "18"/"19"/"22"` → 明确抛错「仅支持拉取」防止误写回 |
| 4 | `feishuSchemaFromFieldItems()` | link 字段在归一化 schema 上携带 `linkTableId`（取自飞书字段 property.table_id） |
| 5 | 新增 `feishuLinkRecordIds / hydrateFeishuLinkDisplayNames / loadFeishuLinkTargetTitles` 三个纯新增函数 | 拉取目标表全量记录，建立 record_id→标题（目标表主字段文本，回退第一个文本字段）映射，60 秒 TTL 缓存；目标记录被删/不可见时写 `#recXXX` 占位并 console.warn；目标表拉取失败时保留原 record_id 并告警；自引用/循环引用通过 skip 标志防死循环 |
| 6 | Provider `listRecords()` | 增加第 4 参 `skipLinkHydration`；每页记录归一化后调用 `hydrateFeishuLinkDisplayNames` 把 record_id 替换为目标记录显示名（仿照已有 `hydrateAttachmentDownloadUrls` 的后处理模式） |
| 7 | `importFeishuAsDuowei()` 导入映射方向 | link 字段（rawType 18/19/22）映射方向固定为 `pull`（单向拉取），与附件一致 |

## 同步后的显示形态（取舍说明）

- link 字段在本地建为**多选（multiSelect）列**，单元格是**目标记录的显示名 chip**（取目标表主字段文本，
  如 鱼种.RefName / 阵型.Name / 路径.Name）；多条关联显示多个 chip；值去重并按 locale 排序。
- 之所以不用插件原生的「关联（relation）」列或 Obsidian 内链 `[[目标表#记录名]]`：插件外部同步引擎的
  `normalizeLocalValue/denormalizeLocalValue` 对 relation 类型一律报「暂不支持外部拉取」，没有跨表
  record_id↔本地记录 的解析通道；在混淆 bundle 里补这条通道风险过高。多选形态可完整复用引擎已有的
  「拉取时自动补选项（add_select_options）」机制，是最小且稳的落点。
- link 单元格为**单向拉取**：飞书改了关联 → 下次同步更新本地；本地改这些 chip 不会推回飞书（下次同步会被远端覆盖）。

## 用法

1. **重启 Obsidian**（或禁用再启用 Duowei Table Pro 插件）让补丁后的 main.js 生效。
2. 新表：命令面板「从飞书创建本地多维表格」导入（如组阵表）——FishRef/FormationRef/PathRef 会作为
   多选列出现在本地，chip 即目标记录名。
3. 已导入的旧表（游戏事件/事件监听等，导入时 link 列被跳过）两条路：
   - 重新导入一份新表（最干净）；或
   - 在本地表手动新建一个「多选」列 → 打开该表的外部连接设置 → 字段映射里把远端 link 字段（补丁后
     显示为兼容）映射到该列，方向选「拉取」→ 手动同步一次。
4. 验证：同步后控制台无报错；`[duowei-patch]` 前缀的 warn 表示目标表拉取失败或目标记录缺失（占位 `#recXXX`）。

## 验证情况

- `node --check main.js` 语法通过（+121 行）。
- 新增三个函数在隔离 harness（模拟 provider）下 16 项断言全部通过：id 提取三种格式/去重、多值与单值
  显示名、缺失目标 `#占位`、空 link、无 linkTableId 容错、目标表拉取失败保留原 id、自引用防死循环、
  目标表递归拉取强制 skip 标志。
- 真机（Obsidian 内对真实 Base 重新同步）待负责人执行：建议先拿组阵表或生成条件事件表试。

## 回退

```powershell
cd DragonBreakSeaDoc\.obsidian\plugins\duowei-table-pro-1.1.0
Copy-Item main.js.bak main.js -Force
```

然后重启 Obsidian。已同步产物（GameData/DuoWei/ 下 .duowei）不受补丁回退影响（多选列数据回退后仅是不再更新）。

## 覆盖的类型码说明

18=单向关联（我们全部 link 都是这种，经 lark-cli type=link 创建）；19/22 一并纳入以覆盖双向关联的
类型码差异——若某码实际是查找引用等计算列，其值不含 record_id，提取结果为空数组，不会出错。
