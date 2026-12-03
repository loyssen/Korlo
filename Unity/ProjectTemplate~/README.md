# ProjectTemplate~ —— Unity 项目骨架

一个能直接当新项目起点用的 2022.3 项目骨架：`Packages/manifest.json` 已经依赖本包，
`Assets/` 与 `ProjectSettings/ProjectVersion.txt` 就位，打开后按
`Samples~/MinimalDemo/README.md` 三步就能跑起来。

```
ProjectTemplate~/
├─ Assets/.gitkeep                     # 占位（Unity 忽略点文件，只是让目录能进 Git）
├─ Packages/manifest.json              # 依赖 com.loyssen.korlo + 常用包 + 内置模块
├─ ProjectSettings/ProjectVersion.txt  # 2022.3.62f3c1
└─ README.md                           # 本文件
```

## 用法一：手动建项目（最稳）

1. 用 Unity Hub 建一个 2022.3 的空项目。
2. 把本目录的 `Packages/manifest.json` 合并进新项目的 `Packages/manifest.json`
   （至少保留 `com.loyssen.korlo` 与 `com.unity.ugui` 两项）。
3. 回到 Editor 等包解析完成，然后导入示例（Package Manager → Korlo → Samples）。

> 也可以整目录拷成项目：把 `ProjectTemplate~/` 复制成新项目目录（去掉末尾 `~`），
> Unity 会补齐 `Library/`、`ProjectSettings/*.asset`、`Packages/packages-lock.json` 等生成物。
> 注意首次打开会重新生成缺失的 ProjectSettings 资产（本骨架刻意不伪造版本相关的 `.asset` 文件）。

## 用法二：做成 Unity Hub 项目模板

Hub 认的是「包」不是「目录」：模板包必须满足 `package.json` 的 `"type": "template"`，
而项目骨架放在包内的 `ProjectData~/` 目录里。本机 Unity 2022.3.62f3c1 自带的
`com.unity.template.3d-8.1.3.tgz` 已确认是这个布局（`ProjectData~/Assets`、
`ProjectData~/Packages/manifest.json`、`ProjectData~/Packages/packages-lock.json`、
`ProjectData~/ProjectSettings/*.asset`），其 `package.json` 形如：

```json
{
  "name": "com.unity.template.korlo",
  "displayName": "Korlo",
  "version": "0.1.0",
  "type": "template",
  "host": "hub",
  "unity": "2022.3",
  "description": "Korlo 分层框架的 Unity 起步项目。",
  "dependencies": {
    "com.loyssen.korlo": "https://github.com/loyssen/Korlo.git?path=/Unity"
  }
}
```

改造步骤（**未在 Editor/Hub 内验证过**，属查证后的推断）：

1. 把本目录整体改名为 `ProjectData~`（Hub 只打包该目录里的内容）。
2. 在**包根**建 `package.json`，字段照上面那一份（`type`、`host` 是关键）。
3. 模板包应当单独成库（`com.unity.template.korlo`），不要和运行库 `com.loyssen.korlo` 混在一个包里；
   模板包用 `dependencies` 依赖运行库即可。
4. 通过 `git:` URL、本地 `file:` 或 tar 包把模板包交给 Hub / Package Manager。

两点已知差异，别被绕进去：

- Unity 官方模板的 `ProjectData~/Packages/packages-lock.json` 里以 `depth: 0` 列了 30 个内置模块
  （这是模板「内置模块默认全开」的机制）。本骨架改为在 `manifest.json` 里显式列模块，
  不预置 lock 文件——首次打开时 Unity 会自己解析并写出 `packages-lock.json`（**未在 Editor 内验证**）。
- 官方模板的 `ProjectSettings/` 里**没有** `ProjectVersion.txt`，由 Hub/Editor 创建项目时补。
  本骨架按需求显式写了 `2022.3.62f3c1`；Editor 首次打开可能补一行
  `m_EditorVersionWithRevision`（含官方 changeset 号，本机无法查到）。

## 依赖写法：git URL vs 本地 file:

`manifest.json` 默认写 git URL（供新项目使用）：

```json
"com.loyssen.korlo": "https://github.com/loyssen/Korlo.git?path=/Unity"
```

需要锁版本就补分支或标签：`"...korlo-unity.git#v0.1.0"`。前提是该 URL 已发布并且机器上装了 git。

**在本仓库内调试**（改适配层代码就要立刻见效）时改成相对路径：

```json
"com.loyssen.korlo": "file:../../Korlo/Unity"
```

注意：`file:` 相对路径的解析基准（项目根目录 vs `Packages/` 目录）**本机未在 Editor 内验证**；
拿不准就用绝对路径 `"file:/home/loysan/Projects/Unity/korlo-unity"`，
改完在 Package Manager 的 In Project 列表里确认解析到了本地目录（而不是缓存副本）。

用 `file:` 时 Package Manager 不会拷贝内容，直接引用磁盘目录，改代码即生效——
这正是「本仓库内联调试」想要的行为。
