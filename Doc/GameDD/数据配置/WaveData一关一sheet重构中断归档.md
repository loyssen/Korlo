# 三表原生化 · WaveData 一关一 sheet 重构 —— 中断归档（2026-08-25 15:45）

> **状态：进行中被打断**。换 harness 前归档，下个会话从此续。

## 已完成（本轮）

1. **闸门C菜单退役**（e23a975f）——双源验证使命完成，编译错误消除
2. **注册表键回归修复**（9737444e）——主键换名连锁（kv.Key→GUID），冒烟确认修复
3. **设计文档 v0.3**（4f932dba）——ref 机制纠偏（主键校验非名字替换）+ 三处语法纠偏
4. **三表原生化整单"关闭"**（cb7847f6）——README 终态 + 任务笔记 done（**后被负责人实测推翻，见下**）
5. **下拉验证修复**（c20bd29c）——COM Validation API 跨 sheet 引用丢失根因修复，XML 直写 dataValidation；GroupData×4 + WaveData Timeline×2 + CE×2 落盘

## 负责人实测反馈（关键！未完成）

- **WPS 打开无下拉** → 根因 COM Validation 丢公式（已修 c20bd29c）
- **"FishData 里没有下拉"** → FishData.PathId 列还是 GUID（唯一漏掉的人话化列）
- **"WaveData 下拉不对"** → 引用_关卡/引用_事件 sheet 没建成功（COM 异常中断）
- **"WaveData 应该一关一个 sheet"** → 交互升级需求，负责人已确认选"一关一 sheet"方案

## 进行中（被打断的工作）

### A. WaveData 一关一 sheet 重构（半成品）

**已完成**：
- COM 重建 WaveData.xlsx：33 sheets（主表 WaveData + 30 关卡 sheet（"龙宫海域 · 鱼潮"等）+ 引用_事件 + 引用_关卡）✅ 文件在 GameData/ 且 merge 拷贝一致
- 30 个关 sheet 的 EventName 列（B）下拉已 XML 直写 ✅

**卡住的地方**：
- **Luban gen 报错**：`sheet:'WaveData' 不存在或者不是有效的单元簿(A0 必须是 ##)`
- 排查发现：sharedStrings 里 `##var` 在 idx=485，sheet1 A1 引 `t="s"><v>485</v></c>` 引用正确，但 Luban 读不出——**疑似 Luban 对多 sheet 文件的主 sheet 解析问题**（旧版 GroupData.xlsx 的 ##var 在 idx=0 能读）
- COM 重存规范化尝试两次失败（Workbooks.Open 报 COM 异常 0x800AC472——用户 WPS 开着文件 + EXCEL.EXE 残留进程冲突）

**未试的路径**：
1. 杀全部 excel/et 进程后 COM 重存（文件锁释放后可能就过了）
2. 或调整 schema input：`WaveData@WaveData.xlsx` → 检查是否需要通配所有关 sheet（`*@WaveData.xlsx` 模式？）
3. 或 Luban 对多 sheet 的读取要求（查官方文档 multi-sheet 语法）

### B. FishData PathId 下拉化（已完成数据+下拉，schema 未改）

**已完成**：
- 引用_路径 sheet 建好（54 条路径名）
- PathId 列 GUID→路径名替换（64 行全替换）
- PathId 列（J）下拉 XML 直写 ✅

**未完成**：
- schema：FishData.PathId 需加 ref（当前还是普通 string，Luban 不知道它是路径引用）
- 映射层：LubanDataMapper 里 FishData.PathId 消费处需反查（名→GUID）
- gen + 等价验证

## 关键文件/工具

| 脚本 | 用途 | 状态 |
|------|------|------|
| `LubanPilot/Adapt/_wd_rebuild2.ps1` | WaveData COM 重建（33 sheets） | ✅ 可复用 |
| `LubanPilot/Adapt/_add_all_dropdowns.ps1` | 全部下拉 XML 直写 | ✅ 可复用 |
| `LubanPilot/Adapt/_fix_dropdowns.ps1` | 通用下拉 XML 直写函数 | ✅ 可复用 |
| `LubanPilot/Adapt/_check_dv.ps1` | 下拉落盘检查 | ✅ 诊断工具 |
| `LubanPilot/Adapt/_add_ref_sheets.ps1` | 引用 sheet COM 建数据 | ⚠️ WaveData 部分失败（COM 异常）|

## 恢复步骤（下个会话）

1. `git status` 确认工作区（WaveData.xlsx/FishData.xlsx 未 commit）
2. **杀 excel/et 进程**（COM 文件锁）→ COM 重存 WaveData.xlsx 规范化 → gen 试过
3. 若 Luban 仍读不出多 sheet → 查 Luban 官方文档 sheet 通配语法或改 schema input
4. FishData schema PathId 加 ref + 映射层反查 + gen + 等价
5. 全链验证（gen→validate→Loader→编译→冒烟）
6. **负责人实测**：WPS 打开确认下拉/一关一 sheet/PathId 人话名
7. commit + 整单真正关闭（README/任务笔记已标 done 但实际有未完项——本轮实测暴露）

## 教训（本轮新增）

- COM Validation.Add() 跨 sheet 引用公式**静默丢失**（字面量 OK）→ 必须 XML 直写
- COM Workbooks.Open 在用户 WPS 开着同一文件时**必然 0x800AC472** → 先杀进程/请用户关文件
- edit 工具附带 sandbox_permissions 无 justification 会**自动拒绝** → 不带该参数即可
- Luban 多 sheet xlsx：##var 在 sharedStrings 非零索引位可能读不出（未定论，待验证）
- PS 脚本嵌套引号/反引号转义是雷区 → 优先 write 整文件 + 复杂逻辑拆为独立函数
